using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Checks {
    static StreamWriter report;
    static void Check(bool pass,string id) {
        if(!pass)throw new Exception(id);
        report.WriteLine("PASS "+id);
    }
    static void Save(Visual v,string name,int w,int h) {
        var b=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        var scene=new DrawingVisual();
        using(var dc=scene.RenderOpen()){
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(250,248,243)),null,new Rect(0,0,w,h));
            var rect=new Rect(0,0,w,h);
            dc.DrawRectangle(new VisualBrush(v){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=rect},null,rect);
        }
        if(v is Grid)b.Render(scene);else b.Render(v);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(b));
        using(var stream=File.Create(name+".png"))png.Save(stream);
    }
    static void TestMotion() {
        var m=new Motion();var area=new System.Drawing.Rectangle(0,0,1024,768);
        Action<double,int,bool> move=(t,x,left)=>m.Advance(t,.05,x,300,left,false,area,1);
        move(0,200,false);move(.1,480,false);
        Check(m.Action=="run"&&m.X>275&&m.X<555,"smooth pursuit");
        for(int j=1;j<=8;j++)move(.1+j*.005,480+j,false);
        Check(m.X<480,"trails rightward motion without swapping on jitter");
        move(.15,480,true);Check(m.Action=="pawLeft","paw");
        move(.4,480,false);move(1.5,480,false);
        Check(m.Action=="lieDown"&&m.Phase<.3,"lower into sit");
        move(1.9,480,false);Check(m.Action=="sit","sit");
        move(2.46,480,false);Check(m.Action=="lieDown"&&m.Phase>=.30,"no second stand-up");
        move(3,480,false);Check(m.Action=="lieDown","lie down");
        move(5,480,false);Check(m.Sleeping,"sleep");
        move(5.2,487,false);Check(!m.Sleeping,"wake");
        for(int i=0;i<20;i++)move(6+i*.05,1023,false);
        Check(m.X<960,"right edge");
        m.Advance(8,.05,-100,-100,false,false,new System.Drawing.Rectangle(-1600,-900,1600,900),1.5);
        Check(m.X<0&&m.Y<0,"secondary monitor");
    }
    static void TestCadence() {
        foreach(int rate in new[]{60,120,165,240}) {
            var m=new Motion();
            var area=new System.Drawing.Rectangle(0,0,2560,1440);
            bool ok=true;
            for(int i=0;i<=rate*3;i++){
                double t=(double)i/rate;
                double oldAngle=m.Angle;
                m.Advance(t,1.0/rate,1000+(int)(300*Math.Sin(5*t)),700,false,false,area,1);
                ok &= i==0||Math.Abs(m.Angle-oldAngle)<=12.001/rate;
                ok &= m.Phase>=0&&m.Phase<=1&&area.Contains((int)m.X,(int)m.Y);
            }
            Check(ok,"bounded turns and gait at "+rate+" Hz");
        }
    }
    static void Preview(Atlas a) {
        var dv=new DrawingVisual();
        using(var g=dv.RenderOpen()){
            g.DrawRectangle(new SolidColorBrush(Color.FromRgb(221,236,226)),null,new Rect(0,0,1050,620));
            int n=0;
            foreach(var key in new[]{"idle","walk","sit","pawLeft","run","sleep"}){
                Point p;var b=a.Draw(key,n==0?0:-1.1,n==2?1:.4,out p);
                g.DrawImage(b,new Rect(n%3*350+175+p.X*1.25,n/3*310+253+p.Y*1.25,b.PixelWidth*1.25,b.PixelHeight*1.25));n++;
            }
        }
        Save(dv,"preview",1050,620);
    }
    static byte[] Frame(Atlas a) {
        Point p;var b=a.Draw("idle",0,0,out p);
        var pixels=new byte[b.PixelWidth*b.PixelHeight*4];
        b.CopyPixels(pixels,b.PixelWidth*4,0);
        return pixels;
    }
    static void Movie(Atlas a) {
        var m=new Motion();
        var area=new System.Drawing.Rectangle(0,0,600,264);
        var pen=new Pen(Brushes.White,1.7);
        var pointer=Geometry.Parse("M0,0 L2,24 8,18 13,28 18,25 13,16 22,15 Z");
        Directory.CreateDirectory("movie");
        for(int frame=0;frame<540;frame++){
            double time=frame/60.0;
            double f=Math.Min(1,time/1.6),u=Math.Max(0,Math.Min(1,(time-2.4)/1.4));
            int x=(int)(374-276*f+276*u);
            int y=(int)(110-27*Math.Sin(f*Math.PI)+13*Math.Sin(2*Math.PI*u));
            m.Advance(time,1.0/60,x,y,frame==108,false,area,1.42);
            var scene=new DrawingVisual();
            using(var dc=scene.RenderOpen()){
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(221,236,226)),null,new Rect(0,0,600,264));
                Point p;var b=a.Draw(m.Action,m.Angle,m.Phase,out p);
                double s=1.42/a.Scale;
                dc.DrawImage(b,new Rect(m.X+p.X*s,m.Y+p.Y*s,b.PixelWidth*s,b.PixelHeight*s));
                dc.PushTransform(new TranslateTransform(x,y));dc.DrawGeometry(Brushes.Black,pen,pointer);dc.Pop();
            }
            Save(scene,"movie/p"+frame.ToString("000"),600,264);
        }
    }
    public static int Run(string[] args) {
        using(report=new StreamWriter("tests.txt")){
            try{
                TestMotion();TestCadence();
                var studio=new Studio(true);var a=studio.Atlas;
                Check(a.Count==5524,"complete atlas");
                Check(a.Scale==2,"atlas scale");
                Check(a.Select("run",0,.125)!=a.Select("run",0,.155),"denser run poses");
                Check(a.Select("walk",0,.01)!=a.Select("walk",Math.PI/20,.01),"9 degree turn");
                Check(a.Select("walk",0,.01)==a.Select("walk",Math.PI*2,.01),"yaw wraps");
                Check(a.Validate(),"decode every frame");
                var sample=BitmapSource.Create(16,16,96,96,PixelFormats.Bgra32,null,
                    Enumerable.Repeat(new byte[]{89,150,210,255},256).SelectMany(x=>x).ToArray(),64);
                var synthetic=new Photo(sample);var estimate=new Coat();synthetic.Estimate(estimate);
                Check(synthetic.Sample(.5,.5).G==150&&estimate.Fur.R>estimate.Fur.G&&!estimate.Stripes&&!estimate.Bib,
                    "sample a uniform coat");
                Preview(a);
                if(args.Contains("--movie"))Movie(a);
                byte[] baseline=Frame(a);
                foreach(var field in new[]{"Fur","Stripe","Eye","Bib","Socks","Blaze"}) {
                    var c=new Coat();
                    var f=typeof(Coat).GetField(field);
                    if(f.FieldType==typeof(bool))f.SetValue(c,false);else f.SetValue(c,Colors.Red);
                    a.Reset(c);
                    Check(!Frame(a).SequenceEqual(baseline),"independent "+field);
                }
                var path=Path.GetTempFileName();
                try{
                    var c=new Coat{Name="测试",Socks=false,Size=90,Eye=Colors.Gold};
                    File.WriteAllLines(path,c.Lines());
                    Check(Coat.Read(path).Lines().SequenceEqual(c.Lines()),"settings round trip");
                    File.WriteAllText(path,"oops");
                    Check(Coat.Read(path).Name=="酒酒","invalid preferences");
                }finally{File.Delete(path);}
                studio.Edit();studio.Editor.UpdateLayout();
                var root=(Grid)studio.Editor.Content;
                Save(root,"editor",(int)root.ActualWidth+60,(int)root.ActualHeight+60);
                Check(studio.Find<TextBlock>("Heading").Text=="酒酒","personalized editor");
                for(int i=0;i<4;i++)studio.Play(i);
                studio.Play(0);
                foreach(var photo in args.Skip(1).Where(p=>p!="--movie")){
                    studio.OpenPhoto(photo);
                    Check(studio.Photo!=null,"load portrait");
                    report.WriteLine(String.Join(" ",studio.Cat.Lines()));
                    Check(studio.Cat.Fur.R>studio.Cat.Fur.B+30,"ginger portrait");
                    Check(studio.Cat.Socks&&studio.Cat.Blaze&&studio.Cat.Bib&&studio.Cat.Stripes,"orange white portrait pattern");
                    studio.Photo=null;
                }
                using(var pet=new DesktopPet(a,studio.Cat)){
                    pet.Pause(false);
                    Check(pet.ClickThrough,"desktop click-through + no activation");
                    pet.Pause(true);pet.Pause(false);pet.Pause(true);
                }
                studio.Find<Button>("Reset").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                studio.Find<Button>("Apply").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(studio.Following&&File.Exists(studio.Profile),"apply, tray, profile");
                studio.TogglePause();Check(!studio.Following,"pause");
                studio.TogglePause();Check(studio.Following,"resume");
                studio.Edit();Check(studio.Editor.IsVisible,"reopen editor");
                studio.Editor.Close();Check(studio.Following,"dismiss editor");
                studio.Quit();
                File.Delete(studio.Profile);
                Directory.Delete(Path.GetDirectoryName(studio.Profile));
                report.WriteLine("OK");return 0;
            }catch(Exception e){report.WriteLine(e);return 1;}
        }
    }
}