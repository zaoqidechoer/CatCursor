using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

sealed class Benchmark {
    readonly List<double> submits=new List<double>(),work=new List<double>();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Rectangle area=System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
    public System.Drawing.Point Input() {
        double t=Seconds;
        return new System.Drawing.Point(area.Left+(int)(area.Width*(.5+.25*Math.Sin(t*3.4))),
            area.Top+(int)(area.Height*(.5+.21*Math.Sin(t*5.2))));
    }
    public double Seconds {get{return clock.Elapsed.TotalSeconds;}}
    public void Submitted(double begin) {
        double t=Seconds;
        if(t>=1){submits.Add(t);work.Add((t-begin)*1000);}
        if(t>=11)Application.Current.Dispatcher.BeginInvoke(new Action(()=>Application.Current.Shutdown()));
    }
    static double P(double[] values,double p) {return values[(int)Math.Ceiling(values.Length*p)-1];}
    public static int Run(Application app) {
        app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        var c=new Coat();
        var trace=new Benchmark();
        using(var pet=new DesktopPet(new Atlas(c),c)){
            pet.Trace=trace;
            pet.Pause(false);
            app.Run();
        }
        double[] t=trace.submits.ToArray();
        if(t.Length<2)return 2;
        var dt=t.Skip(1).Select((x,i)=>(x-t[i])*1000).OrderBy(x=>x).ToArray();
        var ms=trace.work.OrderBy(x=>x).ToArray();
        System.IO.File.WriteAllText("timing.txt",String.Format(System.Globalization.CultureInfo.InvariantCulture,"frames={0}, fps={1:F2}, interval ms p50={2:F2} p95={3:F2} p99={4:F2} max={5:F2}, >25ms={6}, work ms mean={7:F3} p95={8:F3}",
            t.Length,1000/dt.Average(),P(dt,.5),P(dt,.95),P(dt,.99),dt.Last(),dt.Count(x=>x>25),ms.Average(),P(ms,.95)));
        return 0;
    }
}