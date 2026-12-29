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

class PhotoFrames {
    std::vector<Frame> frames;
    std::vector<DWORD> palette,pixels;
    const BYTE *base=nullptr,*recipes=nullptr;
    std::vector<int> overlays;
    const BYTE* archive=nullptr;
    int offsets[17]{},current=-1,accessory=0;
    unsigned collar=0,bell=0;
public:
    bool selected=true;
    void init(){
        auto resource=FindResource(nullptr,MAKEINTRESOURCE(103),RT_RCDATA);
        check(resource!=nullptr);
        archive=static_cast<const BYTE*>(LockResource(LoadResource(nullptr,resource)));
        auto size=SizeofResource(nullptr,resource);
        check(archive&&size>=64);
        offsets[0]=64;
        for(int i=0;i<16;i++){
            int bytes;memcpy(&bytes,archive+4*i,4);
            check(bytes>=16&&unsigned(bytes)<=size-offsets[i]);
            offsets[i+1]=offsets[i]+bytes;
        }
        check(unsigned(offsets[16])==size);
        tint(PhotoCoat{});
    }
    void loadShape(int shape){
        check(shape>=0&&shape<16);
        current=shape;frames.clear();overlays.clear();
        base=archive+offsets[shape];
        auto p=base,end=archive+offsets[shape+1];
        auto take=[&](size_t n){check(n<=size_t(end-p));auto block=p;p+=n;return block;};
        auto number=[&](){int value;memcpy(&value,take(4),4);return value;};
        check(number()==3 && number()==2);
        int colors=number();check(colors>0&&colors<=65535);
        recipes=take(colors*16);palette.resize(colors+1);
        int groups=number();
        for(int g=0;g<groups;g++){
            int length=number(),directions=number(),count=number();
            take(length);
            for(int i=0;i<directions*count;i++){
                Frame f{number(),number(),number(),number(),0,number()};
                check(f.w>0&&f.w<560&&f.h>0&&f.h<560);
                int extra=number();
                check(extra>=0&&extra%6==0);
                f.offset=int(take(f.length)-base);
                take(extra);overlays.push_back(extra);
                frames.push_back(f);
            }
        }
        check(p==end&&frames.size()==coatOffset);
    }
    void tint(const PhotoCoat& coat){
        if(current!=coat.shape)loadShape(coat.shape);
        accessory=coat.accessory;collar=coat.collar;bell=coat.bell;
        for(size_t i=1;i<palette.size();++i){
            const auto p=recipes+(i-1)*16;
            unsigned r=p[0]*255,g=p[1]*255,b=p[2]*255,a=p[3];
            for(int j=0;j<12;j++){
                unsigned w=p[4+j],v=coat.color[j];
                r+=w*(v>>16);g+=w*((v>>8)&255);b+=w*(v&255);
            }
            palette[i]=(a<<24)|(std::min(a,r/255)<<16)|(std::min(a,g/255)<<8)|std::min(a,b/255);
        }
    }
    const Frame& at(int index)const{return frames.at(index);}
    BYTE* decode(const Frame& f){
        pixels.resize(f.w*f.h);
        auto src=base+f.offset,end=src+f.length;
        size_t pos=0;
        auto color=[&](){
            check(end-src>=2);
            auto index=src[0]+256*src[1];src+=2;return palette.at(index);
        };
        while(src<end){
            unsigned tag=*src++,count=tag&127;
            check(count&&pos+count<=pixels.size());
            if(tag&128)std::fill_n(pixels.data()+pos,count,color());
            else for(unsigned j=0;j<count;j++)pixels[pos+j]=color();
            pos+=count;
        }
        check(pos==pixels.size());
        if(accessory){
            const auto stop=end+overlays.at(&f-frames.data());
            for(;src<stop;src+=6){
                unsigned index;memcpy(&index,src,4);
                int part=src[4];
                if(part>1&&accessory<2)continue;
                unsigned paint=part==1?collar:part==2?bell:0xfffce2u;
                unsigned pixel=pixels.at(index),opacity=src[5],alpha=pixel>>24;
                unsigned dest=pixel&0xff000000;
                for(int shift=0;shift<24;shift+=8){
                    unsigned x=(pixel>>shift)&255,y=(paint>>shift)&255;
                    dest|=((x*(255-opacity)+y*alpha*opacity/255)/255)<<shift;
                }
                pixels[index]=dest;
            }
        }
        return reinterpret_cast<BYTE*>(pixels.data());
    }
};
