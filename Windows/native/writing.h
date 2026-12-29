#pragma once
#include <UIAutomation.h>
#include <atomic>
#pragma comment(lib,"oleaut32.lib")

namespace writing {
// Coordinates here are physical screen pixels, also on monitors left of primary.
inline RECT line(RECT caret, UINT dpi){
    const LONG h=std::max<LONG>(caret.bottom-caret.top,MulDiv(18,dpi,96));
    const LONG span=MulDiv(240,dpi,96);
    return {caret.left-span,caret.top-h,caret.right+span,caret.bottom+2*h};
}

inline bool compact(const RECT& box,UINT dpi){
    return !IsRectEmpty(&box)&&box.bottom-box.top<=MulDiv(144,dpi,96);
}

inline RECT nativeBox(const GUITHREADINFO& info,UINT dpi){
    RECT box{};
    if(info.hwndFocus){
        wchar_t cls[64]{};
        GetClassNameW(info.hwndFocus,cls,64);
        if((!_wcsicmp(cls,L"Edit")||!_wcsnicmp(cls,L"RichEdit",8))&&
           GetWindowRect(info.hwndFocus,&box)&&compact(box,dpi))return box;
    }
    RECT r=info.rcCaret;
    if(!info.hwndCaret||r.bottom<=r.top||!IsWindowVisible(info.hwndCaret))return {};
    MapWindowPoints(info.hwndCaret,nullptr,reinterpret_cast<POINT*>(&r),2);
    return line(r,dpi);
}

// UI Automation covers windowless fields, including XAML search and web forms.
// Request only geometry and control type. Never request text or key events.
inline RECT accessibleBox(IUIAutomation* ui,UINT dpi){
    ComPtr<IUIAutomationElement> element;
    if(!ui||FAILED(ui->GetFocusedElement(&element))||!element)return {};
    CONTROLTYPEID type=0;
    RECT box{};
    if(FAILED(element->get_CurrentControlType(&type))||
       FAILED(element->get_CurrentBoundingRectangle(&box))||IsRectEmpty(&box))return {};
    const bool edit=type==UIA_EditControlTypeId||type==UIA_ComboBoxControlTypeId;
    if(edit&&compact(box,dpi))return box;
    if(!edit&&type!=UIA_DocumentControlTypeId)return {};

    ComPtr<IUIAutomationTextPattern2> pattern;
    ComPtr<IUIAutomationTextRange> range;
    BOOL active=FALSE;
    if(SUCCEEDED(element->GetCurrentPatternAs(UIA_TextPattern2Id,IID_PPV_ARGS(&pattern)))&&pattern&&
       SUCCEEDED(pattern->GetCaretRange(&active,&range))&&active&&range){
        // Some providers give an empty rectangle for a zero-length caret.
        range->ExpandToEnclosingUnit(TextUnit_Character);
        SAFEARRAY* rects=nullptr;
        if(SUCCEEDED(range->GetBoundingRectangles(&rects))&&rects){
            RECT r{};
            double* values=nullptr;
            if(SafeArrayGetDim(rects)==1&&rects->rgsabound[0].cElements>=4&&
               SUCCEEDED(SafeArrayAccessData(rects,reinterpret_cast<void**>(&values)))){
                r={LONG(values[0]),LONG(values[1]),LONG(values[0]+values[2]),LONG(values[1]+values[3])};
                SafeArrayUnaccessData(rects);
            }
            SafeArrayDestroy(rects);
            if(r.bottom>r.top&&r.bottom-r.top<=MulDiv(160,dpi,96))return line(r,dpi);
        }
    }
    // If a large editor exposes no caret, keep its row under the pointer clear.
    POINT p{};
    if((edit||active)&&GetCursorPos(&p)&&PtInRect(&box,p))
        return line({p.x,p.y-10,p.x+1,p.y+10},dpi);
    return {};
}

// The animation loop never waits for an accessibility provider.
class Watcher {
    SRWLOCK lock=SRWLOCK_INIT;
    HWND owner=nullptr;
    RECT result{};
    HANDLE stop=nullptr,worker=nullptr;
    std::atomic<bool> paused{false};
    void publish(HWND hwnd,RECT box){
        AcquireSRWLockExclusive(&lock);
        owner=hwnd;result=box;
        ReleaseSRWLockExclusive(&lock);
    }
    void poll(){
        ComPtr<IUIAutomation2> ui;
        if(SUCCEEDED(CoCreateInstance(__uuidof(CUIAutomation8),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&ui)))){
            ui->put_ConnectionTimeout(350);
            ui->put_TransactionTimeout(300);
        }
        DWORD sampled=0;
        bool slow=false;
        HWND previous=nullptr;
        while(WaitForSingleObject(stop,90)==WAIT_TIMEOUT){
            if(paused.load()){previous=nullptr;continue;}
            HWND hwnd=GetForegroundWindow();
            DWORD process=0;
            GetWindowThreadProcessId(hwnd,&process);
            if(!hwnd||process==GetCurrentProcessId()){previous=nullptr;publish(nullptr,{});continue;}
            GUITHREADINFO info{};info.cbSize=sizeof(info);
            UINT dpi=GetDpiForWindow(hwnd);
            if(!dpi)dpi=96;
            RECT box{};
            if(GetGUIThreadInfo(0,&info))box=nativeBox(info,dpi);
            if(IsRectEmpty(&box)){
                DWORD now=GetTickCount();
                LASTINPUTINFO last{sizeof(last),0};
                const bool idle=GetLastInputInfo(&last)&&now-last.dwTime>1500;
                if(previous==hwnd&&now-sampled<(idle?1200u:150u)&&!(slow&&!idle))continue;
                slow=idle;sampled=now;
                box=accessibleBox(ui.Get(),dpi);
            }else sampled=GetTickCount()-2000;
            if(hwnd==GetForegroundWindow()){publish(hwnd,box);previous=hwnd;}
        }
    }
    static DWORD WINAPI run(void* ptr){
        if(SUCCEEDED(CoInitializeEx(nullptr,COINIT_MULTITHREADED))){
            static_cast<Watcher*>(ptr)->poll();
            CoUninitialize();
        }
        return 0;
    }
public:
    void start(){
        stop=CreateEvent(nullptr,TRUE,FALSE,nullptr);
        if(stop)worker=CreateThread(nullptr,0,run,this,0,nullptr);
    }
    void setPaused(bool value){
        paused.store(value);
        publish(nullptr,{});
    }
    RECT read(){
        HWND hwnd=GetForegroundWindow();
        AcquireSRWLockShared(&lock);
        RECT box=hwnd==owner?result:RECT{};
        ReleaseSRWLockShared(&lock);
        return box;
    }
    ~Watcher(){
        if(stop)SetEvent(stop);
        if(worker){WaitForSingleObject(worker,INFINITE);CloseHandle(worker);}
        if(stop)CloseHandle(stop);
    }
};

// Reserve one stable footprint for the whole cycle so paws, tail and sleep
// don't cause a side switch every time the visible frame changes.
struct Refuge {
    RECT box{};
    POINT anchor{};
    bool parked=false;
    double zoom=0;
    bool place(POINT p,RECT area,double scale,double& x,double& y){
        RECT r{};
        if(!IntersectRect(&r,&area,&box))return parked=false;
        const LONG half=LONG(std::ceil(84*scale)),top=LONG(std::ceil(116*scale)),
                   bottom=LONG(std::ceil(36*scale)),pad=LONG(std::ceil(12*scale));
        RECT nearBox{r.left-half-LONG(40*scale),r.top-bottom-LONG(20*scale),
                     r.right+half+LONG(40*scale),r.bottom+top+LONG(20*scale)};
        // Two thresholds keep a few pixels of pointer jitter at the edge
        // from alternating the fast clearing motion and the gentle return.
        if(parked){
            const LONG slack=LONG(std::ceil(10*scale));
            InflateRect(&nearBox,slack,slack);
        }
        if(!PtInRect(&nearBox,p))return parked=false;
        RECT safe{area.left+half,area.top+top,area.right-half,area.bottom-bottom};
        if(IsRectEmpty(&safe))return parked=false;
        auto fits=[&](POINT a){
            return a.x>=safe.left&&a.x<=safe.right&&a.y>=safe.top&&a.y<=safe.bottom&&
                (a.x+half+pad<=r.left||a.x-half-pad>=r.right||
                 a.y+bottom+pad<=r.top||a.y-top-pad>=r.bottom);
        };
        if(!parked||scale!=zoom||!fits(anchor)||
           std::abs(anchor.x-p.x)>half*4||std::abs(anchor.y-p.y)>top*4){
            const LONG cx=std::clamp(p.x,safe.left,safe.right);
            const LONG cy=std::clamp(p.y+LONG(40*scale),safe.top,safe.bottom);
            const POINT choices[]={{r.left-half-pad,cy},{r.right+half+pad,cy},
                                   {cx,r.top-bottom-pad},{cx,r.bottom+top+pad}};
            double best=1e30;
            parked=false;
            for(auto a:choices){
                if(!fits(a))continue;
                double score=std::hypot(double(a.x-p.x),double(a.y-p.y)-40*scale);
                // Leave room for suggestions below a short search field.
                if(a.x!=cx)score*=(r.right-r.left<=480*scale ? .32 : .8);
                if(score<best){anchor=a;best=score;parked=true;}
            }
            zoom=scale;
        }
        if(parked){x=anchor.x;y=anchor.y;}
        return parked;
    }
};

// Limit travel only when rejoining the pointer after leaving an editor.
// Distances and speeds are normalized to the current pet size and DPI.
struct ReturnMotion {
    double elapsed=-1;
    bool active()const{return elapsed>=0;}
    void reset(){elapsed=-1;}
    void start(){elapsed=0;}
    double fraction(double distance,double dt,double normal){
        if(!active())return normal;
        if(distance<3){reset();return normal;}
        // The first tick may include 100 ms spent sleeping before the pointer
        // moved. That time must not count towards acceleration or travel.
        const double step=std::min(dt,elapsed==0?1./60:1./30);
        elapsed+=step;
        const double u=std::min(1.,elapsed/.32);
        const double pace=60+840*u*u*(3-2*u)+2200*std::max(0.,elapsed-.55);
        const double brake=std::sqrt(2*3400*distance);
        const double limit=std::min(pace,brake)*step/distance;
        if(elapsed>=.32&&normal<=limit)reset();
        return std::min(normal,limit);
    }
};
}
