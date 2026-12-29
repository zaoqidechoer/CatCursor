#pragma once
#include <cstring>
#include <windowsx.h>
#include <dwmapi.h>
using std::min;
using std::max;
#include <gdiplus.h>
#pragma comment(lib,"gdiplus.lib")
#pragma comment(lib,"dwmapi.lib")

// One transient Win32 popup. The WPF photo editor is only loaded on demand.
class QuickPanel {
    using G=Gdiplus::Graphics;
    using C=Gdiplus::Color;
    using Box=Gdiplus::RectF;
    static constexpr int width=302,height=392;
    struct Item {int id,x,y,w,h;};
    const Item items[11]={
        {5,16,100,90,34},{1,106,100,90,34},{2,196,100,90,34},
        {55,16,169,90,34},{78,106,169,90,34},{116,196,169,90,34},
        {7,10,218,282,38},{8,10,256,282,38},{6,10,298,282,36},{3,10,342,170,38},{4,184,342,108,38}
    };
    ULONG_PTR gdip=0;
    HWND owner=nullptr,window=nullptr;
    int hot=-1,selected=5,percent=100;
    bool arrow=false,sound=false,paused=false,dismissing=false;
    float zoom=1;
    std::wstring name;
    std::unique_ptr<Gdiplus::Bitmap> avatar;
    static constexpr DWORD ink=0xff1d1d1f,muted=0xff67676d,blue=0xff0071e3;
    static void block(G& g,Box b,float radius,DWORD color){
        Gdiplus::GraphicsPath path;
        float d=radius*2;
        path.AddArc(b.X,b.Y,d,d,180,90);
        path.AddArc(b.GetRight()-d,b.Y,d,d,270,90);
        path.AddArc(b.GetRight()-d,b.GetBottom()-d,d,d,0,90);
        path.AddArc(b.X,b.GetBottom()-d,d,d,90,90);
        path.CloseFigure();
        Gdiplus::SolidBrush brush{C(color)};g.FillPath(&brush,&path);
    }
    static void label(G& g,const std::wstring& s,Box b,float size,DWORD color,bool bold=false,
                      Gdiplus::StringAlignment align=Gdiplus::StringAlignmentNear,const wchar_t* family=L"Microsoft YaHei UI"){
        Gdiplus::Font font(family,size,bold?Gdiplus::FontStyleBold:0,Gdiplus::UnitPixel);
        Gdiplus::StringFormat fmt;
        fmt.SetFormatFlags(Gdiplus::StringFormatFlagsNoWrap);
        fmt.SetTrimming(Gdiplus::StringTrimmingEllipsisCharacter);
        fmt.SetLineAlignment(Gdiplus::StringAlignmentCenter);
        fmt.SetAlignment(align);
        Gdiplus::SolidBrush brush{C(color)};
        g.DrawString(s.c_str(),-1,&font,b,&fmt,&brush);
    }
    void draw(G& g){
        using namespace Gdiplus;
        g.SetSmoothingMode(SmoothingModeAntiAlias);
        g.SetTextRenderingHint(TextRenderingHintAntiAliasGridFit);
        g.SetInterpolationMode(InterpolationModeHighQualityBicubic);
        g.Clear(C(0xfffbfbfd));
        block(g,{16,14,48,48},15,0xffe9effc);
        if(avatar){
            float w=float(avatar->GetWidth()),h=float(avatar->GetHeight()),s=43/std::max(w,h);
            g.DrawImage(avatar.get(),Box(40-w*s/2,38-h*s/2,w*s,h*s));
        }
        label(g,selected==5?name:selected==1?L"黑猫":L"橘猫",{75,13,208,25},17,ink,true);
        block(g,{77,46,7,7},3.5f,paused?0xffff9f0a:0xff30b65e);
        label(g,paused?L"已暂停":L"正在陪伴",{88,38,180,22},12,muted);
        label(g,L"选择猫咪",{18,70,160,25},13,muted);
        label(g,L"桌宠大小",{18,140,150,25},13,muted);
        auto sizeLabel=(percent==55||percent==78||percent==116?L"":L"自定义  ")+std::to_wstring(percent)+L"%";
        label(g,sizeLabel,{144,140,139,25},13,muted,false,StringAlignmentFar);
        block(g,{16,100,270,34},9,0xffeaeaf0);
        block(g,{16,169,270,34},9,0xffeaeaf0);
        const wchar_t* names[]={L"自定义",L"黑猫",L"橘猫",L"小",L"中",L"大"};
        for(int i=0;i<6;i++){
            const auto& a=items[i];
            bool checked=a.id==(i<3?selected:percent);
            Box b{float(a.x+2),float(a.y+2),86,30};
            if(checked){
                block(g,{b.X,b.Y+1,86,30},7,0x20000000);block(g,b,7,0xffffffff);
            }else if(i==hot)block(g,b,7,0xffdce6fa);
            label(g,names[i],{b.X+4,b.Y,78,30},13,checked?blue:ink,checked,StringAlignmentCenter);
        }
        Pen line(C(0xffdfdfe5),1);
        g.DrawLine(&line,17,212,285,212);g.DrawLine(&line,17,338,285,338);
        for(int i=6;i<11;i++)if(hot==i){
            const auto& a=items[i];block(g,{float(a.x),float(a.y),float(a.w),float(a.h)},9,0xffe6efff);
        }
        auto symbol=[&](int x,int y,const wchar_t* code,DWORD color){
            label(g,code,{float(x),float(y),22,24},16,color,false,StringAlignmentCenter,L"Segoe MDL2 Assets");
        };
        symbol(17,225,L"\uE962",blue);
        label(g,L"保留系统箭头",{46,218,180,38},14,ink);
        block(g,{245,226,37,22},11,arrow?0xff34c759:0xffc8c8ce);
        block(g,{arrow?262.f:247.f,228,18,18},9,0xffffffff);
        symbol(17,263,sound?L"\uE767":L"\uE74F",sound?blue:muted);
        label(g,L"猫咪音效",{46,256,180,38},14,ink);
        block(g,{245,264,37,22},11,sound?0xff34c759:0xffc8c8ce);
        block(g,{sound?262.f:247.f,266,18,18},9,0xffffffff);
        symbol(17,304,L"\uE713",muted);symbol(263,304,L"\uE76C",muted);
        label(g,L"自定义与设置…",{46,298,190,36},14,ink);
        symbol(17,349,paused?L"\uE768":L"\uE769",blue);
        label(g,paused?L"继续陪伴":L"暂停陪伴",{46,342,125,38},14,ink);
        symbol(220,349,L"\uE7E8",muted);
        label(g,L"退出",{249,342,44,38},14,ink);
    }
    int hit(int x,int y)const{
        x=int(x/zoom);y=int(y/zoom);
        for(int i=0;i<11;i++){auto a=items[i];if(x>=a.x&&x<a.x+a.w&&y>=a.y&&y<a.y+a.h)return i;}
        return -1;
    }
    void finish(int index){
        if(dismissing||!open())return;
        dismissing=true;ShowWindow(window,SW_HIDE);dismissing=false;
        PostMessage(owner,WM_APP+2,index<0?0:items[index].id,0);
    }
    void hover(int i){if(hot!=i){hot=i;InvalidateRect(window,nullptr,FALSE);}}
    static LRESULT CALLBACK proc(HWND w,UINT msg,WPARAM wp,LPARAM lp){
        auto p=reinterpret_cast<QuickPanel*>(GetWindowLongPtr(w,GWLP_USERDATA));
        if(!p)return DefWindowProc(w,msg,wp,lp);
        switch(msg){
            case WM_ACTIVATE: if(LOWORD(wp)==WA_INACTIVE)p->finish(-1);return 0;
            case WM_CLOSE: p->finish(-1);return 0;
            case WM_ERASEBKGND:return 1;
            case WM_MOUSEMOVE:p->hover(p->hit(GET_X_LPARAM(lp),GET_Y_LPARAM(lp)));return 0;
            case WM_LBUTTONUP:{
                int i=p->hit(GET_X_LPARAM(lp),GET_Y_LPARAM(lp));
                if(i>=0)p->finish(i);
                return 0;
            }
            case WM_KEYDOWN:
                if(wp==VK_ESCAPE)p->finish(-1);
                if(wp==VK_RETURN||wp==VK_SPACE)p->finish(p->hot);
                if(wp==VK_TAB||wp==VK_DOWN||wp==VK_RIGHT)p->hover((p->hot+1)%11);
                if(wp==VK_UP||wp==VK_LEFT)p->hover(p->hot<=0?10:p->hot-1);
                return 0;
            case WM_PAINT:{
                PAINTSTRUCT paint{};HDC dc=BeginPaint(w,&paint);
                RECT r{};GetClientRect(w,&r);
                if(r.right>0&&r.bottom>0){
                    Gdiplus::Bitmap back(r.right,r.bottom,PixelFormat32bppPARGB);
                    {G g(&back);g.ScaleTransform(p->zoom,p->zoom);p->draw(g);}
                    {G g(dc);g.DrawImage(&back,0,0,r.right,r.bottom);}
                }
                EndPaint(w,&paint);return 0;
            }
        }
        return DefWindowProc(w,msg,wp,lp);
    }
public:
    bool open()const{return window&&IsWindowVisible(window);}
    void prepare(HWND control,Pet& pet,const std::wstring& nickname,bool useArrow,bool useSound,bool isPaused){
        if(!gdip){
            Gdiplus::GdiplusStartupInput input;
            check(Gdiplus::GdiplusStartup(&gdip,&input,nullptr)==Gdiplus::Ok);
        }
        owner=control;name=nickname;arrow=useArrow;sound=useSound;paused=isPaused;percent=pet.size;hot=-1;
        selected=pet.atlas.photo.selected?5:pet.orange?2:1;
        auto& b=pet.atlas.get(black_sit.first+(pet.orange?coatOffset:0),1.);
        BITMAP info{};
        const size_t rowBytes=size_t(b.width)*4;
        check(GetObject(b.image,sizeof(info),&info)!=0&&info.bmBits!=nullptr&&size_t(info.bmWidthBytes)>=rowBytes);
        auto copy=std::make_unique<Gdiplus::Bitmap>(b.width,b.height,PixelFormat32bppPARGB);
        check(copy->GetLastStatus()==Gdiplus::Ok);
        Gdiplus::Rect rect(0,0,b.width,b.height);
        Gdiplus::BitmapData dst{};
        check(copy->LockBits(&rect,Gdiplus::ImageLockModeWrite,PixelFormat32bppPARGB,&dst)==Gdiplus::Ok);
        const auto* src=static_cast<const BYTE*>(info.bmBits);
        auto* out=static_cast<BYTE*>(dst.Scan0);
        for(int y=0;y<b.height;y++)
            std::memcpy(out+ptrdiff_t(y)*dst.Stride,src+size_t(y)*info.bmWidthBytes,rowBytes);
        check(copy->UnlockBits(&dst)==Gdiplus::Ok);
        avatar=std::move(copy);
    }
    void show(){
        if(!window){
            WNDCLASS cls{};cls.lpfnWndProc=proc;cls.hInstance=GetModuleHandle(nullptr);
            cls.hCursor=LoadCursor(nullptr,IDC_ARROW);cls.lpszClassName=L"JiuJiu.QuickPanel";cls.style=CS_DROPSHADOW;
            check(RegisterClass(&cls)!=0);
            window=CreateWindowEx(WS_EX_TOOLWINDOW|WS_EX_TOPMOST,cls.lpszClassName,L"猫猫光标 · 快捷设置",
                WS_POPUP,0,0,1,1,owner,nullptr,cls.hInstance,nullptr);
            check(window!=nullptr);SetWindowLongPtr(window,GWLP_USERDATA,reinterpret_cast<LONG_PTR>(this));
            int rounded=2;DwmSetWindowAttribute(window,33,&rounded,sizeof(rounded));
        }
        POINT pt{};GetCursorPos(&pt);
        auto screen=MonitorFromPoint(pt,MONITOR_DEFAULTTONEAREST);
        MONITORINFO m{};m.cbSize=sizeof(m);GetMonitorInfo(screen,&m);
        RECT a=m.rcWork;UINT dx=96,dy=96;GetDpiForMonitor(screen,MDT_EFFECTIVE_DPI,&dx,&dy);
        zoom=std::min({dx/96.f,(a.bottom-a.top-16)/float(height),(a.right-a.left-16)/float(width)});
        int w=int(width*zoom),h=int(height*zoom);
        int x=std::clamp(pt.x-w/2,a.left+8,a.right-w-8);
        int y=std::clamp(pt.y-h-8,a.top+8,a.bottom-h-8);
        SetWindowPos(window,HWND_TOPMOST,x,y,w,h,SWP_SHOWWINDOW);
        SetForegroundWindow(window);SetFocus(window);InvalidateRect(window,nullptr,FALSE);
    }
    void preview(){
        zoom=2;
        Gdiplus::Bitmap image(width*2,height*2,PixelFormat32bppPARGB);
        {G g(&image);g.ScaleTransform(zoom,zoom);draw(g);}
        CLSID png{0x557cf406,0x1a04,0x11d3,{0x9a,0x73,0x00,0x00,0xf8,0x1e,0xf3,0x2e}};
        check(image.Save(L"tray.png",&png)==Gdiplus::Ok);
        check(hit(520,470)==6&&hit(130,230)==0&&hit(520,550)==7&&hit(120,632)==8);
        zoom=1;
    }
    ~QuickPanel(){
        if(window&&IsWindow(window))DestroyWindow(window);
        avatar.reset();
        if(gdip)Gdiplus::GdiplusShutdown(gdip);
    }
};
