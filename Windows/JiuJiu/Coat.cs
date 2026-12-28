using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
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
    public Color[] Pigments() {
        return new[]{Fur,Stripes?Stripe:Fur,Eye,Bib?White:Fur,Socks?White:Fur,Blaze?White:Fur};
    }
    public string[] Lines() {
        return new[]{Name,Size.ToString(),Fur.ToString(),Stripe.ToString(),Eye.ToString(),White.ToString(),
            Stripes.ToString(),Bib.ToString(),Socks.ToString(),Blaze.ToString()};
    }
    public static Coat Read(string path) {
        if(!File.Exists(path))return new Coat();
        try {
            string[] v=File.ReadAllLines(path);
            if(v.Length!=10||v[0].Length>12||String.IsNullOrWhiteSpace(v[0]))return new Coat();
            var colors=v.Skip(2).Take(4).Select(x=>(Color)ColorConverter.ConvertFromString(x)).ToArray();
            return new Coat{Name=v[0],Size=Math.Max(65,Math.Min(155,Int32.Parse(v[1]))),
                Fur=colors[0],Stripe=colors[1],Eye=colors[2],White=colors[3],
                Stripes=bool.Parse(v[6]),Bib=bool.Parse(v[7]),Socks=bool.Parse(v[8]),Blaze=bool.Parse(v[9])};
        } catch(Exception) { return new Coat(); }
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
    sealed class Frame {
        public int X,Y,W,H;
        public long Offset;
    }
    sealed class Clip {
        public int Directions,Count;
        public Frame[] Frames;
    }
    readonly Stream data=Assembly.GetExecutingAssembly().GetManifestResourceStream("atlas");
    readonly Dictionary<string,Clip> clips=new Dictionary<string,Clip>();
    readonly Dictionary<Frame,BitmapSource> cache=new Dictionary<Frame,BitmapSource>();
    readonly Queue<Frame> fifo=new Queue<Frame>();
    Color[] paint;
    public int Count;
    public Atlas(Coat c) {
        Reset(c);
        var r=new BinaryReader(data);
        int total=r.ReadInt32();
        for(int i=0;i<total;i++){
            int length=r.ReadInt32();
            var clip=new Clip{Directions=r.ReadInt32(),Count=r.ReadInt32()};
            var key=System.Text.Encoding.ASCII.GetString(r.ReadBytes(length));
            clip.Frames=new Frame[clip.Directions*clip.Count];
            for(int j=0;j<clip.Frames.Length;j++) {
                var frame=new Frame{X=r.ReadInt32(),Y=r.ReadInt32(),W=r.ReadInt32(),H=r.ReadInt32()};
                int bytes=r.ReadInt32();frame.Offset=data.Position;
                data.Position+=bytes;clip.Frames[j]=frame;Count++;
            }
            clips.Add(key,clip);
        }
        if(data.Position!=data.Length)throw new InvalidDataException();
    }
    public void Reset(Coat c) {paint=c.Pigments();cache.Clear();fifo.Clear();}
    byte[] raw=new byte[0];
    BitmapSource Tint(Frame f) {
        int bytes=f.W*f.H*10;
        if(raw.Length<bytes)raw=new byte[bytes+65536];
        data.Position=f.Offset;
        using(var zip=new GZipStream(data,CompressionMode.Decompress,true)){
            int done=0;
            while(done<bytes) {
                int n=zip.Read(raw,done,bytes-done);
                if(n==0)throw new InvalidDataException();
                done+=n;
            }
        }
        var output=new byte[f.W*f.H*4];
        for(int i=0,k=0;i<bytes;i+=10,k+=4) {
            int alpha=raw[i+3];if(alpha==0)continue;
            int r=raw[i]*255,g=raw[i+1]*255,b=raw[i+2]*255;
            for(int j=0;j<6;j++){
                int amount=raw[i+4+j];
                if(amount==0)continue;
                Color p=paint[j];r+=p.R*amount;g+=p.G*amount;b+=p.B*amount;
            }
            output[k]=(byte)Math.Min(alpha,b/255);
            output[k+1]=(byte)Math.Min(alpha,g/255);
            output[k+2]=(byte)Math.Min(alpha,r/255);
            output[k+3]=(byte)alpha;
        }
        var bmp=BitmapSource.Create(f.W,f.H,96,96,PixelFormats.Pbgra32,null,output,f.W*4);
        bmp.Freeze();
        return bmp;
    }
    public bool Validate() {
        foreach(var group in clips.Values)foreach(var f in group.Frames){
            var source=Tint(f);
            if(source.PixelWidth<=0||source.PixelHeight<=0)return false;
        }
        return true;
    }
    public BitmapSource Draw(string action,double angle,double progress,out Point origin) {
        Clip clip=clips[action];
        int dir=(int)Math.Round(angle*clip.Directions/(2*Math.PI));
        dir=((dir%clip.Directions)+clip.Directions)%clip.Directions;
        int index=Math.Max(0,Math.Min(clip.Count-1,(int)(progress*clip.Count)));
        var frame=clip.Frames[dir*clip.Count+index];
        origin=new Point(frame.X,frame.Y);
        BitmapSource bmp;
        if(!cache.TryGetValue(frame,out bmp)) {
            bmp=Tint(frame);
            if(fifo.Count>=56)cache.Remove(fifo.Dequeue());
            cache[frame]=bmp;fifo.Enqueue(frame);
        }
        return bmp;
    }
}
