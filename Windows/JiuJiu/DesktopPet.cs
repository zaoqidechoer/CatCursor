using System;
using System.Windows;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

sealed class Motion {
    public double X,Y,Angle,Phase;
    public string Action="idle";
    public bool Sleeping { get {return Action=="sleep";} }
    double lastMove=-10,hit=-10,wake=-10,step,speed;
    const double RestAngle=-Math.PI/10;
    double sideOffset=1,turnSpeed;
    int lastX,lastY,side=1,travel;
    bool started,left,right,running,walking;
    string paw;
    static double Clamp(double x,double low,double high){return Math.Min(high,Math.Max(low,x));}
    public void Advance(double time,double dt,int x,int y,bool l,bool r,Drawing.Rectangle area,double scale) {
        dt=Clamp(dt,.0001,.05);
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
        if(Math.Abs(travel)>42*scale)side=-Math.Sign(travel);
        if(x>area.Right-145*scale)side=-1;
        if(x<area.Left+145*scale)side=1;

        // Swing the offset around the pointer instead of instantly shifting
        // the target by two body lengths whenever horizontal motion reverses.
        if(!started)sideOffset=side;
        sideOffset+=(side-sideOffset)*(1-Math.Exp(-dt*17));
        double arc=1-sideOffset*sideOffset;
        double tx=Clamp(x+sideOffset*71*scale,area.Left+64*scale,area.Right-64*scale);
        double ty=Clamp(y+(44+46*arc)*scale,area.Top+93*scale,area.Bottom-26*scale);
        if(!started||!area.Contains((int)X,(int)Y)){
            X=tx;Y=ty;Angle=RestAngle;turnSpeed=0;started=true;
        }
        double dx=tx-X,dy=ty-Y;
        double distance=Math.Sqrt(dx*dx+dy*dy)/scale;
        double k=1-Math.Exp(-dt*18);
        X+=dx*k;Y+=dy*k;
        double idle=time-lastMove;
        // Hysteresis keeps a steady gait when the pointer speed fluctuates.
        speed+=(distance-speed)*(1-Math.Exp(-dt*24));
        running=speed>(running?12:17);
        walking=speed>(walking?1.4:2.4);
        double aim=RestAngle;
        if(idle<.32){
            if(distance>3)aim=Math.Atan2(dx,dy/.55);
            else aim=Angle;
        }
        // Critically damped yaw, integrated in small steps independent of Hz.
        int steps=(int)Math.Ceiling(dt/.005);
        double h=dt/steps;
        for(int i=0;i<steps;i++){
            double error=Math.IEEERemainder(aim-Angle,Math.PI*2);
            turnSpeed=Clamp(turnSpeed+h*(900*error-60*turnSpeed),-12,12);
            Angle+=h*turnSpeed;
        }
        if(time-hit<.44){Action=paw;Phase=(time-hit)/.44;}
        else if(time-wake<.26&&distance<18){Action="wake";Phase=(time-wake)/.26;}
        else if(idle>=4.4){Action="sleep";Phase=(idle-4.4)/3.6%1;}
        // lieDown already contains a standing-to-sitting motion at its start.
        // Play that section once, rest at the sitting pose, then continue.
        else if(idle>=2.3){Action="lieDown";Phase=.30+.70*(idle-2.3)/2.1;}
        else if(idle>=1.6){Action="sit";Phase=(idle-1.6)/4;}
        else if(idle>=1.1){Action="lieDown";Phase=.30*(idle-1.1)/.5;}
        else if(walking){
            Action=running?"run":"walk";
            step=(step+dt*(running?2.27:1.39))%1;Phase=step;
        } else {Action="idle";Phase=time/4%1;}
    }
}

// Schedule against an absolute deadline. The timer only requests one UI
// callback. After a stall skip expired deadlines instead of queuing a burst.
sealed class DesktopPet : IDisposable {
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
    [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc,int index);
    [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr CreateWaitableTimerEx(IntPtr attr,string name,uint flags,uint access);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetWaitableTimer(IntPtr timer,ref long due,int period,IntPtr callback,IntPtr ctx,bool resume);
    [DllImport("kernel32.dll")] static extern bool CancelWaitableTimer(IntPtr timer);
    sealed class FrameTimer : WaitHandle {
        public FrameTimer(){
            var handle=CreateWaitableTimerEx(IntPtr.Zero,null,2,0x100002);
            if(handle==IntPtr.Zero)handle=CreateWaitableTimerEx(IntPtr.Zero,null,0,0x100002);
            if(handle==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
            SafeWaitHandle=new Microsoft.Win32.SafeHandles.SafeWaitHandle(handle,true);
        }
    }
    readonly PetSurface surface=new PetSurface();
    readonly Atlas atlas;
    readonly Motion motion=new Motion();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly FrameTimer timer=new FrameTimer();
    readonly Dispatcher ui=Dispatcher.CurrentDispatcher;
    readonly double scale,interval;
    RegisteredWaitHandle registration;
    double last,next,refreshScreen;
    Drawing.Rectangle bounds,area;
    int generation;
    bool active;
    public Benchmark Trace;
    public DesktopPet(Atlas atlas,Coat c) {
        this.atlas=atlas;
        var dc=GetDC(IntPtr.Zero);
        int hz=GetDeviceCaps(dc,116);
        scale=c.Size/100.0*Math.Max(96,GetDeviceCaps(dc,88))/96.0;
        ReleaseDC(IntPtr.Zero,dc);
        interval=1.0/Math.Max(60,Math.Min(240,hz));
    }
    public bool ClickThrough {get{return surface.ClickThrough;}}
    public void Pause(bool paused) {
        if(active==!paused)return;
        active=!paused;
        int current=++generation;
        if(paused){
            registration.Unregister(null);
            CancelWaitableTimer(timer.SafeWaitHandle.DangerousGetHandle());
            surface.Hide();
            return;
        }
        Action render=delegate{if(active&&current==generation)Tick();};
        registration=ThreadPool.RegisterWaitForSingleObject(timer,delegate{
            if(!ui.HasShutdownStarted)ui.BeginInvoke(DispatcherPriority.Render,render);
        },null,Timeout.Infinite,false);
        last=next=clock.Elapsed.TotalSeconds;
        Tick();
    }
    void Tick() {
        double begin=Trace==null?0:Trace.Seconds;
        var p=Trace==null?Forms.Cursor.Position:Trace.Input();
        double now=clock.Elapsed.TotalSeconds;
        // Query monitor geometry on crossing or a layout refresh, not per frame.
        if(!bounds.Contains(p)||now>=refreshScreen) {
            var screen=Forms.Screen.FromPoint(p);
            bounds=screen.Bounds;area=screen.WorkingArea;refreshScreen=now+1;
        }
        motion.Advance(now,now-last,p.X,p.Y,Trace==null&&GetAsyncKeyState(1)<0,
            Trace==null&&GetAsyncKeyState(2)<0,area,scale);
        last=now;
        surface.Present(atlas,motion,scale);
        if(Trace!=null)Trace.Submitted(begin);
        // Poll often enough to wake promptly. Static frames are not redrawn.
        double period=motion.Sleeping?1.0/40:motion.Action=="sit"?1.0/60:interval;
        next+=period;
        double done=clock.Elapsed.TotalSeconds;
        if(next<=done)next+=period*(1+Math.Floor((done-next)/period));
        long due=-Math.Max(1L,(long)((next-done)*1e7));
        if(!SetWaitableTimer(timer.SafeWaitHandle.DangerousGetHandle(),ref due,0,IntPtr.Zero,IntPtr.Zero,false))
            throw new System.ComponentModel.Win32Exception();
    }
    public void Dispose(){Pause(true);timer.Dispose();surface.Dispose();}
}
