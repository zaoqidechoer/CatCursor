using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

sealed partial class Studio {
    int part;
    readonly string[] labels={"毛色","条纹","左眼","白毛","右眼","鼻子","耳内","左前","右前","左后","右后","项圈","铃铛"};
    readonly Button[] swatches=new Button[13];
    readonly int[][] channels={new[]{0,1,3},new[]{2,4,5,6},new[]{7,8,9,10},new[]{11,12}};
    readonly string[,] presets={
        {"橘白","#EFA258","#BB6329","#C9BE69","#FFF6E3","1111"},
        {"银灰","#A9B5C5","#576374","#98CE9A","#F4F7F8","1100"},
        {"奶牛","#32333D","#121721","#EDB95F","#FFFAF2","0111"},
        {"雪白","#FCF9F4","#D7C6BD","#6DBBE4","#FFFDF9","0000"},
        {"可可","#99604C","#5D3730","#B6D480","#FFE2C9","1010"}
    };
    void Segment(string prefix,int count,int current){
        for(int i=0;i<count;i++){
            var b=Find<Button>(prefix+i);
            b.Background=i==current?Brushes.White:Brushes.Transparent;
            b.Foreground=Brush(i==current?"#0067D4":"#383A45");
            b.FontWeight=i==current?FontWeights.SemiBold:FontWeights.Normal;
        }
    }
    void ShowPart(int index){
        part=index;selected=index<4?channels[index][0]:0;
        Segment("Part",5,index);
        for(int i=0;i<5;i++)Find<Panel>("Pane"+i).Visibility=i==index?Visibility.Visible:Visibility.Collapsed;
        UpdatePalette();
        Hint(index==1?"两只眼睛默认同色，单独设置右眼会自动开启异瞳。":
            index==3?"点击色块搭配项圈和铃铛，选择「无饰品」即可取下。":index==4?"四项可自由搭配，共有 16 种轮廓。":index==2?"勾选要上色的爪尖，点击色块可单独换色。":
            Photo==null?"点击色块调色，或拖入照片从中取色。":"选择色块后点照片取色，右键色块可直接调色。");
    }
    void WireOptions(){
        for(int j=0;j<5;j++){
            int index=j;
            Find<Button>("Part"+j).Click+=delegate{ShowPart(index);};
            var p=new StackPanel{Orientation=Orientation.Horizontal};
            p.Children.Add(new Border{Width=14,Height=14,CornerRadius=new CornerRadius(7),
                Background=Brush(presets[j,1]),BorderThickness=new Thickness(1),BorderBrush=Brush("#25000000")});
            p.Children.Add(new TextBlock{Text=presets[j,0],Margin=new Thickness(5,0,0,0)});
            var preset=new Button{Name="Preset"+index,Content=p,Margin=new Thickness(0,0,6,0),Padding=new Thickness(0),
                FontSize=12,ToolTip="应用"+presets[j,0]+"配色与花纹"};
            preset.Click+=delegate{ApplyPreset(index);};
            Editor.RegisterName(preset.Name,preset);
            Find<Panel>("Presets").Children.Add(preset);
        }
        for(int j=0;j<4;j++){
            int bit=1<<j;
            Find<CheckBox>(parts[j]).Click+=delegate{
                if(Find<CheckBox>("Socks").IsChecked==true&&Cat.PawMask==0)Cat.PawMask=15;
                Changed();SyncOptions();
            };
            Find<CheckBox>("Paw"+j).Click+=delegate{
                Cat.PawMask^=bit;Cat.Socks=Cat.PawMask!=0;CommitLook();
            };
            for(int k=0;k<2;k++){
                bool on=k!=0;
                Find<Button>("Shape"+j+k).Click+=delegate{
                    int next=on?Cat.Shape|bit:Cat.Shape&~bit;
                    if(next!=Cat.Shape){Cat.Shape=next;CommitLook();}
                };
            }
            foreach(int n in channels[j]){
                int index=n;
                var b=new Button{Margin=new Thickness(0,0,6,0),Padding=new Thickness(1),FontSize=13};
                b.Click+=delegate{
                    selected=index;UpdatePalette();
                    if(Photo==null)Choose(index);else Hint("点照片提取"+labels[index]+"，或右键色块自由调色。");
                };
                b.MouseRightButtonUp+=delegate{Choose(index);};
                swatches[index]=b;Find<Panel>("Paint"+j).Children.Add(b);
            }
        }
        for(int j=0;j<3;j++){
            int wear=j;
            Find<Button>("Wear"+j).Click+=delegate{Cat.Accessory=wear;CommitLook();};
        }
        Find<CheckBox>("Odd").Click+=delegate{Cat.Odd=!Cat.Odd;CommitLook();};
        Find<CheckBox>("Split").Click+=delegate{Cat.Split=!Cat.Split;CommitLook();};
        Find<Slider>("Strength").ValueChanged+=delegate{
            if(refreshing)return;
            Cat.Strength=(int)Find<Slider>("Strength").Value;
            Find<Slider>("Strength").ToolTip="条纹深浅 "+Cat.Strength+"%";
            QueueLook();
        };
    }
    // Collapse slider events arriving before the next layout pass.
    bool queued;
    void QueueLook(){
        if(queued)return;
        queued=true;
        Editor.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render,new Action(()=>{
            queued=false;if(!closed)UpdateCat();
        }));
    }
    void CommitLook(){SyncOptions();UpdateCat();}
    public void ApplyPreset(int i){
        Cat.Fur=Brush(presets[i,1]).Color;Cat.Stripe=Brush(presets[i,2]).Color;
        Cat.Eye=Brush(presets[i,3]).Color;Cat.White=Brush(presets[i,4]).Color;
        var flags=presets[i,5];
        Cat.Stripes=flags[0]=='1';Cat.Bib=flags[1]=='1';Cat.Socks=flags[2]=='1';Cat.Blaze=flags[3]=='1';
        Cat.PawMask=15;Cat.Strength=100;Cat.Split=false;Cat.Odd=false;
        for(int k=0;k<4;k++)Cat.Paws[k]=Cat.White;
        CommitLook();Hint("已应用"+presets[i,0]+"，可以继续微调各个部位。");
    }
    Color[] ColorsForEditor(){
        return new[]{Cat.Fur,Cat.Stripe,Cat.Eye,Cat.White,Cat.Odd?Cat.Right:Cat.Eye,Cat.Nose,Cat.Ear,
            Cat.Split?Cat.Paws[0]:Cat.White,Cat.Split?Cat.Paws[1]:Cat.White,
            Cat.Split?Cat.Paws[2]:Cat.White,Cat.Split?Cat.Paws[3]:Cat.White,Cat.Collar,Cat.Bell};
    }
    public void SetColor(int i,Color c){
        if(i==0)Cat.Fur=c;
        if(i==1){Cat.Stripe=c;Cat.Stripes=true;if(Cat.Strength==0)Cat.Strength=100;}
        if(i==2)Cat.Eye=c;
        if(i==3){Cat.White=c;if(!Cat.Split)for(int j=0;j<4;j++)Cat.Paws[j]=c;}
        if(i==4){Cat.Right=c;Cat.Odd=true;}
        if(i==5)Cat.Nose=c;
        if(i==6)Cat.Ear=c;
        if(i>=7&&i<=10){
            if(!Cat.Split)for(int j=0;j<4;j++)Cat.Paws[j]=Cat.White;
            Cat.Socks=Cat.Split=true;Cat.PawMask|=1<<(i-7);Cat.Paws[i-7]=c;
        }
        if(i==11){Cat.Collar=c;if(Cat.Accessory==0)Cat.Accessory=1;}
        if(i==12){Cat.Bell=c;Cat.Accessory=2;}
        CommitLook();Hint("已更新"+labels[i]+"。");
    }
    void SyncOptions(){
        refreshing=true;
        bool[] values={Cat.Stripes,Cat.Bib,Cat.Socks,Cat.Blaze};
        for(int i=0;i<4;i++){
            Find<CheckBox>(parts[i]).IsChecked=values[i];
            Find<CheckBox>("Paw"+i).IsChecked=(Cat.PawMask&(1<<i))!=0;
            Segment("Shape"+i,2,(Cat.Shape>>i)&1);
        }
        Segment("Wear",3,Cat.Accessory);
        Find<CheckBox>("Odd").IsChecked=Cat.Odd;
        Find<CheckBox>("Split").IsChecked=Cat.Split;
        Find<Slider>("Strength").Value=Cat.Strength;
        Find<Slider>("Strength").IsEnabled=Cat.Stripes;
        Find<Slider>("Strength").Opacity=Cat.Stripes?1:.45;
        Find<Slider>("Strength").ToolTip="条纹深浅 "+Cat.Strength+"%";
        refreshing=false;
        UpdatePalette();
    }
    void UpdatePalette(){
        if(part>=4)return;
        var colors=ColorsForEditor();
        foreach(int j in channels[part]){
            var panel=new StackPanel{Orientation=Orientation.Horizontal};
            panel.Children.Add(new Border{Width=22,Height=22,CornerRadius=new CornerRadius(11),
                Background=new SolidColorBrush(colors[j]),BorderThickness=new Thickness(1),BorderBrush=Brush("#22000000")});
            panel.Children.Add(new TextBlock{Text=labels[j],Margin=new Thickness(6,0,0,0),VerticalAlignment=VerticalAlignment.Center});
            swatches[j].Content=panel;
            bool picking=j==selected&&Photo!=null;
            swatches[j].BorderBrush=Brush(picking?"#007AFF":"#E3E6EB");
            swatches[j].Background=Brush(picking?"#EEF6FF":"#FAFBFD");
            swatches[j].ToolTip=colors[j].ToString().Remove(1,2)+"  ·  "+(Photo==null?"点击调色":"左键取色，右键调色");
        }
    }
}
