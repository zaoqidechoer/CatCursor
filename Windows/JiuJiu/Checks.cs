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
    static void Click(Studio studio,string name){
        studio.Find<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        studio.Editor.UpdateLayout();
    }
    static void Complete(System.Threading.Tasks.Task task){
        var frame=new System.Windows.Threading.DispatcherFrame();
        var dispatcher=System.Windows.Threading.Dispatcher.CurrentDispatcher;
        task.ContinueWith(t=>dispatcher.BeginInvoke(new Action(()=>frame.Continue=false)));
        System.Windows.Threading.Dispatcher.PushFrame(frame);
        task.GetAwaiter().GetResult();
    }
    public static int Run(string[] args) {
        using(report=new StreamWriter("tests.txt")){
            try{
                System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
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
                    var c=new Coat{Name="测试",Socks=false,Size=55,Eye=Colors.Gold};
                    File.WriteAllLines(path,c.Lines());
                    Check(Coat.Read(path).Lines().SequenceEqual(c.Lines()),"settings round trip");
                    File.WriteAllText(path,"oops");
                    Check(Coat.Read(path).Name=="酒酒","invalid preferences");
                }finally{File.Delete(path);}
                studio.SelectCat(studio.Book.Current);
                studio.Edit();studio.Editor.UpdateLayout();
                var root=(Grid)studio.Editor.Content;
                int width=(int)root.ActualWidth,height=(int)root.ActualHeight;
                var toggle=studio.Find<CheckBox>("KeepArrow");
                var laser=studio.Find<FrameworkElement>("Laser");
                var arrow=studio.Find<FrameworkElement>("Arrow");
                studio.LoadPreferences(new[]{"photo","100"});
                Check(toggle.IsChecked==false&&laser.IsVisible&&!arrow.IsVisible,"legacy red dot");
                studio.LoadPreferences(new[]{"black","55","system"});
                Check(toggle.IsChecked==true&&studio.Cat.Size==100,"preset size does not overwrite custom size");
                studio.LoadPreferences(new[]{"black","100","laser"});
                studio.Find<Slider>("Scale").Value=100;
                toggle.IsChecked=true;
                studio.Editor.UpdateLayout();
                Check(arrow.IsVisible&&!laser.IsVisible,"preview system cursor");
                Check(studio.Find<TextBlock>("TitleText").Text=="自定义","customization opens first");
                Save(root,"editor",width,height);
                int recolors=a.Recolors;
                var size=studio.Find<Slider>("Scale");
                var nickname=studio.Find<TextBox>("Nickname");
                var sprite=studio.Find<Image>("Pet");
                double start=sprite.Width;
                for(int i=55;i<=155;i++)size.Value=i;
                nickname.Text="小咪";
                Check(sprite.Width>start&&a.Recolors==recolors&&studio.Cat.Name=="小咪","101 size changes and rename without recolor");
                var customSlider=studio.Find<Slider>("CustomScale");
                customSlider.SetCurrentValue(Slider.ValueProperty,82.0);
                studio.Editor.UpdateLayout();
                Check(studio.Cat.Size==82,"preview size control updates active cat");
                nickname.Text="酒酒";size.Value=100;
                Click(studio,"Duplicate");
                nickname.Text="团子";size.Value=83;
                studio.Cat.Eye=Colors.Blue;studio.Cat.Fur=Colors.Silver;studio.Cat.Stripe=Colors.DimGray;
                studio.Book.Current.Icon=null;
                Check(studio.Book.Entries.Count==2&&studio.Book.Entries[0].Cat.Eye!=Colors.Blue,"copy is independent");
                Click(studio,"Add");nickname.Text="雪球";
                Check(studio.Book.Entries.Count==3,"add new cat");
                studio.Book.Remove();studio.SelectCat(studio.Book.Entries[0]);
                Check(studio.Cat.Name=="酒酒"&&studio.Cat.Size==100,"switch back to original");
                studio.Editor.UpdateLayout();Save(root,"collection",width,height);
                Click(studio,"PausePreview");
                Check((string)studio.Find<Button>("PausePreview").ToolTip=="继续预览","pause preview");
                Click(studio,"PausePreview");
                for(int i=2;i>=0;i--){
                    studio.Find<Button>("Page"+i).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    studio.Editor.UpdateLayout();
                    var page=studio.Find<Panel>(new[]{"General","PhotoPage","Guide"}[i]);
                    Check(page.IsVisible&&page.DesiredSize.Height<=page.ActualHeight+1&&
                        studio.Find<Button>("Reset").IsVisible==(i==1),"page "+i);
                    Save(root,new[]{"desktop","photo-page","guide"}[i],width,height);
                }
                Check(studio.Find<TextBlock>("Heading").Text=="酒酒","personalized editor");
                Click(studio,"Page1");
                size.Value=155;
                for(int i=0;i<6;i++){
                    studio.Play(i);
                    bool fits=true;
                    for(int j=0;j<=100;j++){
                        studio.DrawPhase(j/100.0);
                        double y=Canvas.GetTop(sprite);
                        fits&=y>=8&&y+sprite.Height<=174;
                    }
                    Check(fits,"maximum size fits preview "+i);
                }
                size.Value=100;
                Check(sprite.Source!=null,"six actions");
                studio.Play(0);
                Click(studio,"Page1");
                foreach(var photo in args.Skip(1)){
                    Complete(studio.OpenPhoto(photo));
                    Check(studio.Photo!=null&&studio.Photo.Image.IsFrozen,"background image ready");
                    Check(studio.Photo!=null,"load portrait");
                    report.WriteLine(String.Join(" ",studio.Cat.Lines()));
                    Check(studio.Cat.Fur.R>studio.Cat.Fur.B+30,"ginger portrait");
                    Check(studio.Cat.Socks&&studio.Cat.Blaze&&studio.Cat.Bib&&studio.Cat.Stripes,"orange white portrait pattern");
                    studio.Photo=null;
                }
                studio.Find<Button>("Reset").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(studio.Photo==null&&studio.Cat.Size==100&&studio.Cat.Name=="酒酒","reset only active cat");
                var stale=studio.OpenPhoto(args.Length>1?args[1]:"missing.jpg");
                studio.SelectCat(studio.Book.Entries[1]);
                Complete(stale);
                Check(studio.Photo==null&&studio.Cat.Eye==Colors.Blue&&studio.Cat.Name=="团子","ignore previous cat import");
                studio.SelectCat(studio.Book.Entries[0]);
                Click(studio,"SaveOnly");
                Check(studio.Saved&&Coat.Read(studio.Profile).Name=="酒酒","save profile");
                var prefs=Path.Combine(Path.GetDirectoryName(studio.Profile),"preferences.txt");
                Check(File.ReadAllLines(prefs).SequenceEqual(new[]{"black","100","system"}),"save pointer without changing selected cat");
                var book=new CatBook(Path.GetDirectoryName(studio.Profile));
                Check(book.Entries.Count==2&&book.Current.Cat.Name=="酒酒"&&book.Entries[1].Cat.Size==83&&
                    book.Entries[1].Cat.Eye==Colors.Blue,"restore custom library");
                book.Current=book.Entries[1];book.Save("photo",true);
                book=new CatBook(Path.GetDirectoryName(studio.Profile));
                Check(book.Current.Cat.Name=="团子"&&book.Entries[0].Cat.Name=="酒酒"&&Coat.Read(book.Profile).Size==83,"activate second cat");
                book.Remove();book.Remove();Check(book.Entries.Count==1,"cannot remove last remaining cat");
                string original=File.ReadAllText(book.Profile);
                File.AppendAllText(book.Library,"damaged");
                bool rejected=false;
                try{new CatBook(Path.GetDirectoryName(book.Profile));}
                catch(InvalidDataException){rejected=true;}
                Check(rejected&&File.ReadAllText(book.Profile)==original,"invalid library does not replace active cat");
                File.Delete(book.Library);
                File.Delete(prefs);
                File.Delete(studio.Profile);
                Directory.Delete(Path.GetDirectoryName(studio.Profile));
                report.WriteLine("OK");return 0;
            }catch(Exception e){report.WriteLine(e);return 1;}
        }
    }
}
