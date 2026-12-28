using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using System.Diagnostics;
using Forms=System.Windows.Forms;

sealed class Studio {
    readonly string profile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CatCursor.JiuJiu","coat.txt");
    public Window Editor;
    public Coat Cat;
    public Atlas Atlas;
    public Photo Photo;
    DesktopPet pet;
    Forms.NotifyIcon tray;
    Forms.ToolStripItem pause;
    bool paused,refreshing,quitting;
    readonly Stopwatch clock=Stopwatch.StartNew();
    string preview="sit";
    readonly string[] commands={"Sit","Run","Paw","Sleep"};
    readonly string[] animations={"sit","run","pawLeft","sleep"};
    readonly string[] parts={"Stripes","Bib","Socks","Blaze"};
    readonly string[] labels={"毛色","条纹","眼睛","白毛"};
    readonly Button[] swatches=new Button[4];
    int selected;
    public T Find<T>(string name) where T:FrameworkElement {return (T)Editor.FindName(name);}
    static SolidColorBrush Brush(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}
    void Hint(string value){Find<TextBlock>("Hint").Text=value;}
    public Studio(bool test) {
        if(test)profile=Path.Combine(Path.GetTempPath(),"CatCursor-"+Guid.NewGuid().ToString("N"),"coat.txt");
        Cat=test?new Coat():Coat.Read(profile);
        Atlas=new Atlas(Cat);
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("editor"))Editor=(Window)XamlReader.Load(s);
        Editor.MaxHeight=SystemParameters.WorkArea.Height;
        Editor.MaxWidth=SystemParameters.WorkArea.Width;
        var layout=(Grid)Editor.Content;
        double fit=Math.Min(1,Math.Min((Editor.MaxHeight-42)/590,(Editor.MaxWidth-16)/830));
        if(fit<1)layout.LayoutTransform=new ScaleTransform(fit,fit);
        for(int i=0;i<4;i++) {
            int index=i;
            Find<Button>(commands[i]).Click+=delegate{Play(index);};
            Find<CheckBox>(parts[i]).Click+=delegate{Changed();};
            var b=new Button{Margin=new Thickness(0,0,5,0),Padding=new Thickness(4),FontSize=13,
                ToolTip="点选后从照片取色，右键打开调色板"};
            b.Click+=delegate{selected=index;UpdatePalette();if(Photo==null)Choose(index);
                else Hint("点击照片中的"+labels[index]+"取色，或右键色块打开调色板。");};
            b.MouseRightButtonUp+=delegate{Choose(index);};
            swatches[i]=b;Find<Panel>("Palette").Children.Add(b);
        }
        Find<Slider>("Scale").ValueChanged+=delegate{Changed();};
        Find<TextBox>("Nickname").TextChanged+=delegate{Changed();};
        Find<Button>("Browse").Click+=delegate{Browse();};
        Find<Border>("Drop").MouseLeftButtonUp+=delegate(object o,System.Windows.Input.MouseButtonEventArgs e) {
            if(Photo==null){Browse();return;}
            var img=Find<Image>("Picture");
            var p=e.GetPosition(img);
            double u=p.X/img.ActualWidth,v=p.Y/img.ActualHeight;
            if(u>=0&&v>=0&&u<=1&&v<=1)SetColor(selected,Photo.Sample(u,v));
        };
        Editor.AllowDrop=true;
        Editor.Drop+=delegate(object o,DragEventArgs e) {
            var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(paths!=null&&paths.Length>0)OpenPhoto(paths[0]);
        };
        Find<Button>("Reset").Click+=delegate{
            Cat=new Coat{Name=Cat.Name,Size=Cat.Size};Photo=null;selected=0;Refresh();Play(0);
        };
        Find<Button>("Apply").Click+=delegate{Apply();};
        Editor.Closing+=delegate(object s,System.ComponentModel.CancelEventArgs args){
            if(tray!=null&&!quitting){
                args.Cancel=true;Editor.Hide();CompositionTarget.Rendering-=Animate;
                Cat=Coat.Read(profile);Atlas.Reset(Cat);pet.Pause(paused);
            }
        };
        Editor.Closed+=delegate{CompositionTarget.Rendering-=Animate;};

        Refresh();Play(0);
    }
    void Browse() {
        var dialog=new Microsoft.Win32.OpenFileDialog{Title="选择一张猫咪照片",Filter="照片|*.png;*.jpg;*.jpeg;*.bmp"};
        if(dialog.ShowDialog(Editor)==true)OpenPhoto(dialog.FileName);
    }
    public void OpenPhoto(string path) {
        try {
            var next=Photo.Load(path);
            next.Estimate(Cat);
            Photo=next;selected=0;Refresh();Play(0);
        }catch(Exception) {Hint("照片无法读取或颜色太少，请换一张清晰的 JPG 或 PNG 照片。");}
    }
    void Choose(int i) {
        var p=ColorsForEditor()[i];
        using(var d=new Forms.ColorDialog{FullOpen=true,Color=System.Drawing.Color.FromArgb(p.R,p.G,p.B)})
            if(d.ShowDialog()==Forms.DialogResult.OK)SetColor(i,Color.FromRgb(d.Color.R,d.Color.G,d.Color.B));
    }
    Color[] ColorsForEditor(){return new[]{Cat.Fur,Cat.Stripe,Cat.Eye,Cat.White};}
    void SetColor(int i,Color c) {
        if(i==0)Cat.Fur=c;
        if(i==1){Cat.Stripe=c;Cat.Stripes=true;Find<CheckBox>("Stripes").IsChecked=true;}
        if(i==2)Cat.Eye=c;
        if(i==3)Cat.White=c;
        UpdatePalette();Atlas.Reset(Cat);Render();
        Hint("已更新"+labels[i]+"。点色块再点照片，可继续取色。");
    }
    void UpdatePalette() {
        var colors=ColorsForEditor();
        for(int j=0;j<4;j++) {
            var panel=new StackPanel{Orientation=Orientation.Horizontal};
            panel.Children.Add(new Border{Width=20,Height=20,CornerRadius=new CornerRadius(10),
                Background=new SolidColorBrush(colors[j]),BorderThickness=new Thickness(1),BorderBrush=Brush("#20000000")});
            panel.Children.Add(new TextBlock{Text=labels[j],Margin=new Thickness(6,0,0,0),VerticalAlignment=VerticalAlignment.Center});
            swatches[j].Content=panel;
            swatches[j].BorderBrush=Brush(j==selected?"#3C8067":"#DFE5DF");
        }
    }
    void Refresh() {
        refreshing=true;
        Find<TextBox>("Nickname").Text=Cat.Name;Find<Slider>("Scale").Value=Cat.Size;
        bool[] values={Cat.Stripes,Cat.Bib,Cat.Socks,Cat.Blaze};
        for(int i=0;i<4;i++)Find<CheckBox>(parts[i]).IsChecked=values[i];
        Find<FrameworkElement>("Empty").Visibility=Photo==null?Visibility.Visible:Visibility.Hidden;
        Find<Image>("Picture").Source=Photo==null?null:Photo.Image;
        Hint(Photo==null?"点击色块自由调色，或导入照片提取颜色。":"已在本机估算花色。选色块后点击照片取色，右键色块可调色。");
        UpdatePalette();refreshing=false;Changed();
    }
    void Changed() {
        if(refreshing)return;
        Cat.Name=Find<TextBox>("Nickname").Text.Trim();
        if(Cat.Name.Length==0)Cat.Name="酒酒";
        Cat.Size=(int)Find<Slider>("Scale").Value;
        Find<TextBlock>("Percent").Text=Cat.Size+"%";
        Find<TextBlock>("Heading").Text=Cat.Name;
        Editor.Title=Cat.Name+" · CatCursor";
        Cat.Stripes=Find<CheckBox>("Stripes").IsChecked==true;
        Cat.Bib=Find<CheckBox>("Bib").IsChecked==true;
        Cat.Socks=Find<CheckBox>("Socks").IsChecked==true;
        Cat.Blaze=Find<CheckBox>("Blaze").IsChecked==true;
        Atlas.Reset(Cat);Render();
    }
    public void Play(int index) {
        preview=animations[index];clock.Restart();
        for(int i=0;i<4;i++){
            var b=Find<Button>(commands[i]);
            b.Background=Brush(i==index?"#245846":"#F9FBF7");
            b.Foreground=i==index?Brushes.White:Brush("#284339");
        }
        Render();
        CompositionTarget.Rendering-=Animate;
        if(index!=0)CompositionTarget.Rendering+=Animate;
    }
    void Animate(object sender,EventArgs e) { Render(); }
    void Render() {
        double t=clock.Elapsed.TotalSeconds;
        double phase=preview=="sit"?1:preview=="sleep"?t/3.6%1:preview=="run"?t*1.8%1:Math.Min(1,t%1.2*1.7);
        Point offset;
        var bmp=Atlas.Draw(preview,preview=="run"?-1.2:0,phase,out offset);
        var img=Find<Image>("Pet");
        double k=(preview=="run"?.83:preview=="pawLeft"?.88:1.04)*2.5/Atlas.Scale;
        img.Source=bmp;img.Width=bmp.PixelWidth*k;img.Height=bmp.PixelHeight*k;
        Canvas.SetLeft(img,179+offset.X*k);Canvas.SetTop(img,296+offset.Y*k);
    }
    public void Edit() {
        if(pet!=null)pet.Pause(true);
        Refresh();Play(0);Editor.Show();Editor.WindowState=WindowState.Normal;Editor.Activate();
    }
    void Apply() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(profile));
            File.WriteAllLines(profile,Cat.Lines());
        } catch(Exception) {Hint("设置无法保存，请检查当前账户的本地文件夹权限。");return;}
        CompositionTarget.Rendering-=Animate;Editor.Hide();
        Photo=null;Find<Image>("Picture").Source=null;
        if(tray==null) {
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("编辑我的猫",null,delegate{Edit();});
            pause=menu.Items.Add("暂停跟随",null,delegate{
                TogglePause();
            });
            menu.Items.Add("退出",null,delegate{
                Quit();
            });
            tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath),ContextMenuStrip=menu};
            tray.DoubleClick+=delegate{Edit();};
        }
        tray.Text=Cat.Name+" · 双击编辑，右键暂停或退出";tray.Visible=true;
        if(pet!=null)pet.Dispose();
        pet=new DesktopPet(Atlas,Cat);paused=false;pause.Text="暂停跟随";pet.Pause(false);
    }
    public void TogglePause() {
        paused=!paused;pause.Text=paused?"继续跟随":"暂停跟随";pet.Pause(paused||Editor.IsVisible);
    }
    public void Quit(){
        quitting=true;tray.Visible=false;tray.Dispose();pet.Dispose();Editor.Close();
    }
    public bool Following {get{return pet!=null && pet.ClickThrough && !paused && !Editor.IsVisible;}}
    public string Profile {get{return profile;}}
    [STAThread] public static int Main(string[] args) {
        var app=new Application();
        if(args.Length>0&&args[0]=="--benchmark")return Benchmark.Run(app);
        if(args.Length>0&&args[0]=="--test")return Checks.Run(args);
        bool first;
        using(var mutex=new System.Threading.Mutex(true,"Local\\CatCursor.JiuJiu",out first)){
            if(!first){MessageBox.Show("猫咪已经在运行，双击任务栏托盘里的猫咪即可打开设置。");return 0;}
            var studio=new Studio(false);
            app.ShutdownMode=ShutdownMode.OnMainWindowClose;
            app.MainWindow=studio.Editor;
            studio.Edit();
            return app.Run();
        }
    }
}