#pragma once
#include <wincodec.h>
#include <wrl/client.h>
#include <array>
#include <algorithm>
#include <cmath>
#include <stdexcept>
using Microsoft::WRL::ComPtr;
struct Clip {int first, dirs, count;};
#include "clips.h"
struct Frame {int x,y,w,h,offset,length;};
static_assert(sizeof(Frame)==24);
inline void check(bool ok) { if(!ok) throw std::runtime_error("Windows operation failed"); }
inline void hr(HRESULT result) { check(SUCCEEDED(result)); }

#ifdef JIUJIU
#include "photo.h"
#endif

struct Bitmap {
    int id=-1, width=0,height=0,x=0,y=0;
    double scale=0;
    HBITMAP image=nullptr;
    ~Bitmap() {if(image) DeleteObject(image);}
};

// All frames are embedded compressed. Only a bounded set of scaled, premultiplied
// DIBs is resident in the cache. No full-screen surface or graphics device.
class Atlas {
    ComPtr<IWICImagingFactory> factory;
    const BYTE* bytes=nullptr;
    std::array<Bitmap,40> cache; // Fits the 36-frame sleep loop.
#ifdef JIUJIU
    // Keep the rotating ball from evicting the cat's running/dragging loop.
    std::array<Bitmap,ball.count> yarnCache;
#endif
    unsigned next=0;
public:
#ifdef JIUJIU
    PhotoFrames photo;
    void invalidate(){ for(auto& entry:cache)entry.id=-1; }
#endif
    void init(){
#ifdef JIUJIU
        photo.init();
#endif
        hr(CoCreateInstance(CLSID_WICImagingFactory,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&factory)));
        auto res=FindResource(nullptr,MAKEINTRESOURCE(102),RT_RCDATA);
        check(res!=nullptr);
        bytes=static_cast<const BYTE*>(LockResource(LoadResource(nullptr,res)));
        check(bytes!=nullptr);
    }
    Bitmap& get(int id,double scale){
        Bitmap* entry=nullptr;
#ifdef JIUJIU
        if(id>=ball.first&&id<ball.first+ball.count){
            entry=&yarnCache[id-ball.first];
            if(entry->id==id&&entry->scale==scale)return *entry;
        }
#endif
        if(!entry){
            for(auto& hit:cache)if(hit.id==id&&hit.scale==scale)return hit;
            entry=&cache[next++%cache.size()];
        }
        auto& b=*entry;
        const Frame* frame=reinterpret_cast<const Frame*>(bytes)+id;
        ComPtr<IWICBitmapSource> source;
#ifdef JIUJIU
        if(photo.selected && id<coatOffset){
            frame=&photo.at(id);
            ComPtr<IWICBitmap> image;
            hr(factory->CreateBitmapFromMemory(frame->w,frame->h,GUID_WICPixelFormat32bppPBGRA,
                frame->w*4,frame->w*frame->h*4,photo.decode(*frame),&image));
            source=image;
        }else
#endif
        {
            const Frame& f=*frame;
            ComPtr<IWICStream> stream;
            hr(factory->CreateStream(&stream));
            hr(stream->InitializeFromMemory(const_cast<BYTE*>(bytes+f.offset),f.length));
            ComPtr<IWICBitmapDecoder> decoder;
            hr(factory->CreateDecoderFromStream(stream.Get(),nullptr,WICDecodeMetadataCacheOnDemand,&decoder));
            ComPtr<IWICBitmapFrameDecode> png;
            hr(decoder->GetFrame(0,&png));
            ComPtr<IWICFormatConverter> rgba;
            hr(factory->CreateFormatConverter(&rgba));
            hr(rgba->Initialize(png.Get(),GUID_WICPixelFormat32bppPBGRA,WICBitmapDitherTypeNone,nullptr,0,WICBitmapPaletteTypeCustom));
            source=rgba;
        }
        const Frame& f=*frame;
        b.width=std::max(1,int(std::round(f.w*scale)));
        b.height=std::max(1,int(std::round(f.h*scale)));
        b.x=int(std::round(f.x*scale)); b.y=int(std::round(f.y*scale));
        ComPtr<IWICBitmapScaler> scaled;
        hr(factory->CreateBitmapScaler(&scaled));
        hr(scaled->Initialize(source.Get(),b.width,b.height,WICBitmapInterpolationModeLinear));
        BITMAPINFO info{};
        info.bmiHeader={sizeof(BITMAPINFOHEADER),b.width,-b.height,1,32,BI_RGB};
        void* pixels=nullptr;
        if(b.image) DeleteObject(b.image);
        b.image=CreateDIBSection(nullptr,&info,DIB_RGB_COLORS,&pixels,nullptr,0);
        check(b.image!=nullptr);
        hr(scaled->CopyPixels(nullptr,4*b.width,4*b.width*b.height,static_cast<BYTE*>(pixels)));
        b.id=id;b.scale=scale;
        return b;
    }
};
struct Layer {
    HWND hwnd=nullptr;
    HDC dc=CreateCompatibleDC(nullptr);
    int last=-1,opacity=0;
    double zoom=0;
    POINT pos{};
    ~Layer(){DeleteDC(dc);}
    void hide(){if(last!=-1)ShowWindow(hwnd,SW_HIDE);last=-1;}
    void show(Atlas& atlas,int id,double scale,double x,double y,int alpha=255){
        auto& b=atlas.get(id,scale);
        POINT p{LONG(std::round(x))+b.x,LONG(std::round(y))+b.y};
        if(last==id && zoom==scale && alpha==opacity){
            if(p.x!=pos.x||p.y!=pos.y)
                SetWindowPos(hwnd,nullptr,p.x,p.y,0,0,SWP_NOSIZE|SWP_NOZORDER|SWP_NOACTIVATE);
        }else{
            auto old=SelectObject(dc,b.image);
            SIZE sz{b.width,b.height}; POINT src{};
            BLENDFUNCTION blend{AC_SRC_OVER,0,BYTE(alpha),AC_SRC_ALPHA};
            auto ok=UpdateLayeredWindow(hwnd,nullptr,&p,&sz,dc,&src,0,&blend,ULW_ALPHA);
            SelectObject(dc,old);
            check(ok!=FALSE);
            if(last==-1) ShowWindow(hwnd,SW_SHOWNOACTIVATE);
        }
        pos=p;last=id;zoom=scale;opacity=alpha;
    }
};
