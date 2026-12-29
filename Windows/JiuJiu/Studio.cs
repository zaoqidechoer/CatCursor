using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Animation;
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
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr FindWindow(string className,string title);
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
    public readonly CatBook Book;
    string selectedCoat="photo";
    int currentPage=-1,presetSize=100;
    public Window Editor;
    public Coat Cat {get{return Book.Current.Cat;}}
    public Atlas Atlas;
    public Photo Photo {get{return Book.Current.Portrait;}set{Book.Current.Portrait=value;}}
    bool refreshing,closed,loading;
    int photoRequest;
    Button activeRow;
    TextBlock activeName;
    Image activeIcon,petImage;
    double lastScale,anchor;
    Rect bounds;
    bool saveOnly;
    public bool Saved {get; private set;}
    readonly Stopwatch clock=new Stopwatch();
    string preview="sit";
    readonly string[] commands={"Sit","Run","Paw","Roll","Spin","Sleep"};
    readonly string[] animations={"sit","run","pawLeft","roll","spinFall","sleep"};
    readonly double[] periods={4,1/2.27,.42,.64,2.2,3.6};
    int action;
    bool previewPaused;
    readonly string[] parts={"Stripes","Bib","Socks","Blaze"};
    readonly string[] labels={"毛色","条纹","眼睛","白毛"};
    readonly Button[] swatches=new Button[4];
    int selected;
    public T Find<T>(string name) where T:FrameworkElement {return (T)Editor.FindName(name);}
    static SolidColorBrush Brush(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}
    void Hint(string value){Find<TextBlock>("Hint").Text=value;}
    public Studio(bool test) {
        string folder=test?Path.Combine(Path.GetTempPath(),"CatCursor-"+Guid.NewGuid().ToString("N")):
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CatCursor.JiuJiu");
        Book=new CatBook(folder);
        Atlas=new Atlas(Cat);
        bounds=Atlas.Bounds(preview);
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("editor"))Editor=(Window)XamlReader.Load(s);
        Editor.MaxHeight=SystemParameters.WorkArea.Height;
        Editor.MaxWidth=SystemParameters.WorkArea.Width;
        var layout=(Grid)Editor.Content;
        double fit=Math.Min(1,Math.Min((Editor.MaxHeight-42)/722,(Editor.MaxWidth-16)/968));
        if(fit<1)layout.LayoutTransform=new ScaleTransform(fit,fit);
        for(int i=0;i<3;i++){
            int page=i;
            Find<Button>("Page"+i).Click+=delegate{Navigate(page);};
        }
        var arrow=Find<CheckBox>("KeepArrow");
        arrow.Checked+=delegate{PointerPreview();};
        arrow.Unchecked+=delegate{PointerPreview();};
        if(File.Exists(Book.Preferences))LoadPreferences(File.ReadAllLines(Book.Preferences));
        petImage=Find<Image>("Pet");
        PointerPreview();
        Navigate(1);
        Find<Button>("Cancel").Click+=delegate{Editor.Close();};
        Find<Button>("PausePreview").Click+=delegate{previewPaused=!previewPaused;UpdatePlayback();};
        Find<Button>("Add").Click+=delegate{AddCat(false);};
        Find<Button>("Duplicate").Click+=delegate{AddCat(true);};
        Find<Button>("Remove").Click+=delegate{
            if(MessageBox.Show(Editor,"从列表中移除「"+Cat.Name+"」？保存后生效。","删除猫咪",
                MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes){
                Book.Remove();SelectCat(Book.Current);
            }
        };
        for(int i=0;i<commands.Length;i++){
            int index=i;
            Find<Button>(commands[i]).Click+=delegate{Play(index);};
        }
        for(int i=0;i<4;i++){
            int index=i;
            Find<CheckBox>(parts[i]).Click+=delegate{Changed();};
            var b=new Button{Margin=new Thickness(0,0,6,0),Padding=new Thickness(2),FontSize=13,
                ToolTip="左键从照片取色，右键打开调色板"};
            b.Click+=delegate{selected=index;UpdatePalette();if(Photo==null)Choose(index);
                else Hint("点照片提取"+labels[index]+"，或右键色块自由调色。");};
            b.MouseRightButtonUp+=delegate{Choose(index);};
            swatches[i]=b;Find<Panel>("Palette").Children.Add(b);
        }
        Find<Slider>("Scale").ValueChanged+=delegate{Changed();};
        Find<TextBox>("Nickname").TextChanged+=delegate{Changed();};
        Find<Button>("Browse").Click+=delegate{Browse();};
        Find<Border>("Drop").MouseLeftButtonUp+=delegate(object o,System.Windows.Input.MouseButtonEventArgs e) {
            if(loading)return;
            if(Photo==null){Browse();return;}
            var img=Find<Image>("Picture");
            var p=e.GetPosition(img);
            double u=p.X/img.ActualWidth,v=p.Y/img.ActualHeight;
            if(u>=0&&v>=0&&u<=1&&v<=1)SetColor(selected,Photo.Sample(u,v));
        };
        Editor.AllowDrop=true;
        Editor.Drop+=async delegate(object o,DragEventArgs e) {
            var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(paths!=null&&paths.Length>0)await OpenPhoto(paths[0]);
        };
        Find<Button>("Reset").Click+=delegate{
            Book.Current.Cat=Book.Current.Original.Copy();Photo=null;SelectCat(Book.Current);
        };
        Find<Button>("Apply").Click+=delegate{Apply(currentPage==1);};
        Find<Button>("SaveOnly").Click+=delegate{Apply(false,true);};
        Editor.Closed+=delegate{closed=true;photoRequest++;CompositionTarget.Rendering-=Animate;};
        Editor.StateChanged+=delegate{UpdatePlayback();};
        SelectCat(Book.Current);
    }
    void AddCat(bool duplicate){
        Book.Add(duplicate);SelectCat(Book.Current);
        var box=Find<TextBox>("Nickname");box.Focus();box.SelectAll();
    }
    public void SelectCat(CatEntry entry){
        photoRequest++;Busy(false);Book.Current=entry;selected=0;
        var list=Find<Panel>("Cats");list.Children.Clear();
        foreach(var item in Book.Entries){
            bool current=item==entry;
            if(item.Icon==null){
                Atlas.Reset(item.Cat);Point point;
                item.Icon=Atlas.Draw("sit",0,0,out point);
            }
            var row=new Button{Height=54,Margin=new Thickness(0,0,0,5),Padding=new Thickness(8,4,8,4),
                HorizontalContentAlignment=HorizontalAlignment.Stretch,BorderBrush=Brushes.Transparent,
                Background=current?Brushes.White:Brushes.Transparent};
            var panel=new DockPanel();
            var icon=new Image{Source=item.Icon,Width=38,Height=38,Stretch=Stretch.Uniform};
            RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
            panel.Children.Add(icon);
            var text=new TextBlock{Text=item.Cat.Name,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(9,0,0,0),
                TextTrimming=TextTrimming.CharacterEllipsis,FontWeight=current?FontWeights.SemiBold:FontWeights.Normal};
            if(current){
                activeRow=row;activeName=text;activeIcon=icon;
                var check=new TextBlock{Text="\uE73E",FontFamily=new FontFamily("Segoe MDL2 Assets"),
                    Foreground=Brush("#007AFF"),VerticalAlignment=VerticalAlignment.Center};
                DockPanel.SetDock(check,Dock.Right);panel.Children.Add(check);
            }
            panel.Children.Add(text);row.Content=panel;
            row.Click+=delegate{if(item==Book.Current)Navigate(1);else SelectCat(item);};
            list.Children.Add(row);
        }
        Find<Button>("Remove").IsEnabled=Book.Entries.Count>1;
        Navigate(1);Refresh();Play(action);
        Editor.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>activeRow.BringIntoView()));
    }
    public void LoadPreferences(string[] lines){
        int size;
        if(lines.Length<2||!int.TryParse(lines[1],out size))return;
        selectedCoat=lines[0]=="orange"||lines[0]=="black"?lines[0]:"photo";
        if(size>=55&&size<=155){
            if(selectedCoat=="photo")Book.Current.Original.Size=Cat.Size=size;
            else presetSize=size;
        }
        Find<CheckBox>("KeepArrow").IsChecked=lines.Length>=3&&lines[2]=="system";
    }
    void PointerPreview(){
        bool system=Find<CheckBox>("KeepArrow").IsChecked==true;
        Find<FrameworkElement>("Arrow").Visibility=system?Visibility.Visible:Visibility.Hidden;
        Find<FrameworkElement>("Laser").Visibility=system?Visibility.Hidden:Visibility.Visible;
    }
    void Navigate(int page){
        string[] pages={"General","PhotoPage","Guide"};
        string[] titles={"桌面设置","自定义","互动指南"};
        Find<TextBlock>("TitleText").Text=titles[page];
        Find<Border>("PreviewSize").Visibility=page==1?Visibility.Visible:Visibility.Collapsed;
        Find<Panel>("Tools").Visibility=page==1?Visibility.Visible:Visibility.Collapsed;
        Find<Button>("Apply").Content=page==1?"保存并使用":"应用";
        Find<Button>("SaveOnly").Visibility=page==1&&selectedCoat!="photo"?Visibility.Visible:Visibility.Collapsed;
        for(int i=0;i<pages.Length;i++){
            var tab=Find<Button>("Page"+i);
            tab.Background=i==page?Brush("#007AFF"):Brushes.Transparent;
            tab.Foreground=i==page?Brushes.White:Brush("#1D1D1F");
            var panel=Find<Panel>(pages[i]);
            panel.Visibility=i==page?Visibility.Visible:Visibility.Collapsed;
            if(i==page&&page!=currentPage&&Editor.IsVisible&&SystemParameters.ClientAreaAnimation)
                panel.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.5,1,TimeSpan.FromMilliseconds(145)));
        }
        currentPage=page;UpdateSize();ShowStatus();
    }
    bool PresetSize {get{return selectedCoat!="photo"&&currentPage!=1;}}
    void UpdateSize(){
        int value=PresetSize?presetSize:Cat.Size;
        refreshing=true;
        Find<Slider>("Scale").Value=value;
        Find<TextBlock>("Percent").Text=value+"%";
        refreshing=false;
        if(petImage!=null&&activeIcon!=null)Render();
    }
    void ShowStatus(){
        string desktop=selectedCoat=="photo"?Cat.Name:selectedCoat=="black"?"黑猫":"橘猫";
        Find<TextBlock>("DesktopCat").Text=desktop;
        Find<TextBlock>("Status").Text=currentPage==1?
            (selectedCoat=="photo"?"保存全部修改，并让「"+Cat.Name+"」出现在桌面。":"仅保存会保留桌面上的"+desktop+"。"):
            "应用后返回桌面";
    }
    void Busy(bool value){
        loading=value;
        foreach(string n in new[]{"Apply","SaveOnly","Palette","Stripes","Socks","Bib","Blaze"})
            Find<FrameworkElement>(n).IsEnabled=!value;
        Find<Button>("Browse").Content=value?"正在取色…":Photo==null?"选择照片":"更换照片";
    }
    async void Browse() {
        var dialog=new Microsoft.Win32.OpenFileDialog{Title="选择一张猫咪照片",Filter="照片|*.png;*.jpg;*.jpeg;*.bmp"};
        if(dialog.ShowDialog(Editor)==true)await OpenPhoto(dialog.FileName);
    }
    public async Task OpenPhoto(string path) {
        Navigate(1);int request=++photoRequest;
        Busy(true);Hint("正在本机读取照片…");
        try {
            var coat=Cat.Copy();
            var next=await Task.Run(()=>{var photo=Photo.Load(path);photo.Estimate(coat);return photo;});
            if(request!=photoRequest||closed)return;
            coat.Name=Cat.Name;coat.Size=Cat.Size;
            Book.Current.Cat=coat;Photo=next;selected=0;Refresh();
        }catch(Exception) {
            if(request==photoRequest&&!closed)Hint("无法取色，请换一张清晰的 JPG、PNG 或 BMP 照片。");
        }finally{if(request==photoRequest&&!closed)Busy(false);}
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
            var panel=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
            panel.Children.Add(new Border{Width=24,Height=24,CornerRadius=new CornerRadius(12),
                Background=new SolidColorBrush(colors[j]),BorderThickness=new Thickness(1),BorderBrush=Brush("#20000000")});
            panel.Children.Add(new TextBlock{Text=labels[j],Margin=new Thickness(0,3,0,0),HorizontalAlignment=HorizontalAlignment.Center});
            swatches[j].Content=panel;
            bool picking=j==selected&&Photo!=null;
            swatches[j].BorderBrush=Brush(picking?"#007AFF":"#E4E6EB");
            swatches[j].Background=Brush(picking?"#EEF6FF":"#FAFBFD");
            swatches[j].ToolTip=colors[j].ToString().Remove(1,2)+"  ·  "+(Photo==null?"点击调色":"左键取色，右键调色");
        }
    }
    void Refresh() {
        refreshing=true;
        Find<TextBox>("Nickname").Text=Cat.Name;Find<Slider>("Scale").Value=PresetSize?presetSize:Cat.Size;
        bool[] values={Cat.Stripes,Cat.Bib,Cat.Socks,Cat.Blaze};
        for(int i=0;i<4;i++)Find<CheckBox>(parts[i]).IsChecked=values[i];
        Find<FrameworkElement>("Empty").Visibility=Photo==null?Visibility.Visible:Visibility.Hidden;
        Find<Image>("Picture").Source=Photo==null?null:Photo.Image;
        Hint(Photo==null?"点击色块自由调色，或导入照片提取颜色。":"已在本机估算花色。选色块后点击照片取色，右键色块可调色。");
        UpdatePalette();refreshing=false;Changed();UpdateCat();
    }
    void Changed() {
        if(refreshing)return;
        Cat.Name=Find<TextBox>("Nickname").Text.Trim();
        if(Cat.Name.Length==0)Cat.Name=Book.Current.Original.Name;
        int value=(int)Find<Slider>("Scale").Value;
        if(PresetSize)presetSize=value;else Cat.Size=value;
        Find<TextBlock>("Percent").Text=value+"%";
        Find<TextBlock>("Heading").Text=Cat.Name;
        activeName.Text=Cat.Name;
        ShowStatus();
        bool changed=Cat.Stripes!=Find<CheckBox>("Stripes").IsChecked||Cat.Bib!=Find<CheckBox>("Bib").IsChecked||
            Cat.Socks!=Find<CheckBox>("Socks").IsChecked||Cat.Blaze!=Find<CheckBox>("Blaze").IsChecked;
        Cat.Stripes=Find<CheckBox>("Stripes").IsChecked==true;
        Cat.Bib=Find<CheckBox>("Bib").IsChecked==true;
        Cat.Socks=Find<CheckBox>("Socks").IsChecked==true;
        Cat.Blaze=Find<CheckBox>("Blaze").IsChecked==true;
        if(changed)UpdateCat();
        else Render();
    }
    void UpdateCat(){
        Atlas.Reset(Cat);
        Point p;
        Book.Current.Icon=Atlas.Draw("sit",0,0,out p);
        activeIcon.Source=Find<Image>("Avatar").Source=Book.Current.Icon;
        Render();
    }
    public void Play(int index) {
        action=index;preview=animations[index];clock.Reset();previewPaused=false;
        bounds=Atlas.Bounds(preview);lastScale=0;
        for(int i=0;i<commands.Length;i++){
            var b=Find<Button>(commands[i]);
            b.Background=i==index?Brushes.White:Brushes.Transparent;
            b.Foreground=Brush(i==index?"#0067D4":"#393941");
        }
        Render();UpdatePlayback();
    }
    void UpdatePlayback(){
        var button=Find<Button>("PausePreview");
        button.Content=previewPaused?"\uE768":"\uE769";
        button.ToolTip=previewPaused?"继续预览":"暂停预览";
        CompositionTarget.Rendering-=Animate;
        if(previewPaused||Editor.WindowState==WindowState.Minimized||closed)clock.Stop();
        else{clock.Start();CompositionTarget.Rendering+=Animate;}
    }
    void Animate(object sender,EventArgs e){Render();}
    void Render() {
        double t=clock.Elapsed.TotalSeconds;
        double period=periods[action];
        bool single=action==2||action==3||action==4;
        double phase=single?Math.Min(1,(t%(period+.45))/period):t/period%1;
        DrawPhase(phase);
    }
    public void DrawPhase(double phase){
        Point offset;
        var bmp=Atlas.Draw(preview,preview=="run"?-Math.PI/2:-Math.PI/4,phase,out offset);
        double k=(preview=="run"?.83:preview=="pawLeft"?.88:1.04)*1.24/Atlas.Scale*(.64+.0036*(PresetSize?presetSize:Cat.Size));
        k=Math.Min(k,164/bounds.Height);
        if(petImage.Source==bmp&&lastScale==k)return;
        if(lastScale!=k){
            lastScale=k;
            anchor=Math.Min(155,173-bounds.Bottom*k);
            var shadow=Find<FrameworkElement>("Shadow");
            Canvas.SetTop(shadow,anchor-5);
            shadow.Width=158*k;Canvas.SetLeft(shadow,155-shadow.Width/2);
        }
        petImage.Source=bmp;petImage.Width=bmp.PixelWidth*k;petImage.Height=bmp.PixelHeight*k;
        Canvas.SetLeft(petImage,155+offset.X*k);Canvas.SetTop(petImage,anchor+offset.Y*k);
    }
    public void Edit() {
        Editor.Show();Editor.WindowState=WindowState.Normal;Editor.Activate();
    }
    void Apply(bool useCustom,bool only=false) {
        if(loading)return;
        try {
            Book.Save(useCustom?"photo":selectedCoat,Find<CheckBox>("KeepArrow").IsChecked==true,presetSize);
        } catch(Exception) {Find<TextBlock>("Status").Text="保存失败，请检查本地文件夹权限。";return;}
        Saved=true;saveOnly=only;Editor.Close();
    }
    public string Profile {get{return Book.Profile;}}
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
                    MessageBox.Show("请右键托盘图标，选择「自定义与设置」。如果正在运行原版，请先退出原版。");
                return 0;
            }
        }
        try {
            var studio=new Studio(false);
            studio.Edit();app.Run();
            if(!studio.Saved)return 0;
            if(child)return 10;
            if(studio.saveOnly)return 0;
            Process.Start(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"JiuJiu.exe"));
            return 0;
        }catch(InvalidDataException){
            MessageBox.Show("猫咪存档或动画资源无法读取，原文件已保留。");return 1;
        }catch(Exception){
            MessageBox.Show("请解压完整的酒酒程序包，确保 JiuJiu.Settings.exe 与 JiuJiu.exe 位于同一文件夹。");
            return 1;
        }
    }
}
