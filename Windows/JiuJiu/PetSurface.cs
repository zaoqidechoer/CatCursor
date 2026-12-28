using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Drawing;
using Forms=System.Windows.Forms;

// The position and the pixels of a frame must become visible together.
// One top-down DIB and one memory DC are reused, even when the crop changes.
sealed class PetSurface : Forms.NativeWindow, IDisposable {
    const int Transparent=0x20,ToolWindow=0x80,NoActivate=0x08000000,Layered=0x80000;
    [StructLayout(LayoutKind.Sequential)]
    struct Header {
        public int Size,Width,Height;
        public ushort Planes,Depth;
        public int Compression,Bytes,Xppm,Yppm,Used,Important;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Blend {public byte Operation,Flags,Alpha,Format;}
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd,int cmd);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr h,IntPtr screen,ref Point pos,ref Size size,
        IntPtr dc,ref Point src,uint key,ref Blend blend,int flags);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref Header info,int mode,out IntPtr pixels,IntPtr section,uint offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    readonly IntPtr dc;
    IntPtr bitmap,old,bits;
    int stride;
    int[] scaled;
    int[] columns;
    Atlas.Frame previous;
    Point last;
    bool visible;
    public PetSurface() {
        CreateHandle(new Forms.CreateParams{Caption="JiuJiu",Style=unchecked((int)0x80000000),
            ExStyle=Transparent|ToolWindow|NoActivate|Layered|8,Width=1,Height=1});
        dc=CreateCompatibleDC(IntPtr.Zero);
        if(dc==IntPtr.Zero){DestroyHandle();throw new Win32Exception();}
    }
    public bool ClickThrough {get{return (GetWindowLong(Handle,-20)&(Transparent|NoActivate|Layered))==(Transparent|NoActivate|Layered);}}
    void EnsureBuffer(int span){
        if(stride>=span)return;
        int side=(span+127)&~63;
        Header header=new Header{Size=40,Width=side,Height=-side,Planes=1,Depth=32};
        IntPtr next=CreateDIBSection(dc,ref header,0,out bits,IntPtr.Zero,0);
        if(next==IntPtr.Zero)throw new Win32Exception();
        var replaced=SelectObject(dc,next);
        if(bitmap==IntPtr.Zero)old=replaced;else DeleteObject(bitmap);
        bitmap=next;stride=side;
        columns=new int[side];scaled=new int[side*side];
    }
    // Two disjoint 16-bit lanes interpolate premultiplied BGRA without
    // temporary bitmaps. Use the same pixel centre convention on both axes.
    static uint Mix(uint a,uint b,uint t) {
        const uint mask=0x00ff00ff;
        uint u=256-t;
        uint rb=((a&mask)*u+(b&mask)*t)>>8;
        uint ga=((a>>8&mask)*u+(b>>8&mask)*t);
        return (rb&mask)|(ga&~mask);
    }
    void Resize(uint[] source,int w,int h,Size size){
        int width=size.Width,height=size.Height;
        int sx=(w<<16)/width,sy=(h<<16)/height;
        for(int x=0;x<width;x++)columns[x]=Math.Max(0,Math.Min(((w-1)<<8)-1,(x*sx+sx/2-32768)>>8));
        for(int y=0;y<height;y++){
            int cy=Math.Max(0,Math.Min(((h-1)<<8)-1,(y*sy+sy/2-32768)>>8));
            int row=(cy>>8)*w;
            uint v=(uint)(cy&255);
            for(int x=0,k=y*stride;x<width;x++,k++){
                int cx=columns[x],i=row+(cx>>8);
                uint u=(uint)(cx&255);
                uint top=Mix(source[i],source[i+1],u);
                uint bottom=Mix(source[i+w],source[i+w+1],u);
                scaled[k]=(int)Mix(top,bottom,v);
            }
        }
        // Copy only the active rows. The unused right margin is outside the window.
        Marshal.Copy(scaled,0,bits,height*stride);
    }
    public void Present(Atlas atlas,Motion m,double scale){
        var frame=atlas.Select(m.Action,m.Angle,m.Phase);
        double factor=scale/atlas.Scale;
        var pos=new Point((int)Math.Round(m.X+frame.X*factor),(int)Math.Round(m.Y+frame.Y*factor));
        if(previous==frame&&visible){
            if(pos!=last&&!SetWindowPos(Handle,IntPtr.Zero,pos.X,pos.Y,0,0,0x15))throw new Win32Exception();
        }else{
            var size=new Size(Math.Max(1,(int)Math.Round(frame.W*factor)),Math.Max(1,(int)Math.Round(frame.H*factor)));
            EnsureBuffer(Math.Max(size.Width,size.Height));
            Resize(atlas.Decode(frame),frame.W,frame.H,size);
            var src=new Point();
            var blend=new Blend{Alpha=255,Format=1};
            if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref size,dc,ref src,0,ref blend,2))throw new Win32Exception();
            if(!visible){ShowWindow(Handle,4);visible=true;}
        }
        previous=frame;last=pos;
    }
    public void Hide(){ShowWindow(Handle,0);visible=false;previous=null;}
    public void Dispose(){
        DestroyHandle();
        if(bitmap!=IntPtr.Zero){SelectObject(dc,old);DeleteObject(bitmap);}
        DeleteDC(dc);
    }
}