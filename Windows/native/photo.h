#pragma once
#include <vector>
#include <sstream>
#include <cstdint>

// Photo cats share the black cat's clip indices. Only the pixel source
// changes; Pet::render, the pointer, and the yarn ball stay upstream.
struct PhotoCoat {
    std::wstring name=L"酒酒";
    int size=105;
    int shape=0,accessory=0;
    unsigned collar=0x2685be,bell=0xffc530;
    unsigned color[12]={0xefa258,0xbb6329,0xc9be69,0xfff6e3,0xfff6e3,0xfff6e3,
        0xc9be69,0xe58683,0xf3b3a4,0xfff6e3,0xfff6e3,0xfff6e3};
    static PhotoCoat load(const std::wstring& path){
        PhotoCoat c;
        std::ifstream in(path.c_str());
        std::string name,hex[4],flag[4];
        int size=0;
        if(!std::getline(in,name)||name.empty()||!(in>>size)||size<55||size>155)return {};
        if(name.compare(0,3,"\xef\xbb\xbf")==0)name.erase(0,3);
        wchar_t wide[32]{};
        if(!MultiByteToWideChar(CP_UTF8,MB_ERR_INVALID_CHARS,name.c_str(),-1,wide,32))return {};
        c.name=wide;c.size=size;
        for(int i=0;i<4;i++){
            if(!(in>>hex[i])||hex[i].size()!=9||hex[i][0]!='#'||
               hex[i].find_first_not_of("0123456789ABCDEFabcdef",1)!=std::string::npos)return {};
            c.color[i]=std::stoul(hex[i].substr(3),nullptr,16);
        }
        for(auto& f:flag)if(!(in>>f)||(f!="True"&&f!="False"))return {};
        if(flag[0]=="False")c.color[1]=c.color[0];
        const unsigned white=c.color[3];
        for(int i=1;i<4;i++)c.color[i+2]=flag[i]=="True"?white:c.color[0];
        c.color[6]=c.color[2];c.color[9]=c.color[10]=c.color[11]=c.color[4];
        std::string version;
        if(!(in>>version))return c;
        int mask,strength,odd,split;
        if(version!="v3"||!(in>>c.shape>>c.accessory>>mask>>strength>>odd>>split)||
           c.shape<0||c.shape>15||c.accessory<0||c.accessory>2||mask<0||mask>15||
           strength<0||strength>100||odd<0||odd>1||split<0||split>1)return {};
        unsigned extra[9]{};
        for(auto& value:extra){
            std::string text;
            if(!(in>>text)||text.size()!=9||text.compare(0,3,"#FF")||
                text.find_first_not_of("0123456789ABCDEFabcdef",1)!=std::string::npos)return {};
            value=std::stoul(text.substr(3),nullptr,16);
        }
        if(odd)c.color[6]=extra[0];
        c.color[7]=extra[1];c.color[8]=extra[2];c.collar=extra[3];c.bell=extra[4];
        for(int i=0;i<4;i++)c.color[i?8+i:4]=(flag[2]=="True"&&(mask&(1<<i)))?(split?extra[5+i]:white):c.color[0];
        unsigned stripe=0;
        for(int shift=0;shift<24;shift+=8)
            stripe|=((((c.color[0]>>shift)&255)*(100-strength)+((c.color[1]>>shift)&255)*strength)/100)<<shift;
        c.color[1]=stripe;
        return c;
    }
};

#include <memory>
#include <compressapi.h>
using std::min;
using std::max;
#include <gdiplus.h>
#pragma comment(lib,"cabinet.lib")
#pragma comment(lib,"gdiplus.lib")

// CAT4 stores the 16 silhouettes and two original coats together per pose.
// Only uncached poses need to be rasterized. Yarn still uses WIC.
class PhotoFrames {
    std::vector<Frame> frames;
    std::vector<BYTE> data;
    std::vector<DWORD> pixels;
    std::vector<Gdiplus::PointF> points;
    std::vector<BYTE> types;
    ULONG_PTR token=0;
    int shape=-1,accessory=0;
    unsigned colors[15]{};

    struct Reader {
        const BYTE *p,*end;
        const BYTE* take(size_t n){
            check(n<=size_t(end-p));auto block=p;p+=n;return block;
        }
        template<class T> T read(){T v;memcpy(&v,take(sizeof(T)),sizeof(T));return v;}
        int delta(){
            int v=read<BYTE>();
            if(v&128)v=(v&127)|(read<BYTE>()<<7);
            return (v>>1)^-(v&1);
        }
    };
public:
    bool selected=true;
    ~PhotoFrames(){if(token)Gdiplus::GdiplusShutdown(token);}
    void init(){
        Gdiplus::GdiplusStartupInput startup;
        check(Gdiplus::GdiplusStartup(&token,&startup,nullptr)==Gdiplus::Ok);
        tint(PhotoCoat{});
    }
private:
    // Keep only the active silhouette and the two built-ins resident.
    // Color and accessory edits can reuse those paths without unpacking.
    void loadShape(int wanted){
        check(wanted>=0&&wanted<16);
        auto resource=FindResource(nullptr,MAKEINTRESOURCE(103),RT_RCDATA);
        check(resource!=nullptr);
        auto src=static_cast<const BYTE*>(LockResource(LoadResource(nullptr,resource)));
        auto size=SizeofResource(nullptr,resource);
        check(src&&size>8&&!memcmp(src,"CAT4",4));
        DWORD raw;memcpy(&raw,src+4,4);
        check(raw>12&&raw<=128*1024*1024);
        std::vector<BYTE> unpacked(raw);
        DECOMPRESSOR_HANDLE handle;
        check(CreateDecompressor(COMPRESS_ALGORITHM_XPRESS_HUFF,nullptr,&handle));
        SIZE_T written=0;
        bool ok=Decompress(handle,const_cast<BYTE*>(src+8),size-8,unpacked.data(),raw,&written)!=0;
        CloseDecompressor(handle);
        check(ok&&written==raw);

        Reader r{unpacked.data(),unpacked.data()+raw};
        frames.clear();data.clear();
        check(r.read<int>()==4&&r.read<int>()==2);
        int groups=r.read<int>();
        check(groups>0&&groups<=coatOffset);
        frames.reserve(coatOffset*3);
        data.reserve(raw/5);
        for(int g=0;g<groups;g++){
            int length=r.read<int>(),directions=r.read<int>(),count=r.read<int>();
            check(directions>0&&directions<=coatOffset&&count>0&&count<=coatOffset/directions);
            r.take(length);
            for(int i=0;i<directions*count*18;i++){
                Frame f{r.read<short>(),r.read<short>(),r.read<short>(),r.read<short>(),0,r.read<int>()};
                check(f.w>0&&f.w<560&&f.h>0&&f.h<560&&f.length>0);
                const BYTE* body=r.take(f.length);
                if(i%18!=wanted&&i%18<16)continue;
                f.offset=int(data.size());
                data.insert(data.end(),body,body+f.length);
                frames.push_back(f);
            }
        }
        check(r.p==r.end&&frames.size()==coatOffset*3);
        shape=wanted;
    }
public:
    void tint(const PhotoCoat& coat){
        if(shape!=coat.shape)loadShape(coat.shape);
        accessory=coat.accessory;
        std::copy_n(coat.color,12,colors);
        colors[12]=coat.collar;colors[13]=coat.bell;colors[14]=0xfffce2;
    }
    const Frame& at(int id)const{
        int variant=id>=coatOffset?2:(selected?0:1);
        return frames.at((id%coatOffset)*3+variant);
    }
    BYTE* decode(const Frame& f){
        using namespace Gdiplus;
        pixels.assign(f.w*f.h,0);
        auto dest=reinterpret_cast<BYTE*>(pixels.data());
        Gdiplus::Bitmap surface(f.w,f.h,f.w*4,PixelFormat32bppPARGB,dest);
        Graphics g(&surface);
        check(g.SetSmoothingMode(SmoothingModeAntiAlias)==Ok);
        g.SetPixelOffsetMode(PixelOffsetModeHalf);
        std::unique_ptr<GraphicsPath> mask;
        bool clipped=false;
        Reader r{data.data()+f.offset,data.data()+f.offset+f.length};
        while(r.p<r.end){
            DWORD argb=r.read<DWORD>();
            int flags=r.read<BYTE>(),width=r.read<BYTE>(),paths=r.read<WORD>();
            points.clear();types.clear();
            for(int i=0;i<paths;i++){
                int header=r.read<WORD>(),count=header&32767,x=0,y=0;
                check(count>=2);
                for(int j=0;j<count;j++){
                    x+=r.delta();y+=r.delta();
                    points.emplace_back(x/8.f-f.x,y/8.f-f.y);
                    types.push_back(BYTE(j?PathPointTypeLine:PathPointTypeStart));
                }
                if(header&32768)types.back()|=PathPointTypeCloseSubpath;
            }
            if(flags&4){
                auto index=argb&0xffffff;
                check(index<15);
                if((index==12&&accessory<1)||(index>=13&&accessory<2))continue;
                argb=(argb&0xff000000)|colors[index];
            }
            GraphicsPath path(points.data(),types.data(),int(points.size()),FillModeWinding);
            if(clipped!=bool(flags&1)){
                clipped=!clipped;
                if(clipped)check(mask&&g.SetClip(mask.get())==Ok);
                else check(g.ResetClip()==Ok);
            }
            if(width){
                Pen pen(Color(argb),width/8.f);
                pen.SetLineJoin(LineJoinRound);
                pen.SetLineCap(LineCapRound,LineCapRound,DashCapRound);
                check(g.DrawPath(&pen,&path)==Ok);
            }else{
                SolidBrush brush{Color(argb)};
                check(g.FillPath(&brush,&path)==Ok);
            }
            if(flags&2)mask.reset(path.Clone());
        }
        return dest;
    }
};
