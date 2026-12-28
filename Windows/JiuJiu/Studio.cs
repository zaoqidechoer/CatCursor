using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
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
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr FindWindow(string className,string title);
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
    readonly string preferences;
    readonly string[] initial;
    string selectedCoat="photo";
    public Window Editor;
    public Coat Cat;
    public Atlas Atlas;
    public Photo Photo;
    bool refreshing;
    public bool Saved {get; private set;}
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
        preferences=Path.Combine(Path.GetDirectoryName(profile),"preferences.txt");
        initial=Cat.Lines();
        Atlas=new Atlas(Cat);
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("editor"))Editor=(Window)XamlReader.Load(s);
        Editor.MaxHeight=SystemParameters.WorkArea.Height;
        Editor.MaxWidth=SystemParameters.WorkArea.Width;
        var layout=(Grid)Editor.Content;
        double fit=Math.Min(1,Math.Min((Editor.MaxHeight-42)/678,(Editor.MaxWidth-16)/908));
        if(fit<1)layout.LayoutTransform=new ScaleTransform(fit,fit);
        for(int i=0;i<3;i++){
            int page=i;
            Find<Button>("Page"+i).Click+=delegate{Navigate(page);};
        }
        var arrow=Find<CheckBox>("KeepArrow");
        arrow.Checked+=delegate{PointerPreview();};
        arrow.Unchecked+=delegate{PointerPreview();};
        if(File.Exists(preferences))LoadPreferences(File.ReadAllLines(preferences));
        PointerPreview();
        Navigate(0);
        Find<Button>("Cancel").Click+=delegate{Editor.Close();};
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
        Editor.Closed+=delegate{CompositionTarget.Rendering-=Animate;};

        Refresh();Play(0);
    }
    public void LoadPreferences(string[] lines){
        int size;
        if(lines.Length<2||!int.TryParse(lines[1],out size))return;
        selectedCoat=lines[0]=="orange"||lines[0]=="black"?lines[0]:"photo";
        if(size>=55&&size<=155)Cat.Size=size;
        Find<CheckBox>("KeepArrow").IsChecked=lines.Length>=3&&lines[2]=="system";
    }
    void PointerPreview(){
        bool system=Find<CheckBox>("KeepArrow").IsChecked==true;
        Find<FrameworkElement>("Arrow").Visibility=system?Visibility.Visible:Visibility.Hidden;
        Find<FrameworkElement>("Laser").Visibility=system?Visibility.Hidden:Visibility.Visible;
    }
    void Navigate(int page){
        string[] pages={"General","PhotoPage","Guide"};
        string[] titles={"通用","照片与花色","互动指南"};
        Find<TextBlock>("TitleText").Text=titles[page];
        Find<Button>("Reset").Visibility=page==1?Visibility.Visible:Visibility.Collapsed;
        for(int i=0;i<pages.Length;i++){
            var tab=Find<Button>("Page"+i);
            tab.Background=i==page?Brush("#007AFF"):Brushes.Transparent;
            tab.Foreground=i==page?Brushes.White:Brush("#1D1D1F");
            Find<Panel>(pages[i]).Visibility=i==page?Visibility.Visible:Visibility.Collapsed;
        }
    }
    void Browse() {
        var dialog=new Microsoft.Win32.OpenFileDialog{Title="选择一张猫咪照片",Filter="照片|*.png;*.jpg;*.jpeg;*.bmp"};
        if(dialog.ShowDialog(Editor)==true)OpenPhoto(dialog.FileName);
    }
    public void OpenPhoto(string path) {
        Navigate(1);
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
        UpdatePalette();UpdateCat();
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
            swatches[j].BorderBrush=Brush(j==selected?"#007AFF":"#DEDEE3");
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
        UpdateCat();
    }
    void UpdateCat(){
        Atlas.Reset(Cat);
        Point p;
        Find<Image>("Avatar").Source=Atlas.Draw("sit",0,0,out p);
        Render();
    }
    public void Play(int index) {
        preview=animations[index];clock.Restart();
        for(int i=0;i<4;i++){
            var b=Find<Button>(commands[i]);
            b.Background=i==index?Brushes.White:Brushes.Transparent;
            b.Foreground=Brush(i==index?"#0067D4":"#393941");
        }
        Render();
        CompositionTarget.Rendering-=Animate;
        if(index!=0)CompositionTarget.Rendering+=Animate;
    }
    void Animate(object sender,EventArgs e) { Render(); }
    void Render() {
        double t=clock.Elapsed.TotalSeconds;
        double phase=preview=="sit"?0:preview=="sleep"?t/3.6%1:preview=="run"?t*2.27%1:Math.Min(1,(t%1.2)/.42);
        Point offset;
        var bmp=Atlas.Draw(preview,preview=="run"?-Math.PI/2:-Math.PI/4,phase,out offset);
        var img=Find<Image>("Pet");
        double k=(preview=="run"?.83:preview=="pawLeft"?.88:1.04)*1.22/Atlas.Scale;
        img.Source=bmp;img.Width=bmp.PixelWidth*k;img.Height=bmp.PixelHeight*k;
        Canvas.SetLeft(img,155+offset.X*k);Canvas.SetTop(img,140+offset.Y*k);
    }
    public void Edit() {
        Refresh();Play(0);Editor.Show();Editor.WindowState=WindowState.Normal;Editor.Activate();
    }
    void Apply() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(profile));
            var lines=Cat.Lines();
            bool edited=initial[0]!=lines[0]||!initial.Skip(2).SequenceEqual(lines.Skip(2));
            File.WriteAllLines(profile,lines);
            File.WriteAllLines(preferences,new[]{edited?"photo":selectedCoat,lines[1],
                Find<CheckBox>("KeepArrow").IsChecked==true?"system":"laser"});
        } catch(Exception) {Find<TextBlock>("Status").Text="设置无法保存，请检查本地文件夹权限。";return;}
        Saved=true;Editor.Close();
    }
    public string Profile {get{return profile;}}
    [STAThread] public static int Main(string[] args) {
        var app=new Application();
        if(args.Length>0&&args[0]=="--test")return Checks.Run(args);
        bool child=args.Length>0&&args[0]=="--edit";
        if(!child){
            System.Threading.Mutex existing;
            if(System.Threading.Mutex.TryOpenExisting("Local\\CatCursor.Windows",out existing)){
                existing.Dispose();
                var hwnd=FindWindow("CatCursor.Native","JiuJiu.Control");
                if(hwnd==IntPtr.Zero||!PostMessage(hwnd,0x8003,IntPtr.Zero,IntPtr.Zero))
                    MessageBox.Show("请右键托盘图标，选择「设置与花色」。如果正在运行原版，请先退出原版。");
                return 0;
            }
        }
        try {
            var studio=new Studio(false);
            studio.Edit();app.Run();
            if(!studio.Saved)return 0;
            if(child)return 10;
            Process.Start(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"JiuJiu.exe"));
            return 0;
        }catch(Exception){
            MessageBox.Show("请解压完整的酒酒程序包，确保 JiuJiu.Settings.exe 与 JiuJiu.exe 位于同一文件夹。");
            return 1;
        }
    }
}
