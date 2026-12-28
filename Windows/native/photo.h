#pragma once
#include <vector>
#include <sstream>
#include <cstdint>

// Photo cats share the black cat's clip indices. Only the pixel source
// changes; Pet::render, the pointer, and the yarn ball stay upstream.
struct PhotoCoat {
    std::wstring name=L"酒酒";
    int size=105;
    unsigned color[6]={0xefa258,0xbb6329,0xc9be69,0xfff6e3,0xfff6e3,0xfff6e3};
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
        return c;
    }
};

class PhotoFrames {
    std::vector<Frame> frames;
    std::vector<DWORD> palette,pixels;
    const BYTE *base=nullptr,*recipes=nullptr;
public:
    bool selected=true;
    void init(){
        auto resource=FindResource(nullptr,MAKEINTRESOURCE(103),RT_RCDATA);
        check(resource!=nullptr);
        base=static_cast<const BYTE*>(LockResource(LoadResource(nullptr,resource)));
        check(base!=nullptr);
        auto p=base,end=base+SizeofResource(nullptr,resource);
        auto take=[&](size_t n){check(n<=size_t(end-p));auto block=p;p+=n;return block;};
        auto number=[&](){int value;memcpy(&value,take(4),4);return value;};
        check(number()==2 && number()==2);
        int colors=number();check(colors>0&&colors<=65535);
        recipes=take(colors*10);palette.resize(colors+1);
        int groups=number();
        for(int g=0;g<groups;g++){
            int length=number(),directions=number(),count=number();
            take(length);
            for(int i=0;i<directions*count;i++){
                Frame f{number(),number(),number(),number(),0,number()};
                check(f.w>0&&f.w<560&&f.h>0&&f.h<560);
                f.offset=int(take(f.length)-base);
                frames.push_back(f);
            }
        }
        check(p==end&&frames.size()==coatOffset);
        tint(PhotoCoat{});
    }
    void tint(const PhotoCoat& coat){
        for(size_t i=1;i<palette.size();++i){
            const auto p=recipes+(i-1)*10;
            unsigned r=p[0]*255,g=p[1]*255,b=p[2]*255,a=p[3];
            for(int j=0;j<6;j++){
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
        return reinterpret_cast<BYTE*>(pixels.data());
    }
};
