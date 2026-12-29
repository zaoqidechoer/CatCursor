// Run the native renderer on synthetic coordinates. Do not register input,
// install cursors, write preferences or create a tray icon during the test.
static void testActions(App& app,std::ofstream& out){
    auto& pet=app.pet;
    auto require=[&](bool pass,const char* label){
        out<<(pass?"PASS ":"FAIL ")<<label<<std::endl;
        check(pass);
    };
    // A real Win32 edit control, without changing keyboard focus or sending keys.
    HWND edit=CreateWindowW(L"EDIT",nullptr,WS_CHILD,10,15,240,30,app.control,nullptr,nullptr,nullptr);
    check(edit!=nullptr);
    GUITHREADINFO focus{};focus.cbSize=sizeof(focus);focus.hwndFocus=edit;
    RECT field{},detected=writing::nativeBox(focus,96);
    GetWindowRect(edit,&field);
    DestroyWindow(edit);
    require(EqualRect(&detected,&field),"full search box protected before first keystroke");
    auto clear=[&](writing::Refuge& guard,POINT cursor,RECT work,double scale){
        double x=cursor.x,y=cursor.y;
        if(!guard.place(cursor,work,scale,x,y))return false;
        RECT bounds{LONG(x-84*scale),LONG(y-116*scale),LONG(x+84*scale),LONG(y+36*scale)},overlap{};
        return !IntersectRect(&overlap,&bounds,&guard.box)&&bounds.left>=work.left&&bounds.right<=work.right&&
               bounds.top>=work.top&&bounds.bottom<=work.bottom;
    };
    writing::Refuge guard;
    RECT primary{0,0,1280,720};
    guard.box={910,12,1275,55};
    require(clear(guard,{1100,30},primary,1)&&guard.anchor.x<guard.box.left,
            "top right search moves cat to free side");
    guard.box={0,512,1280,720};
    require(clear(guard,{80,650},primary,1.55)&&guard.anchor.y<512,"large cat above bottom editor");
    guard.box=writing::line({-985,202,-984,225},144);
    RECT other{-1920,-250,0,830};
    require(clear(guard,{-982,212},other,1.5),"caret on negative coordinate monitor at 150 percent");
    POINT settled=guard.anchor;
    OffsetRect(&guard.box,10,0);
    require(clear(guard,{-982,212},other,1.5)&&guard.anchor.x==settled.x&&guard.anchor.y==settled.y,
            "typing does not jiggle cat with each character");
    double tx=123,ty=456;
    require(!guard.place({-120,650},other,1.5,tx,ty)&&tx==123&&ty==456,
            "pointer away from editor keeps original chase target");
    guard.box={};
    require(!guard.place({50,40},primary,1,tx,ty),"lost focus releases protected area");
    guard.box={440,320,780,352};
    require(clear(guard,{610,340},primary,1)&&clear(guard,{610,260},primary,1),
            "a few pixels over the edge do not trigger a return");
    require(!guard.place({610,249},primary,1,tx,ty)&&!guard.place({610,260},primary,1,tx,ty),
            "edge jitter after release does not send cat back");
    writing::ReturnMotion motion;
    const double normal=1-std::exp(-interval*15);
    require(motion.fraction(300,interval,normal)==normal,"ordinary chase retains original response");
    motion.start();
    double gap=300,peak=0,first=0,previousStep=0;
    for(int i=0;i<60;i++){
        double dt=i?interval:.1;
        double travel=gap*motion.fraction(gap,dt,1-std::exp(-dt*15));
        if(i==0)first=travel;
        if(i<10)check(travel>previousStep);
        peak=std::max(peak,travel);previousStep=travel;
        gap-=travel;
    }
    require(first>0&&first<2&&peak<=16&&gap<1&&!motion.active(),
            "300 px return starts gently after sleep, accelerates and catches up");
    out<<"Return 300px first "<<first<<" peak "<<peak<<" remaining at 1s "<<gap<<std::endl;
    motion.start();
    gap=1200;
    for(int i=0;i<120;i++)gap-=gap*motion.fraction(gap,interval,normal);
    require(gap<1&&!motion.active(),"long return catches up without a final jump");
    for(int id=201;id<=204;id++)
        require(FindResourceW(nullptr,MAKEINTRESOURCEW(id),L"WAVE")!=nullptr,"embedded cat WAV resource");
    app.reloadPhoto();
    auto prefs=app.prefs;
    app.prefs=L"pointer-test.tmp";
    {std::ofstream previous(app.prefs.c_str());previous<<"photo\n100\n";}
    app.settings(false);
    require(app.pointerMode(false)==1&&app.pointerMode(true)==2&&pet.opacity==100&&!app.soundOn,"old preferences default to laser, full opacity, mute");
    app.command(78);app.command(5);
    require(pet.size==78,"custom selection keeps tray size");
    app.command(7);
    app.keepArrow=false;app.settings(false);
    require(app.keepArrow&&app.pointerMode(false)==0&&app.pointerMode(true)==0,"persistent system pointer, including drag");
    app.panel.prepare(app.control,pet,app.custom.name,app.keepArrow,app.soundOn,false);
    pet.atlas.invalidate();
    for(int i=0;i<70;i++)pet.atlas.get(i,.5);
    app.panel.preview();
    require(true,"quick panel avatar survives atlas cache eviction");
    app.command(7);
    require(!app.keepArrow&&app.pointerMode(false)==1,"switch back to laser");
    {std::ofstream extra(app.prefs.c_str());extra<<"photo\n100\nlaser\n45\nsound\n";}
    app.settings(false);
    require(pet.opacity==45&&app.soundOn,"read opacity and sound preference");
    app.command(8);
    require(!app.soundOn,"toggle sound from quick panel");
    pet.opacity=100;
    {std::ofstream coat(app.prefs.c_str());coat<<"Small\n55\n#FFEFA258\n#FFBB6329\n#FFC9BE69\n#FFFFF6E3\nTrue\nTrue\nTrue\nFalse\n";}
    auto smallCat=PhotoCoat::load(app.prefs);
    require(smallCat.shape==0&&smallCat.size==55&&smallCat.name==L"Small"&&smallCat.color[5]==smallCat.color[0],"small size preserves custom coat");
    {std::ofstream coat(app.prefs.c_str(),std::ios::app);
     coat<<"v3 15 2 13 50 1 1 #FF3399FF #FFEA9493 #FFEDA8A8 #FF2456A4 #FFFEDD43 #FF123456 #FF334455 #FF556677 #FF778899\n";}
    auto dressed=PhotoCoat::load(app.prefs);
    require(dressed.shape==15&&dressed.accessory==2&&dressed.color[6]==0x3399ff&&dressed.bell==0xfedd43,
        "read shape, bell and second iris");
    require(dressed.color[4]==0x123456&&dressed.color[9]==dressed.color[0]&&dressed.color[10]==0x556677&&
        dressed.color[11]==0x778899&&dressed.color[1]==0xd58240,"read paw mask and stripe mix");
    std::vector<std::vector<BYTE>> samples;
    auto remember=[&](int id){
        Frame f{};
        auto bytes=pet.atlas.photo.decode(id,f);
        std::vector<BYTE> image(bytes,bytes+f.w*f.h*4);
        if(std::find(samples.begin(),samples.end(),image)==samples.end())samples.push_back(std::move(image));
    };
    for(int shape=0;shape<16;shape++){
        dressed.shape=shape;
        pet.atlas.photo.tint(dressed);
        remember(black_sit.first);
    }
    for(Clip c:{black_walk,black_run,black_idle,black_stretch,black_pawLeft,black_pawRight,black_pawBoth,
        black_sit,black_lieDown,black_sleep,black_wake,black_roll,black_spinFall}){
        for(int d=0;d<c.dirs;d++){
            Frame f{};
            pet.atlas.photo.decode(c.first+d*c.count,f);
        }
    }
    for(int i=0;i<ball.count;i++){
        Frame f{};
        pet.atlas.photo.decode(ball.first+i,f);
    }
    require(true,"all 16 shapes, 13 clips, and 32 yarn poses decode with collar and bell");
    pet.atlas.photo.selected=false;
    remember(black_sit.first);remember(black_sit.first+coatOffset);
    require(samples.size()==18,"all 18 coat variants are distinct");
    for(Clip c:{black_walk,black_run,black_sit,black_sleep,black_roll,black_spinFall}){
        Frame f{};
        pet.atlas.photo.decode(c.first,f);
        pet.atlas.photo.decode(c.first+coatOffset,f);
    }
    require(true,"original black and orange poses decode");
    pet.atlas.photo.selected=true;
    pet.atlas.photo.tint(app.custom);pet.atlas.invalidate();
    DeleteFileW(app.prefs.c_str());app.prefs=prefs;
    app.keepArrow=true;
    for(Clip c:{black_walk,black_run,black_idle,black_stretch,black_pawLeft,black_pawRight,black_pawBoth,
        black_sit,black_lieDown,black_sleep,black_wake,black_roll,black_spinFall}){
        for(int d=0;d<c.dirs;d++)pet.atlas.get(c.first+d*c.count,.39);
    }
    require(coatOffset==1588,"all original poses for the photo coat");
    auto& yarnFrame=pet.atlas.get(ball.first,.39);
    for(int i=0;i<70;i++)pet.atlas.get(i,.39);
    require(yarnFrame.id==ball.first&&yarnFrame.scale==.39,"ball frame survives 60 cat frames");
    auto& catFrame=pet.atlas.get(black_sit.first,.39);
    for(int i=0;i<ball.count;i++)pet.atlas.get(ball.first+i,.39);
    require(catFrame.id==black_sit.first,"yarn rotation preserves cat cache");
    POINT pt{650,400};
    auto show=[&](double t){pet.render(pt,t,interval);};
    auto is=[&](Clip c){return pet.cat.last>=c.first&&pet.cat.last<c.first+c.dirs*c.count;};
    pet.opacity=50;show(0);require(pet.cat.opacity==128,"opacity applied to cat layer");
    pet.opacity=100;show(0);
    pt.x+=200;show(.02);require(is(black_run),"chase");
    for(int i=1;i<60;i++)show(.02+interval*i);
    show(1.2);require(is(black_sit),"sit");
    show(2.5);require(is(black_lieDown),"lie down");
    show(4.6);require(is(black_sleep),"sleep");
    pt.x+=2;show(4.65);require(is(black_wake),"wake");
    double t=5;
    for(Clip c:{black_pawLeft,black_pawRight,black_pawBoth,black_roll}){
        pet.play(c,.42,t);show(t+.15);require(is(c),"paw / roll");t+=1;
    }
    pet.drag=true;show(t);require(is(black_stretch)&&pet.yarn.last>=ball.first,"drag with yarn");
    pet.drop(t);show(t+.3);require(pet.yarn.last>=ball.first,"released yarn");
    show(t+1);require(pet.yarn.last<0,"yarn hidden");
    for(int i=0;i<8;i++){pt.x+=(i%2?-36:36);show(t+3+i*.08);}
    require(is(black_spinFall),"shake to spin");
    app.useCoat(false,true);show(t+4);require(pet.cat.last>=coatOffset,"original orange");
    app.useCoat(false,false);show(t+4);require(is(black_spinFall),"original black");
    app.reloadPhoto();show(t+4);require(is(black_spinFall),"photo skin returns");
    pt={(pet.work.left+pet.work.right)/2,(pet.work.top+pet.work.bottom)/2};
    pet.refuge.box={pt.x-170,pt.y-20,pt.x+170,pt.y+20};
    show(t+5);
    for(int i=1;i<=45;i++)show(t+5+interval*i);
    auto uncovered=[&](){
        RECT bounds{},overlap{};
        return GetWindowRect(pet.cat.hwnd,&bounds)&&!IntersectRect(&overlap,&bounds,&pet.refuge.box);
    };
    require(pet.refuge.parked&&uncovered(),"actual desktop sprite clears input");
    show(t+6.3);require(is(black_sit)&&uncovered(),"sit outside input");
    show(t+7.6);require(is(black_lieDown)&&uncovered(),"lie outside input");
    show(t+9.6);require(is(black_sleep)&&uncovered(),"sleep outside input");
    const auto beforeX=pet.x,beforeY=pet.y,beforeAngle=pet.angle;
    const double s=pet.dpi*pet.size/100.;
    pt.x+=LONG(150*s);pt.y-=20+LONG(90*s);
    pet.render(pt,t+9.7,.1);
    const auto firstStep=std::hypot(pet.x-beforeX,pet.y-beforeY)/s;
    require(!pet.refuge.parked&&pet.rejoin.active()&&firstStep<2&&is(black_walk),
            "leaving input from sleep starts with a small walking step");
    require(pet.woke&&std::abs(std::remainder(pet.angle-beforeAngle,tau))<=14*interval+.0001,
            "leaving input preserves wake cue without snapping the head around");
    for(int i=1;i<=60;i++)show(t+9.7+interval*i);
    require(!pet.rejoin.active()&&std::hypot(pet.x-pt.x,pet.y-pt.y)<60*s,
            "cat returns to regular pointer distance");
    pet.rejoin.start();
    pet.drag=true;show(t+10.8);require(!pet.refuge.parked&&!pet.rejoin.active()&&is(black_stretch),
            "drag cancels return easing and still follows mouse");
    pet.drag=false;pet.refuge.box={};
    require(app.laser.mode==0,"test did not replace the system pointer");
}
static int photoTests(){
    if(FAILED(CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED)))return 1;
    int result=0;
    std::ofstream out("native-tests.txt");
    try {
        App app;app.benchmark=true;app.init(GetModuleHandle(nullptr));
        testActions(app,out);
        app.pet.actionTime=-10;app.pet.screen=nullptr;app.pet.lastTurn=-10;
        app.pet.released=-10;app.pet.turns=0;app.pet.direction=0;
        app.run();
        out<<"OK"<<std::endl;
    }catch(...){out<<"FAILED"<<std::endl;result=1;}
    CoUninitialize();
    return result;
}
