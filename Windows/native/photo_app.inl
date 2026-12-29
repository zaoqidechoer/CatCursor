// Additional members of App, enabled only for the photo build.
#include <mmsystem.h>
PhotoCoat custom;
HANDLE editor=nullptr;
std::wstring coatPath;
bool wasPaused=false,keepArrow=false,soundOn=false;
double lastSound=-10;
unsigned soundSeq=0;
QuickPanel panel;

void chirp(int kind,double t,bool force=false){
    if(benchmark||!soundOn)return;
    if(!force&&t-lastSound<2.2)return;
    lastSound=t;
    int id=kind==0?(201+int(soundSeq++%2)):(203+int(soundSeq++%2));
    PlaySoundW(MAKEINTRESOURCEW(id),GetModuleHandleW(nullptr),
        SND_RESOURCE|SND_ASYNC|SND_NODEFAULT|SND_NOSTOP);
}
void useCoat(bool photo,bool orange){
    pet.cat.hide();
    pet.atlas.invalidate();
    pet.atlas.photo.selected=photo;
    pet.orange=orange;
    dirty=true;
}
void reloadPhoto(){
    custom=PhotoCoat::load(coatPath);
    pet.atlas.photo.tint(custom);
    useCoat(true,false);
    pet.size=custom.size;
}
void editPhoto(){
    if(editor)return;
    wchar_t path[MAX_PATH]{};
    if(GetModuleFileName(nullptr,path,MAX_PATH)>=MAX_PATH)return;
    auto exe=std::wstring(path);
    exe.resize(exe.find_last_of(L'\\')+1);
    exe+=L"JiuJiu.Settings.exe";
    auto cmd=L"\""+exe+L"\" --edit";
    STARTUPINFO si{};si.cb=sizeof(si);
    PROCESS_INFORMATION child{};
    if(!CreateProcess(exe.c_str(),cmd.data(),nullptr,nullptr,FALSE,0,nullptr,nullptr,&si,&child)){
        MessageBox(control,L"请将 JiuJiu.Settings.exe 与主程序放在同一目录。",L"猫猫光标",MB_ICONINFORMATION);
        return;
    }
    CloseHandle(child.hThread);
    editor=child.hProcess;
    wasPaused=paused;
    if(!paused)pause();
    check(SetTimer(control,1,150,nullptr)!=0);
}
void editorTick(){
    if(!editor||WaitForSingleObject(editor,0)!=WAIT_OBJECT_0)return;
    KillTimer(control,1);
    DWORD code=0;
    GetExitCodeProcess(editor,&code);
    CloseHandle(editor);editor=nullptr;
    if(code==10){reloadPhoto();settings(false);}
    if(paused&&!wasPaused)pause();
}

void menu(){
    if(editor||panel.open())return;
    held=pet.drag=false;
    laser.set(0);
    panel.prepare(control,pet,custom.name,keepArrow,soundOn,paused);
    panel.show();
}
void command(int id){
    if(id==3)pause();
    if(id==4)quit=true;
    if(id==5&&!pet.atlas.photo.selected)reloadPhoto();
    if(id==6)editPhoto();
    if(id==7)keepArrow=!keepArrow;
    if(id==8){soundOn=!soundOn;if(soundOn)chirp(0,now(),true);}
    if(id==1||id==2)useCoat(false,id==2);
    if(id==55||id==78||id==116)pet.size=id;
    if(id!=0 && id!=6)settings(true);
    dirty=true;
}
