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

// RIG1 embeds the runtime vector rig (~82 KB compressed) and executes it via
// Windows' built-in chakra.dll JIT engine. Only uncached poses are rasterized.
class PhotoFrames {
    using JsFn0 = int (WINAPI*)(void*);
    using JsFn1 = int (WINAPI*)(int, void**);
    using JsCreateRuntimeFn = int (WINAPI*)(int, void*, void**);
    using JsCreateContextFn = int (WINAPI*)(void*, void**);
    using JsSetCurrentContextFn = int (WINAPI*)(void*);
    using JsRunScriptFn = int (WINAPI*)(const wchar_t*, uintptr_t, const wchar_t*, void**);
    using JsGetGlobalObjectFn = int (WINAPI*)(void**);
    using JsGetPropertyIdFromNameFn = int (WINAPI*)(const wchar_t*, void**);
    using JsGetPropertyFn = int (WINAPI*)(void*, void*, void**);
    using JsIntToNumberFn = int (WINAPI*)(int, void**);
    using JsCallFunctionFn = int (WINAPI*)(void*, void**, unsigned short, void**);
    using JsGetTypedArrayStorageFn = int (WINAPI*)(void*, BYTE**, unsigned int*, int*, int*);
    using JsCollectGarbageFn = int (WINAPI*)(void*);
    using JsDisposeRuntimeFn = int (WINAPI*)(void*);

    HMODULE chakra=nullptr;
    void *rt=nullptr,*ctx=nullptr,*global=nullptr,*fnCat=nullptr,*fnYarn=nullptr;
    JsCreateRuntimeFn pCreateRuntime=nullptr;
    JsCreateContextFn pCreateContext=nullptr;
    JsSetCurrentContextFn pSetCurrentContext=nullptr;
    JsRunScriptFn pRunScript=nullptr;
    JsGetGlobalObjectFn pGetGlobalObject=nullptr;
    JsGetPropertyIdFromNameFn pGetPropertyIdFromName=nullptr;
    JsGetPropertyFn pGetProperty=nullptr;
    JsIntToNumberFn pIntToNumber=nullptr;
    JsCallFunctionFn pCallFunction=nullptr;
    JsGetTypedArrayStorageFn pGetTypedArrayStorage=nullptr;
    JsCollectGarbageFn pCollectGarbage=nullptr;
    JsDisposeRuntimeFn pDisposeRuntime=nullptr;

    std::vector<DWORD> pixels;
    std::vector<Gdiplus::PointF> points;
    std::vector<BYTE> types;
    ULONG_PTR token=0;
    int shape=0,accessory=0;
    unsigned colors[15]{};
    unsigned renders=0;

    template<class T> void loadProc(T& fn,const char* name){
        fn=reinterpret_cast<T>(GetProcAddress(chakra,name));
        check(fn!=nullptr);
    }
public:
    bool selected=true;
    ~PhotoFrames(){
        if(rt){
            if(pSetCurrentContext)pSetCurrentContext(nullptr);
            if(pDisposeRuntime)pDisposeRuntime(rt);
        }
        if(chakra)FreeLibrary(chakra);
        if(token)Gdiplus::GdiplusShutdown(token);
    }
    void init(){
        Gdiplus::GdiplusStartupInput startup;
        check(Gdiplus::GdiplusStartup(&token,&startup,nullptr)==Gdiplus::Ok);

        auto resource=FindResource(nullptr,MAKEINTRESOURCE(103),RT_RCDATA);
        check(resource!=nullptr);
        auto src=static_cast<const BYTE*>(LockResource(LoadResource(nullptr,resource)));
        auto size=SizeofResource(nullptr,resource);
        check(src&&size>8&&!memcmp(src,"RIG1",4));
        DWORD raw;memcpy(&raw,src+4,4);
        check(raw>12&&raw<=32*1024*1024);
        std::vector<char> unpacked(raw);
        DECOMPRESSOR_HANDLE handle;
        check(CreateDecompressor(COMPRESS_ALGORITHM_XPRESS_HUFF,nullptr,&handle));
        SIZE_T written=0;
        bool ok=Decompress(handle,const_cast<BYTE*>(src+8),size-8,unpacked.data(),raw,&written)!=0;
        CloseDecompressor(handle);
        check(ok&&written==raw);

        int wlen=MultiByteToWideChar(CP_UTF8,0,unpacked.data(),int(raw),nullptr,0);
        check(wlen>0);
        std::wstring script(wlen,L'\0');
        check(MultiByteToWideChar(CP_UTF8,0,unpacked.data(),int(raw),&script[0],wlen)==wlen);

        chakra=LoadLibraryW(L"chakra.dll");
        check(chakra!=nullptr);
        loadProc(pCreateRuntime,"JsCreateRuntime");
        loadProc(pCreateContext,"JsCreateContext");
        loadProc(pSetCurrentContext,"JsSetCurrentContext");
        loadProc(pRunScript,"JsRunScript");
        loadProc(pGetGlobalObject,"JsGetGlobalObject");
        loadProc(pGetPropertyIdFromName,"JsGetPropertyIdFromName");
        loadProc(pGetProperty,"JsGetProperty");
        loadProc(pIntToNumber,"JsIntToNumber");
        loadProc(pCallFunction,"JsCallFunction");
        loadProc(pGetTypedArrayStorage,"JsGetTypedArrayStorage");
        loadProc(pCollectGarbage,"JsCollectGarbage");
        loadProc(pDisposeRuntime,"JsDisposeRuntime");

        check(pCreateRuntime(0,nullptr,&rt)==0);
        check(pCreateContext(rt,&ctx)==0);
        check(pSetCurrentContext(ctx)==0);
        void* res=nullptr;
        check(pRunScript(script.c_str(),0,L"rig.js",&res)==0);
        check(pGetGlobalObject(&global)==0);
        void *catId=nullptr,*yarnId=nullptr;
        check(pGetPropertyIdFromName(L"renderCat",&catId)==0);
        check(pGetProperty(global,catId,&fnCat)==0&&fnCat!=nullptr);
        check(pGetPropertyIdFromName(L"renderYarn",&yarnId)==0);
        check(pGetProperty(global,yarnId,&fnYarn)==0&&fnYarn!=nullptr);

        tint(PhotoCoat{});
    }
    void tint(const PhotoCoat& coat){
        shape=coat.shape;
        accessory=coat.accessory;
        std::copy_n(coat.color,12,colors);
        colors[12]=coat.collar;colors[13]=coat.bell;colors[14]=0xfffce2;
    }
    BYTE* decode(int id,Frame& out){
        using namespace Gdiplus;
        void* res=nullptr;
        if(id>=ball.first){
            void* idxVal=nullptr;
            check(pIntToNumber(id-ball.first,&idxVal)==0);
            void* argv[2]={global,idxVal};
            check(pCallFunction(fnYarn,argv,2,&res)==0);
        }else{
            int variant=id>=coatOffset?17:(selected?shape:16);
            void *idVal=nullptr,*varVal=nullptr;
            check(pIntToNumber(id%coatOffset,&idVal)==0);
            check(pIntToNumber(variant,&varVal)==0);
            void* argv[3]={global,idVal,varVal};
            check(pCallFunction(fnCat,argv,3,&res)==0);
        }
        BYTE* buf=nullptr;unsigned int byteLen=0;int arrType=0,elemSize=0;
        check(pGetTypedArrayStorage(res,&buf,&byteLen,&arrType,&elemSize)==0);
        check(buf!=nullptr&&byteLen>=36);
        const auto* u32=reinterpret_cast<const uint32_t*>(buf);
        const auto* i32=reinterpret_cast<const int32_t*>(buf);
        const auto* f32=reinterpret_cast<const float*>(buf);
        int end=i32[0],fx=i32[1],fy=i32[2],fw=i32[3],fh=i32[4];
        check(fw>0&&fw<600&&fh>0&&fh<600&&end>=9&&size_t(end)*4<=byteLen);
        out={fx,fy,fw,fh,0,0};

        pixels.assign(size_t(fw)*fh,0);
        auto dest=reinterpret_cast<BYTE*>(pixels.data());
        Gdiplus::Bitmap surface(fw,fh,fw*4,PixelFormat32bppPARGB,dest);
        Graphics g(&surface);
        check(g.SetSmoothingMode(SmoothingModeAntiAlias)==Ok);
        g.SetPixelOffsetMode(PixelOffsetModeHalf);

        float sAlpha=f32[5],sCx=f32[6],sCy=f32[7],sRx=f32[8];
        if(sAlpha>0.f){
            int a=std::clamp(int(std::round(0.035f*sAlpha*255.f)),1,255);
            SolidBrush shadowBrush(Color(BYTE(a),0x10,0x12,0x20));
            for(int j=0;j<3;j++){
                float rx=sRx+j*4.f,ry=11.f+j*3.f;
                check(g.FillEllipse(&shadowBrush,sCx-fx-rx,sCy-fy-ry,rx*2.f,ry*2.f)==Ok);
            }
        }

        std::unique_ptr<GraphicsPath> mask;
        bool clipped=false;
        int i=9;
        while(i<end){
            DWORD argb=u32[i++];
            DWORD flags=u32[i++];
            float width=f32[i++];
            DWORD parts=u32[i++];
            points.clear();types.clear();
            for(DWORD p=0;p<parts;p++){
                DWORD hdr=u32[i++];
                int count=int(hdr&0x7fffffff);
                check(count>=2&&i+count*2<=end);
                for(int j=0;j<count;j++){
                    float px=f32[i++]-fx,py=f32[i++]-fy;
                    points.emplace_back(px,py);
                    types.push_back(BYTE(j?PathPointTypeLine:PathPointTypeStart));
                }
                if(hdr&0x80000000u)types.back()|=PathPointTypeCloseSubpath;
            }
            if(flags&4){
                auto index=argb&0xffffffu;
                check(index<15);
                if((index==12&&accessory<1)||(index>=13&&accessory<2))continue;
                argb=(argb&0xff000000u)|colors[index];
            }
            GraphicsPath path(points.data(),types.data(),int(points.size()),FillModeWinding);
            if(clipped!=bool(flags&1)){
                clipped=!clipped;
                if(clipped)check(mask&&g.SetClip(mask.get())==Ok);
                else check(g.ResetClip()==Ok);
            }
            if(width>0.f){
                Pen pen(Color(argb),width);
                pen.SetLineJoin(LineJoinRound);
                pen.SetLineCap(LineCapRound,LineCapRound,DashCapRound);
                check(g.DrawPath(&pen,&path)==Ok);
            }else{
                SolidBrush brush{Color(argb)};
                check(g.FillPath(&brush,&path)==Ok);
            }
            if(flags&2)mask.reset(path.Clone());
        }
        if((++renders&255)==0)pCollectGarbage(rt);
        return dest;
    }
};
