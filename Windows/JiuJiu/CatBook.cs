using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

sealed class AutoStart {
    readonly string keyPath,valueName,exePath;
    public AutoStart(string keyPath=@"Software\Microsoft\Windows\CurrentVersion\Run",
        string valueName="CatCursor.Custom",string exePath=null){
        this.keyPath=keyPath;this.valueName=valueName;
        this.exePath=exePath??Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"JiuJiu.exe");
    }
    public bool IsEnabled(){
        using(var key=Registry.CurrentUser.OpenSubKey(keyPath,false))
            return key!=null&&!String.IsNullOrWhiteSpace(key.GetValue(valueName) as string);
    }
    public void Set(bool enabled){
        if(enabled){
            using(var key=Registry.CurrentUser.CreateSubKey(keyPath))
                key.SetValue(valueName,"\""+exePath+"\"");
        }else{
            using(var key=Registry.CurrentUser.OpenSubKey(keyPath,true))
                if(key!=null)key.DeleteValue(valueName,false);
        }
    }
}

// The desktop program still reads coat.txt, including on the first upgrade.
// Keep inactive cats in display order. No image data or source paths are saved.
sealed class CatEntry {
    public Coat Cat;
    public readonly Coat Original;
    public BitmapSource Icon;
    public Photo Portrait;
    public CatEntry(Coat cat){Cat=cat;Original=cat.Copy();}
}
sealed class CatBook {
    public readonly List<CatEntry> Entries=new List<CatEntry>();
    public CatEntry Current;
    public readonly string Profile,Preferences,Library;
    public CatBook(string folder){
        Profile=Path.Combine(folder,"coat.txt");
        Preferences=Path.Combine(folder,"preferences.txt");
        Library=Path.Combine(folder,"cats.txt");
        Current=new CatEntry(Coat.Read(Profile));
        int active=0;
        if(File.Exists(Library)){
            string[] rows=File.ReadAllLines(Library);
            int width=rows.Length>0&&rows[0]=="Cats 2"?11:10;
            if(rows.Length<2||(width==10&&rows[0]!="Cats 1")||(rows.Length-2)%width!=0||
                !Int32.TryParse(rows[1],out active)||active<0||active>(rows.Length-2)/width)
                throw new InvalidDataException("Invalid cat list");
            for(int i=2;i<rows.Length;i+=width)
                Entries.Add(new CatEntry(Coat.Parse(new ArraySegment<string>(rows,i,width).ToArray())));
        }
        Entries.Insert(active,Current);
    }
    public void Add(bool duplicate){
        Coat cat=duplicate?Current.Cat.Copy():new Coat{Size=Current.Cat.Size};
        string stem=duplicate?cat.Name:"新猫咪";
        for(int n=duplicate?2:1;;n++){
            string suffix=n==1?"":" "+n;
            int count=Math.Min(stem.Length,12-suffix.Length);
            if(count>0&&Char.IsHighSurrogate(stem[count-1]))count--;
            cat.Name=stem.Substring(0,count)+suffix;
            if(!Entries.Any(c=>c.Cat.Name==cat.Name))break;
        }
        Current=new CatEntry(cat);
        Entries.Add(Current);
    }
    public void Remove(){
        if(Entries.Count<2)return;
        int i=Entries.IndexOf(Current);
        Entries.RemoveAt(i);
        Current=Entries[Math.Min(i,Entries.Count-1)];
    }
    public void Save(string skin,bool system,int presetSize=100,int opacity=100,bool sound=false){
        int clampedOpacity=Math.Max(10,Math.Min(100,opacity));
        var rows=new List<string>{"Cats 2",Entries.IndexOf(Current).ToString()};
        foreach(var entry in Entries)if(entry!=Current)rows.AddRange(entry.Cat.Lines());
        string[] paths={Library,Profile,Preferences};
        string[][] data={rows.ToArray(),Current.Cat.Lines(),new[]{
            skin,(skin=="photo"?Current.Cat.Size:presetSize).ToString(),
            system?"system":"laser",clampedOpacity.ToString(),sound?"sound":"mute"}};
        Directory.CreateDirectory(Path.GetDirectoryName(Profile));
        // Stage all three files before replacing any of the user's settings.
        string token="."+Guid.NewGuid().ToString("N");
        int written=0;
        try{
            for(int i=0;i<paths.Length;i++)File.WriteAllLines(paths[i]+token,data[i]);
            foreach(var path in paths){
                if(File.Exists(path))File.Replace(path+token,path,path+token+".old");
                else File.Move(path+token,path);
                written++;
            }
        }catch{
            while(written>0){
                var path=paths[--written];
                if(File.Exists(path+token+".old"))File.Replace(path+token+".old",path,null);
                else File.Delete(path);
            }
            throw;
        }finally{
            foreach(var path in paths){
                File.Delete(path+token);
                if(written==paths.Length)File.Delete(path+token+".old");
            }
        }
    }
}
