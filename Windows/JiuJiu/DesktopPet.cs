using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Diagnostics;
using Forms=System.Windows.Forms;

sealed class Motion {
    public double X,Y,Angle,Phase;
    public string Action="idle";
    public bool Sleeping { get {return Action=="sleep";} }
    double lastMove=-10,hit=-10,wake=-10,step;
    int lastX,lastY,side=1,travel;
    double crossing=-5;
    bool started,left,right;
    string paw;
    public void Advance(double time,double dt,int x,int y,bool l,bool r,System.Drawing.Rectangle area,double scale) {
        bool moved=x!=lastX||y!=lastY;
        if((l&&!left)||(r&&!right)){paw=l?"pawLeft":"pawRight";hit=time;lastMove=time;}
        left=l;right=r;
        if(moved||!started){
            if(started&&time-lastMove>=4.4)wake=time;
            if(started){
                int delta=x-lastX;
                if(time-lastMove>.45 || Math.Sign(delta)*travel<0)travel=0;
                travel+=delta;
            }
            lastMove=time;lastX=x;lastY=y;
        }
        // Stay behind sustained motion. Ignore small hand tremors and
        // keep the cat on screen even if the pointer hugs an edge.
        int next=side;
        if(Math.Abs(travel)>42*scale)next=-Math.Sign(travel);
        if(x>area.Right-145*scale)next=-1;
        if(x<area.Left+145*scale)next=1;
        if(next!=side){
            side=next;crossing=time;travel=0;
        }
        double arc=Math.Sin(Math.Min(1,(time-crossing)/.36)*Math.PI);
        double tx=Math.Max(area.Left+64*scale,Math.Min(area.Right-64*scale,x+side*75*scale));
        double ty=Math.Max(area.Top+93*scale,Math.Min(area.Bottom-26*scale,y+(44+54*arc)*scale));
        if(!started||!area.Contains((int)X,(int)Y)){X=tx;Y=ty;started=true;}
        double dx=tx-X,dy=ty-Y;
        double distance=Math.Sqrt(dx*dx+dy*dy)/scale;
        double k=1-Math.Exp(-dt*13);
        X+=dx*k;Y+=dy*k;
        double idle=time-lastMove;
        double aim=distance>6?Math.Atan2(dx,dy/.55):-.38*side;
        Angle+=Math.Max(-13*dt,Math.Min(13*dt,Math.IEEERemainder(aim-Angle,2*Math.PI)));
        if(time-hit<.44){Action=paw;Phase=(time-hit)/.44;}
        else if(time-wake<.32&&distance<18){Action="wake";Phase=(time-wake)/.32;}
        else if(idle>=4.4){Action="sleep";Phase=(idle-4.4)/3.6%1;}
        else if(idle>=2.3){Action="lieDown";Phase=(idle-2.3)/2.1;}
        else if(idle>=1.1){Action="sit";Phase=(idle-1.1)/1.2;}
        else if(distance>2.4){
            Action=distance>20?"run":"walk";
            step=(step+dt*(distance>20?2.2:1.3))%1;Phase=step;
        } else {Action="idle";Phase=time/4%1;}
    }
}

sealed class DesktopPet : IDisposable {
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    const int Transparent=0x20,ToolWindow=0x80,NoActivate=0x08000000;
    readonly Window window;
    readonly Image image=new Image{Stretch=Stretch.Fill};
    readonly IntPtr hwnd;
    readonly Atlas atlas;
    readonly Motion motion=new Motion();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly DispatcherTimer timer=new DispatcherTimer();
    readonly double scale,dpi;
    double last;
    public DesktopPet(Atlas atlas,Coat c) {
        this.atlas=atlas;
        window=new Window{Width=1,Height=1,WindowStyle=WindowStyle.None,AllowsTransparency=true,
            Background=Brushes.Transparent,ShowInTaskbar=false,Topmost=true,ShowActivated=false,
            ResizeMode=ResizeMode.NoResize,IsHitTestVisible=false,Focusable=false,Content=image};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        hwnd=new WindowInteropHelper(window).EnsureHandle();
        SetWindowLong(hwnd,-20,GetWindowLong(hwnd,-20)|Transparent|ToolWindow|NoActivate);
        dpi=HwndSource.FromHwnd(hwnd).CompositionTarget.TransformToDevice.M11;
        scale=c.Size/100.0*dpi;
        timer.Tick+=Tick;
    }
    public bool ClickThrough {get{return (GetWindowLong(hwnd,-20)&(Transparent|NoActivate))==(Transparent|NoActivate);}}
    public void Pause(bool paused) {
        timer.Stop();
        if(paused)window.Hide();
        else {Tick(null,null);window.Show();timer.Start();}
    }
    void Tick(object sender,EventArgs args) {
        var p=Forms.Cursor.Position;
        var area=Forms.Screen.FromPoint(p).WorkingArea;
        double now=clock.Elapsed.TotalSeconds;
        motion.Advance(now,Math.Min(.1,now-last),p.X,p.Y,GetAsyncKeyState(1)<0,GetAsyncKeyState(2)<0,area,scale);
        last=now;
        Point origin;
        var bmp=atlas.Draw(motion.Action,motion.Angle,motion.Phase,out origin);
        image.Source=bmp;
        double s=scale/2.5;
        window.Width=bmp.PixelWidth*s/dpi;window.Height=bmp.PixelHeight*s/dpi;
        int x=(int)Math.Round(motion.X+origin.X*s),y=(int)Math.Round(motion.Y+origin.Y*s);
        SetWindowPos(hwnd,new IntPtr(-1),x,y,0,0,0x11);
        timer.Interval=TimeSpan.FromMilliseconds(motion.Sleeping?92:motion.Action=="idle"?33:16);
    }
    public void Dispose(){timer.Stop();timer.Tick-=Tick;window.Close();}
}