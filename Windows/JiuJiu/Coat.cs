using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Linq;

sealed class Coat {
    public string Name = "酒酒";
    public int Size = 105;
    public bool Stripes = true, Bib = true, Socks = true, Blaze = true;
    public Color Fur = Rgb(239,162,88), Stripe = Rgb(187,99,41), Eye = Rgb(201,190,105), White = Rgb(255,246,227);
    public static Color Rgb(int r,int g,int b) {
        return Color.FromRgb((byte)Math.Min(255,r),(byte)Math.Min(255,g),(byte)Math.Min(255,b));
    }
    public int Shape,Accessory,PawMask=15,Strength=100;
    public bool Odd,Split;
    public Color Right=Rgb(95,178,224),Nose=Rgb(229,134,131),Ear=Rgb(243,179,164),
        Collar=Rgb(38,133,190),Bell=Rgb(255,197,48);
    public Color[] Paws=Enumerable.Repeat(Rgb(255,246,227),4).ToArray();
    Color Paw(int i){return Socks&&(PawMask&(1<<i))!=0?(Split?Paws[i]:White):Fur;}
    public Color[] Pigments() {
        int v=Stripes?Strength:0;
        var stripe=Rgb((Fur.R*(100-v)+Stripe.R*v)/100,(Fur.G*(100-v)+Stripe.G*v)/100,(Fur.B*(100-v)+Stripe.B*v)/100);
        return new[]{Fur,stripe,Eye,Bib?White:Fur,Paw(0),Blaze?White:Fur,Odd?Right:Eye,Nose,Ear,Paw(1),Paw(2),Paw(3)};
    }
    public string[] Lines() {
        var extra=new object[]{"v3",Shape,Accessory,PawMask,Strength,Odd?1:0,Split?1:0,Right,Nose,Ear,Collar,Bell,Paws[0],Paws[1],Paws[2],Paws[3]};
        return new[]{Name,Size.ToString(),Fur.ToString(),Stripe.ToString(),Eye.ToString(),White.ToString(),
            Stripes.ToString(),Bib.ToString(),Socks.ToString(),Blaze.ToString(),String.Join(" ",extra)};
    }
    public Coat Copy(){var c=(Coat)MemberwiseClone();c.Paws=(Color[])Paws.Clone();return c;}
    public static Coat Read(string path) {
        if(!File.Exists(path))return new Coat();
        try {return Parse(File.ReadAllLines(path));}
        catch(Exception){return new Coat();}
    }
    static int Number(string value,int max){
        int n;if(!Int32.TryParse(value,out n)||n<0||n>max)throw new InvalidDataException();return n;
    }
    static Color ColorValue(string value){
        if(value.Length!=9||!value.StartsWith("#FF"))throw new InvalidDataException();
        return (Color)ColorConverter.ConvertFromString(value);
    }
    public static Coat Parse(string[] v){
        if((v.Length!=10&&v.Length!=11)||v[0].Length>12||String.IsNullOrWhiteSpace(v[0]))throw new InvalidDataException();
        var c=new Coat{Name=v[0],Size=Math.Max(55,Math.Min(155,Int32.Parse(v[1]))),
            Fur=ColorValue(v[2]),Stripe=ColorValue(v[3]),Eye=ColorValue(v[4]),White=ColorValue(v[5]),
            Stripes=bool.Parse(v[6]),Bib=bool.Parse(v[7]),Socks=bool.Parse(v[8]),Blaze=bool.Parse(v[9])};
        c.Paws=Enumerable.Repeat(c.White,4).ToArray();
        if(v.Length==10)return c;
        var e=v[10].Split(' ');
        if(e.Length!=16||e[0]!="v3")throw new InvalidDataException();
        c.Shape=Number(e[1],15);c.Accessory=Number(e[2],2);c.PawMask=Number(e[3],15);c.Strength=Number(e[4],100);
        c.Odd=Number(e[5],1)==1;c.Split=Number(e[6],1)==1;
        c.Right=ColorValue(e[7]);c.Nose=ColorValue(e[8]);c.Ear=ColorValue(e[9]);c.Collar=ColorValue(e[10]);c.Bell=ColorValue(e[11]);
        for(int i=0;i<4;i++)c.Paws[i]=ColorValue(e[i+12]);
        return c;
    }
}

sealed class Photo {
    public BitmapSource Image;
    readonly byte[] pixels;
    readonly int w,h;
    public static Photo Load(string path) {
        using(var stream=File.OpenRead(path)) {
            var frame=BitmapFrame.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            int width=frame.PixelWidth,height=frame.PixelHeight;
            if((long)width*height>80000000 || Math.Min(width,height)<8)throw new InvalidDataException();
            int rotation=1;
            try {
                var meta=frame.Metadata as BitmapMetadata;
                if(meta!=null) rotation=Convert.ToInt32(meta.GetQuery("/app1/ifd/{ushort=274}"));
            } catch(NotSupportedException) {}
            stream.Position=0;
            var img=new BitmapImage();
            img.BeginInit();
            img.StreamSource=stream;
            img.CacheOption=BitmapCacheOption.OnLoad;
            if(width>=height)img.DecodePixelWidth=Math.Min(width,960);
            else img.DecodePixelHeight=Math.Min(height,960);
            img.Rotation=rotation==6?Rotation.Rotate90:rotation==8?Rotation.Rotate270:rotation==3?Rotation.Rotate180:Rotation.Rotate0;
            img.EndInit();
            return new Photo(img);
        }
    }
    public Photo(BitmapSource input) {
        Image=new FormatConvertedBitmap(input,PixelFormats.Bgra32,null,0);
        w=Image.PixelWidth; h=Image.PixelHeight;
        pixels=new byte[w*h*4];
        Image.CopyPixels(pixels,w*4,0);
        Image.Freeze();
    }
    public Color Sample(double u,double v) {
        int x=(int)(u*(w-1)),y=(int)(v*(h-1)),r=0,g=0,b=0,n=0;
        for(int j=Math.Max(0,y-2);j<=Math.Min(h-1,y+2);j++)
        for(int i=Math.Max(0,x-2);i<=Math.Min(w-1,x+2);i++){
            int k=4*(j*w+i);
            if(pixels[k+3]<128)continue;
            b+=pixels[k];g+=pixels[k+1];r+=pixels[k+2];n++;
        }
        return n==0?Colors.White:Coat.Rgb(r/n,g/n,b/n);
    }
    // A central portrait heuristic. Ignore bright margins and sample the
    // upper midtones to retain ginger fur even in a backlit photo.
    public void Estimate(Coat c) {
        var warm=new List<Color>(); var neutral=new List<Color>();
        var eyes=new List<Color>(); var brightness=new List<int>(); var silver=new List<int>();
        for(int y=12;y<89;y++)for(int x=12;x<89;x++) {
            Color p=Sample(x/100.0,y/100.0);
            int r=p.R,g=p.G,b=p.B;
            brightness.Add(g);
            if(y>44&&Math.Abs(r-b)<38&&Math.Abs(r-g)<35)silver.Add(g);
            if(r>g+13&&g>b+8&&r-b>32&&r>55)warm.Add(p);
            else if(Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b))<45)neutral.Add(p);
            if(y>25&&y<62&&g>75&&((g>b+26&&g>=r-17)||(b>r+20&&b>95&&g>r+8)))eyes.Add(p);
        }
        bool ginger=warm.Count>Math.Max(320,neutral.Count*.26);
        var pool=ginger?warm:neutral;
        if(pool.Count<30)throw new InvalidDataException();
        pool.Sort((a,b)=>a.G.CompareTo(b.G));
        var main=pool[(int)(pool.Count*.67)];
        var low=pool[(int)(pool.Count*.22)];
        if(ginger){
            double light=Math.Max(.88,Math.Min(1.7,222.0/main.R));
            c.Fur=Coat.Rgb((int)(main.R*light)+12,(int)(main.G*light),(int)(main.B*light*.92));
            c.Stripe=Coat.Rgb(Math.Max(c.Fur.R*74/100,Math.Min(c.Fur.R*81/100,(int)(low.R*light))),(int)(c.Fur.G*.63),(int)(c.Fur.B*.5));
        } else {
            c.Fur=main; c.Stripe=Coat.Rgb(low.R*8/10,low.G*8/10,low.B*8/10);
        }
        c.Stripes=main.G-low.G>24;
        brightness.Sort();
        int threshold=Math.Max(100,Math.Min(165,brightness[brightness.Count*9/10]));
        c.Bib=c.Blaze=c.Socks=silver.Count(g=>g>threshold)>90;
        c.White=Coat.Rgb(255,248,235);
        if(eyes.Count>12) {
            var eye=eyes.OrderBy(p=>p.G).ElementAt(eyes.Count*2/3);
            c.Eye=Coat.Rgb(eye.R+30,eye.G+32,eye.B+12);
        } else c.Eye=Coat.Rgb(211,188,98);
    }
}

sealed class Atlas {
    public sealed class Frame {
        public int X,Y,W,H,Length,Extra;
        public long Offset;
    }
    sealed class Clip {
        public int Directions,Count;
        public Frame[] Frames;
    }
    // Read the photo frames from the native executable as data only.
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);
    [DllImport("kernel32.dll")] static extern IntPtr FindResource(IntPtr module, IntPtr id,IntPtr type);
    [DllImport("kernel32.dll")] static extern IntPtr LoadResource(IntPtr module, IntPtr resource);
    [DllImport("kernel32.dll")] static extern IntPtr LockResource(IntPtr data);
    [DllImport("kernel32.dll")] static extern int SizeofResource(IntPtr module, IntPtr resource);
    [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr module);
    static Stream ReadFrames(int shape) {
        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"JiuJiu.exe");
        var module=LoadLibraryEx(path,IntPtr.Zero,2);
        if(module==IntPtr.Zero)throw new FileNotFoundException(path);
        try {
            var resource=FindResource(module,new IntPtr(103),new IntPtr(10));
            if(resource==IntPtr.Zero)throw new InvalidDataException();
            long total=SizeofResource(module,resource);
            var pixels=LockResource(LoadResource(module,resource));
            if(pixels==IntPtr.Zero)throw new InvalidDataException();
            var lengths=new int[16];
            if(total<64)throw new InvalidDataException();
            Marshal.Copy(pixels,lengths,0,16);
            if(lengths.Any(n=>n<16)||lengths.Sum(n=>(long)n)+64!=total)throw new InvalidDataException();
            var bytes=new byte[lengths[shape]];
            Marshal.Copy(IntPtr.Add(pixels,64+lengths.Take(shape).Sum()),bytes,0,bytes.Length);
            return new MemoryStream(bytes,false);
        } finally {FreeLibrary(module);}
    }
    Stream data;
    int currentShape=-1,accessory;
    uint collar,bell;
    readonly Dictionary<string,Clip> clips=new Dictionary<string,Clip>();
    readonly Dictionary<Frame,BitmapSource> cache=new Dictionary<Frame,BitmapSource>();
    readonly Queue<Frame> fifo=new Queue<Frame>();
    byte[] recipes;
    uint[] palette;
    byte[] packets;
    uint[] pixels;
    Frame last;
    public int Count,Scale;
    public Atlas(Coat c){Reset(c);}
    void LoadShape(int shape){
        data=ReadFrames(shape);
        clips.Clear();Count=0;lastPaint=null;currentShape=shape;
        var r=new BinaryReader(data);
        if(r.ReadInt32()!=3)throw new InvalidDataException("Rebuild the animation atlas");
        Scale=r.ReadInt32();
        palette=new uint[r.ReadInt32()+1];
        recipes=r.ReadBytes((palette.Length-1)*16);
        int total=r.ReadInt32(),maxBytes=0,maxPixels=0;
        for(int i=0;i<total;i++){
            int length=r.ReadInt32();
            var clip=new Clip{Directions=r.ReadInt32(),Count=r.ReadInt32()};
            var key=System.Text.Encoding.ASCII.GetString(r.ReadBytes(length));
            clip.Frames=new Frame[clip.Directions*clip.Count];
            for(int j=0;j<clip.Frames.Length;j++) {
                var frame=new Frame{X=r.ReadInt32(),Y=r.ReadInt32(),W=r.ReadInt32(),H=r.ReadInt32(),Length=r.ReadInt32(),Extra=r.ReadInt32()};
                frame.Offset=data.Position;
                data.Position+=frame.Length+frame.Extra;clip.Frames[j]=frame;Count++;
                maxBytes=Math.Max(maxBytes,frame.Length+frame.Extra);
                maxPixels=Math.Max(maxPixels,frame.W*frame.H);
            }
            clips.Add(key,clip);
        }
        if(data.Position!=data.Length)throw new InvalidDataException();
        packets=new byte[maxBytes];pixels=new uint[maxPixels];
    }
    Color[] lastPaint;
    public int Recolors {get;private set;}
    static uint Packed(Color c){return (uint)(c.R<<16|c.G<<8|c.B);}
    public void Reset(Coat c) {
        if(currentShape!=c.Shape)LoadShape(c.Shape);
        var paint=c.Pigments();
        if(lastPaint!=null&&lastPaint.SequenceEqual(paint)&&accessory==c.Accessory&&
            collar==Packed(c.Collar)&&bell==Packed(c.Bell))return;
        accessory=c.Accessory;collar=Packed(c.Collar);bell=Packed(c.Bell);
        lastPaint=paint;
        Recolors++;
        for(int i=0,k=1;i<recipes.Length;i+=16,k++){
            int a=recipes[i+3],r=recipes[i]*255,g=recipes[i+1]*255,b=recipes[i+2]*255;
            for(int j=0;j<12;j++){
                int w=recipes[i+4+j];r+=paint[j].R*w;g+=paint[j].G*w;b+=paint[j].B*w;
            }
            palette[k]=(uint)(a<<24|Math.Min(a,r/255)<<16|Math.Min(a,g/255)<<8|Math.Min(a,b/255));
        }
        last=null;cache.Clear();fifo.Clear();
    }
    // Returned pixels belong to the atlas until the next decode. No GZip,
    // WPF object construction or per-pixel tint computation in the hot path.
    public uint[] Decode(Frame frame) {
        if(last==frame)return pixels;
        data.Position=frame.Offset;
        int bytes=frame.Length+(accessory==0?0:frame.Extra);
        if(data.Read(packets,0,bytes)!=bytes)throw new EndOfStreamException();
        int i=0,k=0;
        while(i<frame.Length){
            int tag=packets[i++],end=k+(tag&127);
            if(tag>=128){
                uint pixel=palette[packets[i]|packets[i+1]<<8];i+=2;
                while(k<end)pixels[k++]=pixel;
            }else{
                while(k<end){pixels[k++]=palette[packets[i]|packets[i+1]<<8];i+=2;}
            }
        }
        if(k!=frame.W*frame.H||i!=frame.Length)throw new InvalidDataException();
        for(;i<bytes;i+=6){
            int pos=BitConverter.ToInt32(packets,i),part=packets[i+4];
            if(part>1&&accessory<2)continue;
            uint color=part==1?collar:part==2?bell:0xfffce2u;
            uint src=pixels[pos],opacity=packets[i+5],alpha=src>>24;
            uint dst=src&0xff000000;
            for(int shift=0;shift<24;shift+=8){
                uint x=(src>>shift)&255,y=(color>>shift)&255;
                dst|=((x*(255-opacity)+y*alpha*opacity/255)/255)<<shift;
            }
            pixels[pos]=dst;
        }
        last=frame;
        return pixels;
    }
    public bool Validate() {
        foreach(var clip in clips.Values)foreach(var f in clip.Frames){
            var rgba=Decode(f);
            bool opaque=false;
            for(int i=0;i<f.W*f.H;i++){
                uint p=rgba[i],a=p>>24;
                if((p&255)>a||((p>>8)&255)>a||((p>>16)&255)>a)return false;
                if(a==255)opaque=true;
            }
            if(!opaque)return false;
        }
        return true;
    }
    public Frame Select(string action,double angle,double progress) {
        Clip clip=clips[action];
        int dir=(int)Math.Round(angle*clip.Directions/(2*Math.PI));
        dir=((dir%clip.Directions)+clip.Directions)%clip.Directions;
        int index=Math.Max(0,Math.Min(clip.Count-1,(int)(progress*clip.Count)));
        return clip.Frames[dir*clip.Count+index];
    }
    // Use one stable anchor for the full motion, including the largest pose.
    public Rect Bounds(string action){
        Rect rect=Rect.Empty;
        foreach(var frame in clips[action].Frames)
            rect.Union(new Rect(frame.X,frame.Y,frame.W,frame.H));
        return rect;
    }
    public BitmapSource Draw(string action,double angle,double progress,out Point origin) {
        var frame=Select(action,angle,progress);
        origin=new Point(frame.X,frame.Y);
        BitmapSource bmp;
        if(!cache.TryGetValue(frame,out bmp)) {
            bmp=BitmapSource.Create(frame.W,frame.H,96,96,PixelFormats.Pbgra32,null,Decode(frame),frame.W*4);
            bmp.Freeze();
            if(fifo.Count>=96)cache.Remove(fifo.Dequeue());
            cache[frame]=bmp;fifo.Enqueue(frame);
        }
        return bmp;
    }
}
