// Build the CatCursor rig once, keeping adjustable pigment channels separate.
// No photo, network access or JavaScript runtime is required by the desktop app.
const {createCanvas} = require('../native/node_modules/@napi-rs/canvas');
const fs = require('node:fs');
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
// Every three adjustable pigments share one RGB pass. The first pass
// contains only the fixed outlines, highlights and shadows.
const v8=require('node:v8');
const workerData=process.argv[2]==='--shape'?{shape:Number(process.argv[3])}:null;
const shape=workerData?.shape||0;
const round=!!(shape&1), fluffy=!!(shape&2), shortEars=!!(shape&4), bob=!!(shape&8);
const coats={};
for(let i=0;i<=4;i++){
    const ink=j=>i===1+Math.floor(j/3)?[red,green,blue][j%3]:black;
    coats['layer'+i]={...CatRig.COATS.orange,fur:ink(0),stripe:ink(1),left:ink(2),
        bib:ink(3),paws:[ink(4),ink(9),ink(10),ink(11)],blaze:ink(5),
        right:ink(6),nose:ink(7),ear:ink(8),lid:'#482b22',rim:'#714431',pupil:'#2c201b'};
}
const bulk=(round?1.24:1)*(fluffy?1.08:1);
const widen=pair=>pair.map(n=>n*bulk);
CatRig.addAnimal('jiujiu',{
    coats,
    dim:{skull:[26+(round?2:0)+(fluffy?2:0),20+(round?2:0),21.5],tailLen:bob?25:52,
        tailR0:fluffy?7:4.5,tailR1:fluffy?4.8:bob?3.3:1.7},
    body:{pelvis:widen([14.8,19]),mid:widen([14.4,19]),chest:widen([14.6,16.4]),
        neck:widen([10.6,12.6]),front:fluffy?[8.8,7.4]:[7.4,6.4]},
    ...(shortEars?{ears(side,e,hi,h){
        const count=hi?12:7;
        return Array.from({length:count},(_,j)=>{
            const t=j/(count-1),w=3+7*Math.sin(t*1.46);
            return {x:side*(17.5-2*t),y:32-17*t,z:-2.5+2*t,hw:w,hh:2.5,th:w*.78,
                a:-(e.pitch||0)*(1-t),b:-side*(e.splay||0)*(1-t)};
        });
    }}:{}),
    ...(fluffy?{skull(){
        return [-1,1].map(side=>[
            {x:side*19,y:-7,z:1,r:[12,10,14]},
            {x:side*27,y:-5,z:1,r:[7,5,8]},
            {x:side*31,y:-3,z:1,r:[4,2,5]}]);
    }}:{}),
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
            patch(s[leg].foot,6.5,5.2,3,1<<(1+i),coat.paws[i]);
        });
    },
    faceUnder(g,s,pose,h,{coat}) {
        // The rig asks for the eye paint once per visible iris, left first.
        const left=h.decal(s,h.DIM.eyeAz+pose.eyes.lookX*.09,h.DIM.eyeEl+pose.eyes.lookY*.09);
        let first=left(0,0).f>.08;
        Object.defineProperty(coat,'eye',{configurable:true,get(){
            const color=first?coat.left:coat.right;first=false;return color;
        }});
        const face=h.decal(s,0,-.18);
        sticker(g,face,circle(-4,-5.8,8,7.2),coat.bib);
        sticker(g,face,circle(4,-5.8,8,7.2),coat.bib);
        // Narrow, slightly off-centre white bridge widening towards the nose.
        sticker(g,face,[[-4,-3],[-3,1],[-1.5,5],[-1.2,10],[.6,12],[1.4,8],[1,5],[2,1],[4,-3]],coat.blaze);
        sticker(g,face,[[-2.7,.4],[-2,1.5],[2,1.5],[2.7,.4],[.5,-1.9],[-.5,-1.9]],coat.nose);
        for(const side of [1,-1]){
            const ear=side===1?s.earL:s.earR;
            const front=h.project(s.headAxes.z).depth;
            if(front<.25)continue;
            const tip=h.project(ear.tip), base=h.project(ear.base);
            const width=4*front;
            g.fillStyle=coat.ear;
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
const scale=2, n=560, origin=n/2;
const canvas=createCanvas(n,n),g=canvas.getContext('2d');
function draw(pose,layer) {
    g.resetTransform();
    g.clearRect(0,0,n,n);
    const skeleton=CatRig.draw(g,pose,{coat:'layer'+layer,scale,x:origin,y:origin});
    if(!layer)neck=skeleton;
    const pixels=g.getImageData(0,0,n,n).data;
    for(let p=3;p<pixels.length;p+=4){
        const a=pixels[p];
        if(a&&a!==255)for(let j=p-3;j<p;j++)pixels[j]=Math.round(pixels[j]*a/255);
    }
    return pixels;
}
let neck;
// Keep a sparse accessory mask, so removing the collar restores the exact
// original pixels. Project it under the chin, towards the moving chest.
const accessory=createCanvas(96,96), pen=accessory.getContext('2d');
function accessories(base,x0,y0,w,h){
    const a=CatRig.project(neck.head),b=CatRig.project(neck.chest);
    const dx=b.x-a.x,dy=b.y-a.y,len=Math.hypot(dx,dy);
    // A frontal head overlaps the chest even while standing. Fade only
    // when the chin actually covers the collar (curled up or rolling).
    if(len<8)return Buffer.alloc(0);
    const visible=Math.min(1,(len-8)/4);
    const ux=dx/len,uy=dy/len;
    const x=Math.round(origin+scale*(a.x+ux*(round?19:17))),y=Math.round(origin+scale*(a.y+uy*(round?19:17)));
    const front=CatRig.project(neck.headAxes.z);
    pen.resetTransform();pen.globalAlpha=1;pen.clearRect(0,0,96,96);
    pen.translate(48,48);pen.rotate(Math.atan2(-ux,uy));pen.scale(scale,scale);
    const out=Buffer.alloc(96*96*12);let k=0;
    function mask(id){
        const data=pen.getImageData(0,0,96,96).data;
        for(let j=0;j<96;j++)for(let i=0;i<96;i++){
            const off=(j*96+i)*4,alpha=data[off+3];
            if(!alpha)continue;
            const u=x+i-48,v=y+j-48;
            if(u<x0||v<y0||u>=x0+w||v>=y0+h)continue;
            const pos=(v*n+u)*4;
            if(base[pos+3]<245||base[pos]>140)continue;
            out.writeUInt32LE((v-y0)*w+u-x0,k);k+=4;
            out[k++]=id;out[k++]=Math.round(alpha*visible);
        }
    }
    pen.lineWidth=3.4;pen.lineCap='round';pen.strokeStyle=red;
    pen.beginPath();pen.moveTo(-12*bulk,-2);pen.quadraticCurveTo(0,4,12*bulk,-2);pen.stroke();
    mask(1);
    if(front.depth>.08){
        pen.clearRect(-40,-40,80,80);
        pen.globalAlpha=Math.min(1,(front.depth-.08)*4);
        pen.beginPath();pen.arc(front.x*9,4,3.65,0,tau);pen.fillStyle=red;pen.fill();
        mask(2);
        pen.clearRect(-40,-40,80,80);
        pen.beginPath();pen.arc(front.x*9-1,3,1,0,tau);pen.fill();mask(3);
    }
    return out.subarray(0,k);
}
const recipes=[],keys=new Map();
const row=Buffer.alloc(16),quantized=Buffer.alloc(16);
function recipe(layers,i){
    const base=layers[0];
    if(!base[i+3])return 0;
    for(let j=0;j<4;j++)row[j]=base[i+j];
    let k=4;
    for(let layer=1;layer<=4;layer++)for(let j=0;j<3;j++)
        row[k++]=Math.max(0,layers[layer][i+j]-base[i+j]);
    for(let j=0;j<16;j++)quantized[j]=row[j]>>3;
    quantized[3]=row[3];
    const key=quantized.toString('latin1');
    let id=keys.get(key);
    if(id===undefined){
        id=recipes.length+1;assert(id<=65535,'too many recipes');
        recipes.push(Buffer.from(row));keys.set(key,id);
    }
    return id;
}
// Each packet stores up to 127 literal indices or one repeated index.
function pack(ids){
    const packed=Buffer.alloc(ids.length*3);
    let o=0;
    for(let i=0;i<ids.length;){
        let end=i+1;
        while(end<ids.length && end-i<127 && ids[end]===ids[i])end++;
        if(end-i>=3){
            packed[o++]=128+end-i;
            packed.writeUInt16LE(ids[i],o);o+=2;
        }else{
            while(end<ids.length && end-i<127 &&
                !(ids[end]===ids[end+1] && ids[end]===ids[end+2]))end++;
            packed[o++]=end-i;
            for(let j=i;j<end;j++){packed.writeUInt16LE(ids[j],o);o+=2;}
        }
        i=end;
    }
    return Buffer.from(packed.subarray(0,o));
}
function encode(pose) {
    const layers=[0,1,2,3,4].map(i=>draw(pose,i)),base=layers[0];
    let x0=n,y0=n,x1=-1,y1=-1;
    for(let i=3;i<base.length;i+=4)if(base[i]){
        const x=(i>>2)%n,y=Math.floor((i>>2)/n);
        x0=Math.min(x0,x);x1=Math.max(x1,x);y0=Math.min(y0,y);y1=Math.max(y1,y);
    }
    assert(x0>0&&y0>0&&x1<n-1&&y1<n-1&&x0<x1,'empty or clipped frame');
    const w=x1-x0+1,h=y1-y0+1, pixels=new Uint16Array(w*h);
    let j=0;
    for(let y=y0;y<=y1;y++)for(let x=x0;x<=x1;x++)
        pixels[j++]=recipe(layers,(y*n+x)*4);
    const data=pack(pixels);
    const extra=accessories(base,x0,y0,w,h);
    return [ints(x0-origin,y0-origin,w,h,data.length,extra.length),data,extra];
}
function ints(...values) {
    const buf=Buffer.alloc(values.length*4);
    values.forEach((v,i)=>buf.writeInt32LE(v,i*4));
    return buf;
}
// Reuse upstream poses for every combination of build, coat, ears and tail.
const groups=[];
exports.begin=(key,dirs,count)=>groups.push({key,dirs,count,poses:[]});
exports.capture=pose=>groups.at(-1).poses.push(pose);
async function generate(groups,file){
    const frames=[];
    for(const {key,dirs,count,poses} of groups){
        frames.push(ints(key.length,dirs,count),Buffer.from(key));
        for(const pose of poses){
            frames.push(...encode(pose));
            if(frames.length%60===2){
                // Yield to let the canvas binding release its native readbacks.
                await new Promise(resolve=>setImmediate(resolve));
                global.gc?.();
            }
        }
        if(!shape)console.log('finished',key,recipes.length,Math.round(process.memoryUsage().rss/1e6),'MB');
    }
    fs.writeFileSync(file,Buffer.concat([ints(3,scale,recipes.length),...recipes,ints(groups.length),...frames]));
    console.log('shape',shape,'recipes',recipes.length,'bytes',fs.statSync(file).size);
}
if(workerData)generate(v8.deserialize(fs.readFileSync(process.argv[4])),process.argv[5]);
exports.save=async filename=>{
    const temp=fs.mkdtempSync(filename+'.tmp-');
    const files=Array.from({length:16},(_,i)=>temp+'/'+i);
    const tasks=temp+'/poses';
    fs.writeFileSync(tasks,v8.serialize(groups));
    let cursor=0;
    async function worker(){
        while(cursor<files.length){
            const shape=cursor++;
            await new Promise((resolve,reject)=>{
                const w=require('node:child_process').spawn(process.execPath,
                    ['--expose-gc',__filename,'--shape',String(shape),tasks,files[shape]],{windowsHide:true,stdio:'inherit'});
                w.once('error',reject);w.once('exit',code=>code?reject(new Error('shape '+shape+' failed')):resolve());
            });
        }
    }
    await Promise.all(Array.from({length:3},worker));
    const fd=fs.openSync(filename,'w');
    try{
        fs.writeFileSync(fd,ints(...files.map(file=>fs.statSync(file).size)));
        for(const file of files)fs.writeFileSync(fd,fs.readFileSync(file));
    }finally{fs.closeSync(fd);}
    for(const file of [...files,tasks])fs.unlinkSync(file);
    fs.rmdirSync(temp);
};
