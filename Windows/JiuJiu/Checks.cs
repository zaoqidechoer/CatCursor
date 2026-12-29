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
    static void Variants(Atlas atlas){
        var scene=new DrawingVisual();
        var shapes=new System.Collections.Generic.HashSet<string>();
        using(var dc=scene.RenderOpen()){
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(240,244,252)),null,new Rect(0,0,960,520));
            for(int i=0;i<16;i++){
                var cat=new Coat{Shape=i,Odd=true,Accessory=2};
                atlas.Reset(cat);
                if(atlas.Count!=1588||!atlas.Validate())throw new Exception("bad shape "+i);
                using(var hash=System.Security.Cryptography.SHA256.Create())
                    shapes.Add(Convert.ToBase64String(hash.ComputeHash(Frame(atlas))));
                if(i%4==1||i%4==2)continue;
                int j=i/2;
                // Preview several palettes without changing the user's library.
                var examples=new[]{
                    new Coat(),
                    new Coat{Fur=Coat.Rgb(164,183,205),Stripe=Coat.Rgb(86,102,132),Eye=Colors.PaleGreen,Accessory=2,Odd=true},
                    new Coat{Fur=Coat.Rgb(49,53,66),Stripes=false,Eye=Colors.Gold,Collar=Colors.Coral,Accessory=2},
                    new Coat{Fur=Colors.FloralWhite,Stripes=false,Odd=true,Accessory=1,Collar=Colors.MediumPurple},
                    new Coat{Fur=Coat.Rgb(151,90,63),Stripe=Coat.Rgb(89,52,37),Eye=Colors.YellowGreen,Blaze=false},
                    new Coat{Accessory=2,Collar=Colors.Crimson,Socks=false,Bib=false,Eye=Colors.MediumSeaGreen},
                    new Coat{Fur=Coat.Rgb(218,206,190),Stripe=Coat.Rgb(139,108,87),Eye=Colors.DeepSkyBlue,Accessory=1},
                    new Coat{Fur=Coat.Rgb(74,78,93),Stripe=Coat.Rgb(43,39,45),Eye=Colors.Gold,Accessory=2,Collar=Colors.Teal}};
                examples[j].Shape=i;atlas.Reset(examples[j]);
                Point p;var b=atlas.Draw("sit",0,0,out p);
                dc.DrawImage(b,new Rect(240*(j%4)+95+p.X,260*(j/4)+208+p.Y,b.PixelWidth,b.PixelHeight));
            }
        }
        Check(shapes.Count==16,"16 unique silhouettes with all 25408 poses");
        Save(scene,"variants",960,520);
    }
    static int DiffPixels(Atlas atlas,Coat a,Coat b,string action,double angle,double progress){
        atlas.Reset(a);
        var f1=atlas.Select(action,angle,progress);
        var p1=(uint[])atlas.Decode(f1).Clone();
        atlas.Reset(b);
        var f2=atlas.Select(action,angle,progress);
        var p2=atlas.Decode(f2);
        if(f1.W!=f2.W||f1.H!=f2.H||f1.X!=f2.X||f1.Y!=f2.Y)return int.MaxValue;
        int diff=0;
        for(int i=0;i<f1.W*f1.H;i++)if(p1[i]!=p2[i])diff++;
        return diff;
    }
    static void CheckMarkings(Atlas atlas){
        foreach(int shape in new[]{0,1,3}){
            var withBib=new Coat{Shape=shape,Bib=true,Socks=false,Stripes=false,Blaze=false,Accessory=0};
            var noBib=new Coat{Shape=shape,Bib=false,Socks=false,Stripes=false,Blaze=false,Accessory=0};
            Check(DiffPixels(atlas,withBib,noBib,"walk",Math.PI,0.23)==0,"no bib bleed on back view shape "+shape);
            Check(DiffPixels(atlas,withBib,noBib,"sit",0,0.2)>0,"bib visible on front sit shape "+shape);
        }
        foreach(double angle in new[]{Math.PI*7/8,Math.PI/2}){
            Func<int,int> stripeDiff=shape=>{
                var on=new Coat{Shape=shape,Stripes=true,Bib=false,Socks=false,Blaze=false,Accessory=0};
                var off=new Coat{Shape=shape,Stripes=false,Bib=false,Socks=false,Blaze=false,Accessory=0};
                return DiffPixels(atlas,on,off,"walk",angle,0.23);
            };
            int baseline=stripeDiff(0);
            Check(baseline>0,"baseline stripes visible");
            foreach(int shape in new[]{1,2,3})
                Check(stripeDiff(shape)>=baseline*6/10,"tabby stripes visible shape "+shape);
        }
    }
    static void CheckCollar(Atlas atlas) {
        var cat=new Coat{Shape=1,Accessory=2,Odd=true};
        var band=new Coat{Shape=1,Accessory=1,Odd=true};
        var bare=new Coat{Shape=1,Accessory=0,Odd=true};
        // A side view used to lose the whole bell at a head-angle cutoff.
        foreach(var action in new[]{"walk","run"}){
            int count=action=="walk"?24:20;
            foreach(int dir in new[]{-4,-3,0,3,4}){
                double angle=dir*Math.PI/8;
                for(int i=0;i<count;i++){
                    double t=(i+.5)/count;
                    int changed=DiffPixels(atlas,cat,band,action,angle,t);
                    if(changed<30||changed==int.MaxValue)
                        throw new Exception("Missing bell or moving bounds "+action+" "+dir+" "+i);
                }
            }
            Check(true,action+" bell visible throughout forward, diagonal and side cycles");
        }
        for(int shape=0;shape<16;shape++){
            cat.Shape=band.Shape=bare.Shape=shape;
            foreach(double yaw in new[]{-Math.PI/2,Math.PI/2}){
                int strap=DiffPixels(atlas,band,bare,"walk",yaw,.25);
                int bell=DiffPixels(atlas,cat,band,"walk",yaw,.25);
                if(strap<90||strap==int.MaxValue||bell<30||bell==int.MaxValue)
                    throw new Exception("Side collar shape "+shape);
            }
            if(DiffPixels(atlas,cat,band,"walk",Math.PI,.25)!=0||
               DiffPixels(atlas,cat,band,"sleep",0,.5)!=0)
                throw new Exception("Bell visible through body "+shape);
        }
        Check(true,"both collar sides and hidden bell on back and sleep for 16 shapes");
        cat.Shape=1;atlas.Reset(cat);
        var scene=new DrawingVisual();
        using(var g=scene.RenderOpen()){
            g.DrawRectangle(new SolidColorBrush(Color.FromRgb(239,244,252)),null,new Rect(0,0,960,450));
            int index=0;
            foreach(var action in new[]{"walk","run"}){
                foreach(int dir in new[]{-4,-3,3,4}){
                    Point p;var b=atlas.Draw(action,dir*Math.PI/8,.31,out p);
                    g.DrawImage(b,new Rect(index%4*240+120+p.X,index/4*225+184+p.Y,b.PixelWidth,b.PixelHeight));
                    index++;
                }
            }
        }
        Save(scene,"collar",960,450);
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
                Func<int,int,Func<int,int,byte[]>,Photo> makePortrait=(w,h,pix)=>{
                    var buf=new byte[w*h*4];
                    for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                        var p=pix(x,y);int k=4*(y*w+x);
                        buf[k]=p[2];buf[k+1]=p[1];buf[k+2]=p[0];buf[k+3]=255;
                    }
                    return new Photo(BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,buf,w*4));
                };
                var tux=new Coat();
                makePortrait(100,100,(x,y)=>(x<12||x>=88||y<12||y>=88)?new byte[]{230,145,70}:
                    (y>56&&x>36&&x<64)?new byte[]{248,246,242}:new byte[]{36,38,44}).Estimate(tux);
                Check(tux.Fur.R<90&&tux.Bib,"black tuxedo on warm background");
                var snow=new Coat();
                makePortrait(100,100,(x,y)=>(x<12||x>=88||y<12||y>=88)?new byte[]{35,65,140}:new byte[]{246,244,238}).Estimate(snow);
                Check(snow.Fur.R>210&&snow.Fur.G>210&&snow.Fur.B>210&&!snow.Stripes,"snow white cat on dark background");
                var silverCoat=new Coat();
                makePortrait(100,100,(x,y)=>(x<12||x>=88||y<12||y>=88)?new byte[]{215,190,155}:
                    ((x+y)%20<7?new byte[]{92,98,108}:new byte[]{172,180,192})).Estimate(silverCoat);
                Check(Math.Abs(silverCoat.Fur.R-silverCoat.Fur.B)<25&&silverCoat.Stripes,"silver tabby on warm beige background");
                var cocoa=new Coat();
                makePortrait(100,100,(x,y)=>(x<12||x>=88||y<12||y>=88)?new byte[]{210,220,230}:new byte[]{132,84,60}).Estimate(cocoa);
                Check(cocoa.Fur.R>cocoa.Fur.B+15&&cocoa.Fur.R<175,"cocoa brown cat");
                var dim=new Coat();
                makePortrait(100,100,(x,y)=>(x<12||x>=88||y<12||y>=88)?new byte[]{22,22,25}:
                    y>76?new byte[]{185,186,180}:x<25?new byte[]{173,117,66}:
                    x<45?new byte[]{106,64,28}:x<64?new byte[]{131,101,72}:new byte[]{48,46,48}).Estimate(dim);
                Check(dim.Fur.R>dim.Fur.B+30&&dim.Stripes&&dim.Bib&&dim.Socks&&dim.Blaze,
                    "dim orange tabby keeps white markings and stripes");
                Preview(a);
                byte[] baseline=Frame(a);
                foreach(var field in new[]{"Fur","Stripe","Eye","Bib","Socks","Blaze"}) {
                    var c=new Coat();
                    var f=typeof(Coat).GetField(field);
                    if(f.FieldType==typeof(bool))f.SetValue(c,false);else f.SetValue(c,Colors.Red);
                    a.Reset(c);
                    Check(!Frame(a).SequenceEqual(baseline),"independent "+field);
                }
                Variants(a);
                CheckMarkings(a);
                CheckCollar(a);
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
                Check(toggle.IsChecked==false&&laser.IsVisible&&!arrow.IsVisible&&
                    studio.Find<Slider>("OpacitySlider").Value==100&&studio.Find<CheckBox>("SoundOn").IsChecked==false,
                    "legacy red dot, full opacity, and mute default");
                studio.LoadPreferences(new[]{"photo","100","system","45","sound"});
                Check(studio.Find<Slider>("OpacitySlider").Value==45&&studio.Find<TextBlock>("OpacityText").Text=="45%"&&
                    studio.Find<Image>("Pet").Opacity<0.5&&studio.Find<CheckBox>("SoundOn").IsChecked==true,
                    "opacity and sound preference round trip");
                studio.Startup.Set(true);
                Check(studio.Startup.IsEnabled(),"auto start enabled");
                studio.Startup.Set(false);
                Check(!studio.Startup.IsEnabled(),"auto start disabled");
                Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(
                    (string)typeof(AutoStart).GetField("keyPath",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(studio.Startup),false);
                studio.LoadPreferences(new[]{"black","55","system"});
                Check(toggle.IsChecked==true&&studio.Cat.Size==100,"preset size does not overwrite custom size");
                studio.LoadPreferences(new[]{"black","100","laser"});
                studio.Find<Slider>("Scale").Value=100;
                toggle.IsChecked=true;
                studio.Editor.UpdateLayout();
                Check(arrow.IsVisible&&!laser.IsVisible,"preview system cursor");
                Check(studio.Find<TextBlock>("TitleText").Text=="自定义","customization opens first");
                Save(root,"editor",width,height);
                Click(studio,"Preset1");
                Check(studio.Cat.Fur.B>studio.Cat.Fur.R&&studio.Cat.Stripes,"silver preset");
                Click(studio,"Part1");
                byte[] matching=Frame(a);
                studio.SetColor(4,Colors.SkyBlue);
                Check(studio.Cat.Odd&&!Frame(a).SequenceEqual(matching),"right iris visible independently");
                studio.SetColor(5,Colors.Pink);studio.SetColor(6,Colors.LightPink);
                studio.Editor.UpdateLayout();Save(root,"face",width,height);
                Click(studio,"Part2");studio.SetColor(7,Colors.Snow);studio.SetColor(8,Colors.SandyBrown);
                Check(studio.Cat.Split&&studio.Cat.Paws[0]!=studio.Cat.Paws[1],"asymmetric front socks");
                studio.Editor.UpdateLayout();Save(root,"paws",width,height);
                Click(studio,"Part3");
                var plain=Frame(a);
                Click(studio,"Wear1");var band=Frame(a);
                Click(studio,"Wear2");var bell=Frame(a);
                Check(!plain.SequenceEqual(band)&&!band.SequenceEqual(bell),"collar and bell have separate pixels");
                Click(studio,"Wear0");Check(plain.SequenceEqual(Frame(a)),"removing collar restores coat");
                Click(studio,"Wear2");studio.Editor.UpdateLayout();Save(root,"accessories",width,height);
                Click(studio,"Part4");Click(studio,"Shape01");Click(studio,"Shape11");
                Check(studio.Cat.Shape==3,"round fluffy build");
                studio.Editor.UpdateLayout();Save(root,"shape",width,height);
                var clone=studio.Cat.Copy();clone.Paws[2]=Colors.HotPink;
                Check(clone.Paws[2]!=studio.Cat.Paws[2],"copy does not share paw colors");
                var restored=Coat.Parse(studio.Cat.Lines());
                Check(restored.Lines().SequenceEqual(studio.Cat.Lines()),"new features round trip");
                Click(studio,"Shape21");Click(studio,"Shape31");
                Check(studio.Cat.Shape==15,"all four body controls combine");
                studio.Editor.UpdateLayout();Save(root,"bobtail",width,height);
                var legacy=Coat.Parse(studio.Cat.Lines().Take(10).ToArray());
                Check(legacy.Accessory==0&&!legacy.Odd&&legacy.Shape==0&&legacy.PawMask==15,"read legacy cat");
                Click(studio,"Part0");Click(studio,"Reset");
                Check(studio.Cat.Shape==0&&!studio.Cat.Odd&&!studio.Cat.Split&&studio.Cat.Accessory==0,"reset all details");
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
                Check(File.ReadAllLines(prefs).SequenceEqual(new[]{"black","100","system","100","mute"}),"save pointer without changing selected cat");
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
                File.WriteAllLines(book.Library,new[]{"Cats 1","1"}.Concat(new Coat{Name="旧猫"}.Lines().Take(10)));
                book=new CatBook(Path.GetDirectoryName(studio.Profile));
                Check(book.Entries[0].Cat.Name=="旧猫"&&book.Entries[1].Cat.Name=="团子","legacy library preserves active position");
                File.Delete(book.Library);
                File.Delete(prefs);
                File.Delete(studio.Profile);
                Directory.Delete(Path.GetDirectoryName(studio.Profile));
                report.WriteLine("OK");return 0;
            }catch(Exception e){report.WriteLine(e);return 1;}
        }
    }
}
