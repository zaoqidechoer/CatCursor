// Build the CatCursor rig once, keeping adjustable pigment channels separate.
// No photo, network access or JavaScript runtime is required by the desktop app.
const {createCanvas} = require('../native/node_modules/@napi-rs/canvas');
const fs = require('node:fs');
const {gzipSync} = require('node:zlib');
const assert = require('node:assert/strict');
require('../../Resources/cat.js');
const tau = 2*Math.PI;
const circle = (x,y,w,h) => Array.from({length:32},(_,i)=>
    [x+w*Math.cos(i*tau/32),y+h*Math.sin(i*tau/32)]);
function sticker(g,map,points,color) {
    const path=points.map(([x,y])=>map(x,y)).filter(p=>p.ok);
    if(path.length<3)return;
    g.fillStyle=color;
    g.beginPath();
    path.forEach((p,i)=>i?g.lineTo(p.u,p.v):g.moveTo(p.u,p.v));
    g.closePath();
    g.fill();
}
const black='#000000', red='#ff0000', green='#00ff00', blue='#0000ff';
const coats={};
for (let i=0;i<3;i++) coats['layer'+i]={
    ...CatRig.COATS.orange,fur:i===1?red:black,stripe:i===1?green:black,
    eye:i===1?blue:black, bib:i===2?red:black, socks:i===2?green:black, blaze:i===2?blue:black,
    lid:'#482b22',rim:'#714431',pupil:'#2c201b'
};
CatRig.addAnimal('jiujiu',{
    coats,
    paint(g,s,pose,h,{coat}) {
        // Project markings with the moving joints, testing against nearer limbs.
        function patch(center,rx,ry,depth,ignore,color) {
            const p=h.project(center);
            const ring=circle(0,0,rx,ry);
            sticker(g,(x,y)=>({u:p.x+x,v:p.y+y,
                ok:h.depthAt(p.x+x,p.y+y,ignore)<p.depth+depth}),ring,color);
        }
        const chest=h.add(s.chest,h.dir(s,h.V(0,-2,9)));
        patch(chest,9,13,5,1<<h.BODY,coat.bib);
        ['legFL','legFR','legBL','legBR'].forEach((leg,i)=>{
            patch(s[leg].foot,6.5,5.2,3,1<<(1+i),coat.socks);
        });
    },
    faceUnder(g,s,pose,h,{coat}) {
        const face=h.decal(s,0,-.18);
        sticker(g,face,circle(-4,-5.8,8,7.2),coat.bib);
        sticker(g,face,circle(4,-5.8,8,7.2),coat.bib);
        // Narrow, slightly off-centre white bridge widening towards the nose.
        sticker(g,face,[[-4,-3],[-3,1],[-1.5,5],[-1.2,10],[.6,12],[1.4,8],[1,5],[2,1],[4,-3]],coat.blaze);
        sticker(g,face,[[-2.7,.4],[-2,1.5],[2,1.5],[2.7,.4],[.5,-1.9],[-.5,-1.9]],'#e58683');
        for(const side of [1,-1]){
            const ear=side===1?s.earL:s.earR;
            const front=h.project(s.headAxes.z).depth;
            if(front<.25)continue;
            const tip=h.project(ear.tip), base=h.project(ear.base);
            const width=4*front;
            g.fillStyle='#f3b3a4';
            g.beginPath();
            for(const [t,dx] of [[.27,0],[.78,-width],[.82,width]]){
                const x=tip.x+(base.x-tip.x)*t+dx,y=tip.y+(base.y-tip.y)*t;
                dx?g.lineTo(x,y):g.moveTo(x,y);
            }
            g.fill();
        }
    },
    face(g,s,pose,h) {
        if(pose.eyes.open<.68||pose.eyes.happy>.4||pose.eyes.dizzy>.4)return;
        for(const side of [1,-1]){
            const eye=h.decal(s,side*h.DIM.eyeAz+pose.eyes.lookX*.09,h.DIM.eyeEl+pose.eyes.lookY*.09);
            sticker(g,eye,circle(-1.7,2,1.24,1.24),'#fffdf6');
        }
    }
});
const scale=2.5, n=680, origin=n/2;
const canvas=createCanvas(n,n),g=canvas.getContext('2d');
function draw(pose,layer) {
    g.resetTransform();
    g.clearRect(0,0,n,n);
    CatRig.draw(g,pose,{coat:'layer'+layer,scale,x:origin,y:origin});
    return Buffer.from(canvas.data());
}
function encode(pose) {
    const base=draw(pose,0), a=draw(pose,1), b=draw(pose,2);
    let x0=n,y0=n,x1=-1,y1=-1;
    for(let i=3;i<base.length;i+=4)if(base[i]){
        const x=(i>>2)%n,y=Math.floor((i>>2)/n);
        x0=Math.min(x0,x);x1=Math.max(x1,x);y0=Math.min(y0,y);y1=Math.max(y1,y);
    }
    assert(x0>0&&y0>0&&x1<n-1&&y1<n-1&&x0<x1,'empty or clipped frame');
    const w=x1-x0+1,h=y1-y0+1, pixels=Buffer.alloc(w*h*10);
    let j=0;
    for(let y=y0;y<=y1;y++) for(let x=x0;x<=x1;x++){
        const i=(y*n+x)*4;
        for(let c=0;c<4;c++) pixels[j++]=base[i+c];
        for(const src of [a,b])for(let c=0;c<3;c++)pixels[j++]=Math.max(0,src[i+c]-base[i+c]);
    }
    const data=gzipSync(pixels,{level:3});
    return [ints(x0-origin,y0-origin,w,h,data.length),data];
}
function ints(...values) {
    const buf=Buffer.alloc(values.length*4);
    values.forEach((v,i)=>buf.writeInt32LE(v,i*4));
    return buf;
}
const groups=[
    ['idle',16,6],['walk',16,20],['run',16,16],['pawLeft',8,14],['pawRight',8,14],
    ['sit',1,24],['lieDown',1,36],['sleep',1,32],['wake',1,18],['roll',1,28]
];
const frames=[ints(groups.length)];
for (const [name,dirs,count] of groups) {
    frames.push(ints(name.length,dirs,count),Buffer.from(name));
    const c=CatClips.clips[name];
    for (let d=0;d<dirs;d++)for(let f=0;f<count;f++){
        const angle=dirs===1?-.32:tau*d/dirs;
        const t=f/(c.loop?count:count-1),pose=c.pose(t,angle);
        pose.root.yaw+=angle;
        if(name==='sleep')pose.fx.phase=t;
        frames.push(...encode(pose));
    }
    console.log(name,dirs*count);
}
fs.writeFileSync('../../dist/jiujiu.bin',Buffer.concat(frames));
