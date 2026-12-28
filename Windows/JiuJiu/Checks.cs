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
    public static int Run(string[] args) {
        using(report=new StreamWriter("tests.txt")){
            try{
                var studio=new Studio(true);var a=studio.Atlas;
                Check(a.Count==1588,"complete atlas");
                Check(a.Scale==2,"atlas scale");
                Check(a.Select("pawBoth",0,0)!=null&&a.Select("stretch",0,0)!=null,"original action set");
                Check(a.Validate(),"decode every frame");
                var sample=BitmapSource.Create(16,16,96,96,PixelFormats.Bgra32,null,
                    Enumerable.Repeat(new byte[]{89,150,210,255},256).SelectMany(x=>x).ToArray(),64);
                var synthetic=new Photo(sample);var estimate=new Coat();synthetic.Estimate(estimate);
                Check(synthetic.Sample(.5,.5).G==150&&estimate.Fur.R>estimate.Fur.G&&!estimate.Stripes&&!estimate.Bib,
                    "sample a uniform coat");
                Preview(a);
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
                foreach(var photo in args.Skip(1)){
                    studio.OpenPhoto(photo);
                    Check(studio.Photo!=null,"load portrait");
                    report.WriteLine(String.Join(" ",studio.Cat.Lines()));
                    Check(studio.Cat.Fur.R>studio.Cat.Fur.B+30,"ginger portrait");
                    Check(studio.Cat.Socks&&studio.Cat.Blaze&&studio.Cat.Bib&&studio.Cat.Stripes,"orange white portrait pattern");
                    studio.Photo=null;
                }
                studio.Find<Button>("Reset").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                studio.Find<Button>("Apply").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(studio.Saved&&Coat.Read(studio.Profile).Name=="酒酒","save profile");
                File.Delete(studio.Profile);
                Directory.Delete(Path.GetDirectoryName(studio.Profile));
                report.WriteLine("OK");return 0;
            }catch(Exception e){report.WriteLine(e);return 1;}
        }
    }
}