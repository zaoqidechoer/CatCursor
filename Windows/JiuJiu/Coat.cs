using System;
using SD=System.Drawing;
using D2=System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Linq;

sealed class Coat {
    public string Name = "酒酒";
    public int Size = 105;
    public bool Stripes = true, Bib = true, Socks = true, Blaze = true;
    public Color Fur = Rgb(239,162,88), Stripe = Rgb(187,99,41), Eye = Rgb(201,190,105), White = Rgb(255,246,227);
    public static Color Rgb(int r,int g,int b) {
        return Color.FromRgb((byte)Math.Min(255,r),(byte)Math.Min(255,g),(byte)Math.Min(255,b));
    }
    public int Shape,Accessory,PawMask=15,Strength=100;
    public bool Odd,Split;
    public Color Right=Rgb(95,178,224),Nose=Rgb(229,134,131),Ear=Rgb(243,179,164),
        Collar=Rgb(38,133,190),Bell=Rgb(255,197,48);
    public Color[] Paws=Enumerable.Repeat(Rgb(255,246,227),4).ToArray();
    Color Paw(int i){return Socks&&(PawMask&(1<<i))!=0?(Split?Paws[i]:White):Fur;}
    public Color[] Pigments() {
        int v=Stripes?Strength:0;
        var stripe=Rgb((Fur.R*(100-v)+Stripe.R*v)/100,(Fur.G*(100-v)+Stripe.G*v)/100,(Fur.B*(100-v)+Stripe.B*v)/100);
        return new[]{Fur,stripe,Eye,Bib?White:Fur,Paw(0),Blaze?White:Fur,Odd?Right:Eye,Nose,Ear,Paw(1),Paw(2),Paw(3)};
    }
    public string[] Lines() {
        var extra=new object[]{"v3",Shape,Accessory,PawMask,Strength,Odd?1:0,Split?1:0,Right,Nose,Ear,Collar,Bell,Paws[0],Paws[1],Paws[2],Paws[3]};
        return new[]{Name,Size.ToString(),Fur.ToString(),Stripe.ToString(),Eye.ToString(),White.ToString(),
            Stripes.ToString(),Bib.ToString(),Socks.ToString(),Blaze.ToString(),String.Join(" ",extra)};
    }
    public Coat Copy(){var c=(Coat)MemberwiseClone();c.Paws=(Color[])Paws.Clone();return c;}
    public static Coat Read(string path) {
        if(!File.Exists(path))return new Coat();
        try {return Parse(File.ReadAllLines(path));}
        catch(Exception){return new Coat();}
    }
    static int Number(string value,int max){
        int n;if(!Int32.TryParse(value,out n)||n<0||n>max)throw new InvalidDataException();return n;
    }
    static Color ColorValue(string value){
        if(value.Length!=9||!value.StartsWith("#FF"))throw new InvalidDataException();
        return (Color)ColorConverter.ConvertFromString(value);
    }
    public static Coat Parse(string[] v){
        if((v.Length!=10&&v.Length!=11)||v[0].Length>12||String.IsNullOrWhiteSpace(v[0]))throw new InvalidDataException();
        var c=new Coat{Name=v[0],Size=Math.Max(55,Math.Min(155,Int32.Parse(v[1]))),
            Fur=ColorValue(v[2]),Stripe=ColorValue(v[3]),Eye=ColorValue(v[4]),White=ColorValue(v[5]),
            Stripes=bool.Parse(v[6]),Bib=bool.Parse(v[7]),Socks=bool.Parse(v[8]),Blaze=bool.Parse(v[9])};
        c.Paws=Enumerable.Repeat(c.White,4).ToArray();
        if(v.Length==10)return c;
        var e=v[10].Split(' ');
        if(e.Length!=16||e[0]!="v3")throw new InvalidDataException();
        c.Shape=Number(e[1],15);c.Accessory=Number(e[2],2);c.PawMask=Number(e[3],15);c.Strength=Number(e[4],100);
        c.Odd=Number(e[5],1)==1;c.Split=Number(e[6],1)==1;
        c.Right=ColorValue(e[7]);c.Nose=ColorValue(e[8]);c.Ear=ColorValue(e[9]);c.Collar=ColorValue(e[10]);c.Bell=ColorValue(e[11]);
        for(int i=0;i<4;i++)c.Paws[i]=ColorValue(e[i+12]);
        return c;
    }
}

sealed class Photo {
    public BitmapSource Image;
    readonly byte[] pixels;
    readonly int w,h;
    public static Photo Load(string path) {
        using(var stream=File.OpenRead(path)) {
            var frame=BitmapFrame.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            int width=frame.PixelWidth,height=frame.PixelHeight;
            if((long)width*height>80000000 || Math.Min(width,height)<8)throw new InvalidDataException();
            int rotation=1;
            try {
                var meta=frame.Metadata as BitmapMetadata;
                if(meta!=null) rotation=Convert.ToInt32(meta.GetQuery("/app1/ifd/{ushort=274}"));
            } catch(NotSupportedException) {}
            stream.Position=0;
            var img=new BitmapImage();
            img.BeginInit();
            img.StreamSource=stream;
            img.CacheOption=BitmapCacheOption.OnLoad;
            if(width>=height)img.DecodePixelWidth=Math.Min(width,960);
            else img.DecodePixelHeight=Math.Min(height,960);
            img.Rotation=rotation==6?Rotation.Rotate90:rotation==8?Rotation.Rotate270:rotation==3?Rotation.Rotate180:Rotation.Rotate0;
            img.EndInit();
            return new Photo(img);
        }
    }
    public Photo(BitmapSource input) {
        Image=new FormatConvertedBitmap(input,PixelFormats.Bgra32,null,0);
        w=Image.PixelWidth; h=Image.PixelHeight;
        pixels=new byte[w*h*4];
        Image.CopyPixels(pixels,w*4,0);
        Image.Freeze();
    }
    public Color Sample(double u,double v) {
        int x=(int)(u*(w-1)),y=(int)(v*(h-1)),r=0,g=0,b=0,n=0;
        for(int j=Math.Max(0,y-2);j<=Math.Min(h-1,y+2);j++)
        for(int i=Math.Max(0,x-2);i<=Math.Min(w-1,x+2);i++){
            int k=4*(j*w+i);
            if(pixels[k+3]<128)continue;
            b+=pixels[k];g+=pixels[k+1];r+=pixels[k+2];n++;
        }
        return n==0?Colors.White:Coat.Rgb(r/n,g/n,b/n);
    }
    // Sample border pixels to suppress background clutter, then classify across
    // ginger, black/tuxedo, snow white, cocoa, and silver/grey coats.
    public void Estimate(Coat c) {
        var borderR=new List<int>(); var borderG=new List<int>(); var borderB=new List<int>();
        for(int y=0;y<100;y+=4)for(int x=0;x<100;x+=4){
            if(x>=8&&x<92&&y>=8&&y<92)continue;
            Color p=Sample(x/100.0,y/100.0);
            borderR.Add(p.R);borderG.Add(p.G);borderB.Add(p.B);
        }
        borderR.Sort();borderG.Sort();borderB.Sort();
        int bgR=borderR[borderR.Count/2],bgG=borderG[borderG.Count/2],bgB=borderB[borderB.Count/2];
        var center=new List<Color>(); var fg=new List<Color>();
        var eyes=new List<Color>();
        for(int y=15;y<85;y++)for(int x=15;x<85;x++) {
            Color p=Sample(x/100.0,y/100.0);
            center.Add(p);
            int diff=Math.Abs(p.R-bgR)+Math.Abs(p.G-bgG)+Math.Abs(p.B-bgB);
            if(diff>=55)fg.Add(p);
            if(y>25&&y<62&&x>=20&&x<80){
                int r=p.R,g=p.G,b=p.B;
                if(g>75&&((g>b+24&&g>=r-17)||(b>r+20&&b>95&&g>r+8)||(r>b+45&&g>b+35&&r>130&&Math.Abs(r-g)<40)))
                    eyes.Add(p);
            }
        }
        var active=fg.Count>=60?fg:center;
        var warm=new List<Color>(); var brown=new List<Color>();
        var white=new List<Color>(); var dark=new List<Color>(); var neutral=new List<Color>();
        var silver=new List<int>(); var brightness=new List<int>();
        foreach(var p in active){
            int r=p.R,g=p.G,b=p.B;
            int spread=Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b));
            brightness.Add(g);
            if(Math.Abs(r-b)<38&&Math.Abs(r-g)<35)silver.Add(g);
            if(r>g+13&&g>b+28&&r-b>45&&r>135)warm.Add(p);
            else if(r>g+6&&g>=b+4&&r-b>18&&r<=175&&Math.Max(r,g)>45)brown.Add(p);
            else if(r>195&&g>195&&b>195&&spread<38)white.Add(p);
            else if(Math.Max(r,Math.Max(g,b))<85&&spread<38)dark.Add(p);
            else if(spread<45)neutral.Add(p);
        }
        brightness.Sort();
        int threshold=Math.Max(100,Math.Min(165,brightness[brightness.Count*9/10]));
        // In a dim portrait the same orange fur spans amber highlights and
        // brown shadows. Require both before extending the sample into shadow.
        if(brightness[brightness.Count/2]<90 && warm.Count>active.Count*.08 &&
            warm.Count<=active.Count*.22 && brown.Count>active.Count*.25){
            warm.AddRange(brown.Where(p=>p.R>=85&&p.R>p.G+13&&p.G>p.B+12&&p.R-p.B>42));
        }
        if(warm.Count>Math.Max(40,active.Count*0.22)){
            warm.Sort((a,b)=>a.G.CompareTo(b.G));
            var main=warm[(int)(warm.Count*.67)];
            var low=warm[(int)(warm.Count*.22)];
            double light=Math.Max(.88,Math.Min(1.7,222.0/main.R));
            c.Fur=Coat.Rgb((int)(main.R*light)+12,(int)(main.G*light),(int)(main.B*light*.92));
            c.Stripe=Coat.Rgb(Math.Max(c.Fur.R*74/100,Math.Min(c.Fur.R*81/100,(int)(low.R*light))),(int)(c.Fur.G*.63),(int)(c.Fur.B*.5));
            c.Stripes=main.G-low.G>24;
            c.Bib=c.Blaze=c.Socks=silver.Count(g=>g>threshold)>45||white.Count>active.Count*0.08;
        }else if(dark.Count>Math.Max(40,active.Count*0.30)){
            dark.Sort((a,b)=>a.G.CompareTo(b.G));
            c.Fur=dark[(int)(dark.Count*.45)];
            c.Stripe=Coat.Rgb(Math.Max(0,c.Fur.R-12),Math.Max(0,c.Fur.G-12),Math.Max(0,c.Fur.B-10));
            c.Stripes=false;
            c.Bib=c.Blaze=c.Socks=white.Count>active.Count*0.12;
        }else if(white.Count>active.Count*0.55){
            white.Sort((a,b)=>a.G.CompareTo(b.G));
            c.Fur=white[(int)(white.Count*.5)];
            c.Stripe=Coat.Rgb(Math.Max(0,c.Fur.R-25),Math.Max(0,c.Fur.G-28),Math.Max(0,c.Fur.B-30));
            c.Stripes=false;
            c.Bib=c.Blaze=c.Socks=false;
        }else if(brown.Count>Math.Max(40,active.Count*0.28)){
            brown.Sort((a,b)=>a.G.CompareTo(b.G));
            var main=brown[(int)(brown.Count*.62)];
            var low=brown[(int)(brown.Count*.22)];
            c.Fur=main;
            c.Stripe=Coat.Rgb(low.R*8/10,low.G*8/10,low.B*8/10);
            c.Stripes=main.G-low.G>16;
            c.Bib=c.Blaze=c.Socks=white.Count>active.Count*0.10;
        }else{
            var pool=neutral.Count>=30?neutral:active;
            pool.Sort((a,b)=>a.G.CompareTo(b.G));
            var main=pool[(int)(pool.Count*.67)];
            var low=pool[(int)(pool.Count*.22)];
            c.Fur=main;
            c.Stripe=Coat.Rgb(low.R*8/10,low.G*8/10,low.B*8/10);
            c.Stripes=main.G-low.G>22;
            c.Bib=c.Blaze=c.Socks=silver.Count(g=>g>threshold)>45||white.Count>active.Count*0.10;
        }
        c.White=Coat.Rgb(255,248,235);
        if(eyes.Count>12) {
            var eye=eyes.OrderBy(p=>p.G).ElementAt(eyes.Count*2/3);
            c.Eye=Coat.Rgb(eye.R+24,eye.G+26,eye.B+12);
        } else c.Eye=Coat.Rgb(211,188,98);
    }
}

sealed class Atlas {
    public sealed class Frame {
        public int Id,X,Y,W,H;
    }
    sealed class Clip {
        public int Directions,Count;
        public Frame[] Frames;
    }
    [StructLayout(LayoutKind.Explicit)]
    struct IntFloat {
        [FieldOffset(0)] public uint U;
        [FieldOffset(0)] public float F;
    }
    static float ToFloat(uint u){return new IntFloat{U=u}.F;}
    // Read the compressed runtime rig from the native executable as data only.
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);
    [DllImport("kernel32.dll")] static extern IntPtr FindResource(IntPtr module, IntPtr id,IntPtr type);
    [DllImport("kernel32.dll")] static extern IntPtr LoadResource(IntPtr module, IntPtr resource);
    [DllImport("kernel32.dll")] static extern IntPtr LockResource(IntPtr data);
    [DllImport("kernel32.dll")] static extern int SizeofResource(IntPtr module, IntPtr resource);
    [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr module);
    [DllImport("cabinet.dll")] static extern bool CreateDecompressor(uint algorithm,IntPtr allocator,out IntPtr handle);
    [DllImport("cabinet.dll")] static extern bool Decompress(IntPtr handle,IntPtr src,UIntPtr length,[Out] byte[] dst,UIntPtr capacity,out UIntPtr used);
    [DllImport("cabinet.dll")] static extern bool CloseDecompressor(IntPtr handle);

    [DllImport("chakra.dll")] static extern int JsCreateRuntime(int attrs, IntPtr threadService, out IntPtr runtime);
    [DllImport("chakra.dll")] static extern int JsCreateContext(IntPtr runtime, out IntPtr ctx);
    [DllImport("chakra.dll")] static extern int JsSetCurrentContext(IntPtr ctx);
    [DllImport("chakra.dll", CharSet=CharSet.Unicode)] static extern int JsRunScript(string script, UIntPtr sourceCtx, string sourceUrl, out IntPtr result);
    [DllImport("chakra.dll")] static extern int JsGetGlobalObject(out IntPtr global);
    [DllImport("chakra.dll", CharSet=CharSet.Unicode)] static extern int JsGetPropertyIdFromName(string name, out IntPtr id);
    [DllImport("chakra.dll")] static extern int JsGetProperty(IntPtr obj, IntPtr id, out IntPtr val);
    [DllImport("chakra.dll")] static extern int JsIntToNumber(int v, out IntPtr val);
    [DllImport("chakra.dll")] static extern int JsCallFunction(IntPtr fn, IntPtr[] args, ushort argc, out IntPtr res);
    [DllImport("chakra.dll")] static extern int JsGetTypedArrayStorage(IntPtr typedArray, out IntPtr buf, out uint byteLen, out int arrayType, out int elemSize);
    [DllImport("chakra.dll")] static extern int JsCollectGarbage(IntPtr runtime);
    [DllImport("chakra.dll")] static extern int JsDisposeRuntime(IntPtr runtime);

    static string ReadScript() {
        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"JiuJiu.exe");
        var module=LoadLibraryEx(path,IntPtr.Zero,2);
        if(module==IntPtr.Zero)throw new FileNotFoundException(path);
        try {
            var resource=FindResource(module,new IntPtr(103),new IntPtr(10));
            if(resource==IntPtr.Zero)throw new InvalidDataException();
            long total=SizeofResource(module,resource);
            var pixels=LockResource(LoadResource(module,resource));
            if(pixels==IntPtr.Zero)throw new InvalidDataException();
            if(total<=8||Marshal.ReadInt32(pixels)!=0x31474952)throw new InvalidDataException("Expected RIG1");
            int size=Marshal.ReadInt32(pixels,4);
            if(size<=12||size>32*1024*1024)throw new InvalidDataException();
            var bytes=new byte[size];
            IntPtr handle;
            if(!CreateDecompressor(4,IntPtr.Zero,out handle))throw new InvalidDataException();
            try {
                UIntPtr written;
                if(!Decompress(handle,IntPtr.Add(pixels,8),(UIntPtr)(total-8),bytes,(UIntPtr)size,out written)
                    ||written.ToUInt64()!=(ulong)size)throw new InvalidDataException();
                return System.Text.Encoding.UTF8.GetString(bytes);
            } finally {CloseDecompressor(handle);}
        } finally {FreeLibrary(module);}
    }
    static void RequireJs(int rc){if(rc!=0)throw new InvalidDataException("Chakra error 0x"+rc.ToString("X"));}

    readonly IntPtr rt,ctx,global,fnCat,fnBounds;
    readonly Dictionary<string,Clip> clips=new Dictionary<string,Clip>();
    readonly Dictionary<Frame,BitmapSource> cache=new Dictionary<Frame,BitmapSource>();
    readonly Queue<Frame> fifo=new Queue<Frame>();
    readonly Dictionary<long,uint[]> geomCache=new Dictionary<long,uint[]>();
    readonly Queue<long> geomFifo=new Queue<long>();
    uint[] palette;
    uint[] pixels=new uint[560*560];
    int shape,accessory;
    Frame last;
    uint renders;
    public int Count,Scale=2;
    public Atlas(Coat c){
        string script=ReadScript();
        RequireJs(JsCreateRuntime(0,IntPtr.Zero,out rt));
        RequireJs(JsCreateContext(rt,out ctx));
        RequireJs(JsSetCurrentContext(ctx));
        IntPtr res,catId,boundsId;
        RequireJs(JsRunScript(script,UIntPtr.Zero,"rig.js",out res));
        RequireJs(JsGetGlobalObject(out global));
        RequireJs(JsGetPropertyIdFromName("renderCat",out catId));
        RequireJs(JsGetProperty(global,catId,out fnCat));
        RequireJs(JsGetPropertyIdFromName("clipBounds",out boundsId));
        RequireJs(JsGetProperty(global,boundsId,out fnBounds));

        var defs=new[]{
            Tuple.Create("walk",16,24),Tuple.Create("run",16,20),Tuple.Create("idle",16,6),Tuple.Create("stretch",16,8),
            Tuple.Create("pawLeft",8,15),Tuple.Create("pawRight",8,15),Tuple.Create("pawBoth",8,18),
            Tuple.Create("sit",1,18),Tuple.Create("lieDown",1,40),Tuple.Create("sleep",1,36),Tuple.Create("wake",1,26),
            Tuple.Create("roll",1,26),Tuple.Create("spinFall",1,74),Tuple.Create("purr360",1,56)
        };
        foreach(var d in defs){
            int n=d.Item2*d.Item3;
            var arr=new Frame[n];
            for(int i=0;i<n;i++)arr[i]=new Frame{Id=Count+i};
            clips.Add(d.Item1,new Clip{Directions=d.Item2,Count=d.Item3,Frames=arr});
            Count+=n;
        }
        Reset(c);
    }
    ~Atlas(){
        if(rt!=IntPtr.Zero){
            JsSetCurrentContext(IntPtr.Zero);
            JsDisposeRuntime(rt);
        }
    }
    public int Recolors {get;private set;}
    static uint Packed(Color c){return (uint)(c.R<<16|c.G<<8|c.B);}
    public void Reset(Coat c) {
        var paint=c.Pigments().Select(Packed).Concat(new[]{Packed(c.Collar),Packed(c.Bell),0xfffce2u}).ToArray();
        if(shape==c.Shape&&accessory==c.Accessory&&palette!=null&&palette.SequenceEqual(paint))return;
        shape=c.Shape;accessory=c.Accessory;palette=paint;
        Recolors++;
        last=null;cache.Clear();fifo.Clear();
    }
    uint[] Commands(Frame frame){
        long key=((long)shape<<16)|(uint)frame.Id;
        uint[] cmds;
        if(geomCache.TryGetValue(key,out cmds))return cmds;
        RequireJs(JsSetCurrentContext(ctx));
        IntPtr idVal,varVal,res;
        RequireJs(JsIntToNumber(frame.Id,out idVal));
        RequireJs(JsIntToNumber(shape,out varVal));
        RequireJs(JsCallFunction(fnCat,new[]{global,idVal,varVal},3,out res));
        IntPtr buf;uint byteLen;int arrType,elemSize;
        RequireJs(JsGetTypedArrayStorage(res,out buf,out byteLen,out arrType,out elemSize));
        int count=Marshal.ReadInt32(buf);
        if(count<9||(uint)count*4>byteLen)throw new InvalidDataException();
        cmds=new uint[count];
        var signed=new int[count];
        Marshal.Copy(buf,signed,0,count);
        Buffer.BlockCopy(signed,0,cmds,0,count*4);
        if(geomFifo.Count>=128)geomCache.Remove(geomFifo.Dequeue());
        geomCache[key]=cmds;geomFifo.Enqueue(key);
        if((++renders&255)==0)JsCollectGarbage(rt);
        return cmds;
    }
    void Paint(SD.Graphics g,uint[] cmds,int fx,int fy){
        g.SmoothingMode=D2.SmoothingMode.AntiAlias;
        g.PixelOffsetMode=D2.PixelOffsetMode.Half;
        float sAlpha=ToFloat(cmds[5]),sCx=ToFloat(cmds[6]),sCy=ToFloat(cmds[7]),sRx=ToFloat(cmds[8]);
        if(sAlpha>0f){
            int a=Math.Max(1,Math.Min(255,(int)Math.Round(0.035f*sAlpha*255f)));
            using(var shadowBrush=new SD.SolidBrush(SD.Color.FromArgb(a,0x10,0x12,0x20))){
                for(int j=0;j<3;j++){
                    float rx=sRx+j*4f,ry=11f+j*3f;
                    g.FillEllipse(shadowBrush,sCx-fx-rx,sCy-fy-ry,rx*2f,ry*2f);
                }
            }
        }
        bool clipped=false;
        using(var mask=new D2.GraphicsPath(D2.FillMode.Winding)){
            int i=9,end=(int)cmds[0];
            while(i<end){
                uint argb=cmds[i++];
                uint flags=cmds[i++];
                float width=ToFloat(cmds[i++]);
                uint parts=cmds[i++];
                using(var path=new D2.GraphicsPath(D2.FillMode.Winding)){
                    for(uint p=0;p<parts;p++){
                        uint header=cmds[i++];
                        int count=(int)(header&0x7fffffff);
                        var pts=new SD.PointF[count];
                        for(int j=0;j<count;j++){
                            float px=ToFloat(cmds[i++])-fx;
                            float py=ToFloat(cmds[i++])-fy;
                            pts[j]=new SD.PointF(px,py);
                        }
                        path.StartFigure();path.AddLines(pts);
                        if((header&0x80000000u)!=0)path.CloseFigure();
                    }
                    if((flags&4)!=0){
                        uint slot=argb&0xffffffu;
                        if((slot==12&&accessory<1)||(slot>=13&&accessory<2))continue;
                        argb=(argb&0xff000000u)|palette[slot];
                    }
                    if(clipped!=((flags&1)!=0)){
                        clipped=!clipped;
                        if(clipped)g.SetClip(mask);else g.ResetClip();
                    }
                    var color=SD.Color.FromArgb(unchecked((int)argb));
                    if(width==0f){
                        using(var brush=new SD.SolidBrush(color))g.FillPath(brush,path);
                    }else using(var pen=new SD.Pen(color,width)){
                        pen.LineJoin=D2.LineJoin.Round;
                        pen.StartCap=pen.EndCap=D2.LineCap.Round;
                        g.DrawPath(pen,path);
                    }
                    if((flags&2)!=0){mask.Reset();mask.FillMode=D2.FillMode.Winding;mask.AddPath(path,false);}
                }
            }
        }
    }
    public uint[] Decode(Frame frame) {
        if(last==frame&&frame.W>0)return pixels;
        var cmds=Commands(frame);
        frame.X=unchecked((int)cmds[1]);
        frame.Y=unchecked((int)cmds[2]);
        frame.W=unchecked((int)cmds[3]);
        frame.H=unchecked((int)cmds[4]);
        int need=frame.W*frame.H;
        if(need>pixels.Length)pixels=new uint[need];
        Array.Clear(pixels,0,need);
        var pin=GCHandle.Alloc(pixels,GCHandleType.Pinned);
        try {
            using(var surface=new SD.Bitmap(frame.W,frame.H,frame.W*4,SD.Imaging.PixelFormat.Format32bppPArgb,pin.AddrOfPinnedObject()))
            using(var g=SD.Graphics.FromImage(surface))Paint(g,cmds,frame.X,frame.Y);
        } finally {pin.Free();}
        last=frame;
        return pixels;
    }
    public bool Validate() {
        foreach(var clip in clips.Values){
            int step=Math.Max(1,clip.Frames.Length/3);
            for(int idx=0;idx<clip.Frames.Length;idx+=step){
                var f=clip.Frames[idx];
                var rgba=Decode(f);
                bool opaque=false;
                for(int i=0;i<f.W*f.H;i++){
                    uint p=rgba[i],a=p>>24;
                    if((p&255)>a||((p>>8)&255)>a||((p>>16)&255)>a)return false;
                    if(a==255)opaque=true;
                }
                if(!opaque)return false;
            }
        }
        return true;
    }
    public Frame Select(string action,double angle,double progress) {
        Clip clip=clips[action];
        int dir=(int)Math.Round(angle*clip.Directions/(2*Math.PI));
        dir=((dir%clip.Directions)+clip.Directions)%clip.Directions;
        int index=Math.Max(0,Math.Min(clip.Count-1,(int)(progress*clip.Count)));
        return clip.Frames[dir*clip.Count+index];
    }
    // Use one stable anchor for the full motion, including the largest pose.
    public Rect Bounds(string action){
        string[] actions={"sit","run","pawLeft","roll","spinFall","sleep"};
        int idx=Array.IndexOf(actions,action);
        if(idx>=0){
            RequireJs(JsSetCurrentContext(ctx));
            IntPtr sVal,aVal,res;
            RequireJs(JsIntToNumber(shape,out sVal));
            RequireJs(JsIntToNumber(idx,out aVal));
            RequireJs(JsCallFunction(fnBounds,new[]{global,sVal,aVal},3,out res));
            IntPtr buf;uint byteLen;int arrType,elemSize;
            RequireJs(JsGetTypedArrayStorage(res,out buf,out byteLen,out arrType,out elemSize));
            var r=new int[4];
            Marshal.Copy(buf,r,0,4);
            return new Rect(r[0],r[1],r[2],r[3]);
        }
        Rect rect=Rect.Empty;
        var clip=clips[action];
        int step=Math.Max(1,clip.Frames.Length/6);
        for(int i=0;i<clip.Frames.Length;i+=step){
            var f=clip.Frames[i];
            Decode(f);
            rect.Union(new Rect(f.X,f.Y,f.W,f.H));
        }
        return rect;
    }
    public BitmapSource Draw(string action,double angle,double progress,out Point origin) {
        var frame=Select(action,angle,progress);
        BitmapSource bmp;
        if(!cache.TryGetValue(frame,out bmp)) {
            var decoded=Decode(frame);
            bmp=BitmapSource.Create(frame.W,frame.H,96,96,PixelFormats.Pbgra32,null,decoded,frame.W*4);
            bmp.Freeze();
            if(fifo.Count>=96)cache.Remove(fifo.Dequeue());
            cache[frame]=bmp;fifo.Enqueue(frame);
        }
        origin=new Point(frame.X,frame.Y);
        return bmp;
    }
}
