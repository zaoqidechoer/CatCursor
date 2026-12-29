// Bake compact, tintable paths instead of one full pixel atlas per body type.
const fs=require('node:fs');
const assert=require('node:assert/strict');
require('../../Resources/cat.js');
const Recorder=require('./paths.cjs');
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
// Register all 16 silhouettes against the same upstream poses. Numbers
// represent tint slots, not literal RGB values.
for(let shape=0;shape<16;shape++){
const round=!!(shape&1), fluffy=!!(shape&2), shortEars=!!(shape&4), bob=!!(shape&8);
const name='custom'+shape;
const coats={[name]:{...CatRig.COATS.orange,fur:0,stripe:1,left:2,bib:3,
    paws:[4,9,10,11],blaze:5,right:6,nose:7,ear:8,lid:'#482b22',rim:'#714431',pupil:'#2c201b'}};
const bulk=(round?1.24:1)*(fluffy?1.08:1);
const widen=pair=>pair.map(n=>n*bulk);
CatRig.addAnimal(name,{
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
}
function dress(g,s,shape){
    const a=CatRig.project(s.head),b=CatRig.project(s.chest);
    const dx=b.x-a.x,dy=b.y-a.y,len=Math.hypot(dx,dy);
    if(len<8)return;
    const front=CatRig.project(s.headAxes.z);
    const distance=shape&1?19:17;
    const bulk=(shape&1?1.24:1)*(shape&2?1.08:1);
    g.save();
    g.scale(2,2);
    g.translate(a.x+dx*distance/len,a.y+dy*distance/len);
    g.rotate(Math.atan2(-dx,dy));
    g.clipped=true;
    g.globalAlpha=Math.min(1,(len-8)/4);
    g.lineWidth=3.4;g.strokeStyle=12;g.beginPath();
    g.moveTo(-12*bulk,-2);g.quadraticCurveTo(0,4,12*bulk,-2);g.stroke();
    if(front.depth>.08){
        g.globalAlpha*=Math.min(1,(front.depth-.08)*4);
        g.fillStyle=13;g.beginPath();g.arc(front.x*9,4,3.65,0,tau);g.fill();
        g.fillStyle=14;g.beginPath();g.arc(front.x*9-1,3,1,0,tau);g.fill();
    }
    g.restore();
}
function draw(pose,shape){
    const coat=shape<16?'custom'+shape:shape===16?'black':'orange';
    const g=new Recorder();
    const s=CatRig.draw(g,pose,{coat,scale:2,shadow:false});
    if(shape<16)dress(g,s,shape);
    g.shadow(s,pose);
    return g.encode();
}
function ints(...values){
    const result=Buffer.alloc(values.length*4);
    values.forEach((v,i)=>result.writeInt32LE(v,i*4));
    return result;
}
const clips=[];
exports.begin=(name,dirs,count)=>clips.push({name,dirs,count,poses:[]});
exports.capture=pose=>clips.at(-1).poses.push(pose);
exports.save=filename=>{
    const fd=fs.openSync(filename,'w');
    try{
        fs.writeFileSync(fd,ints(4,2,clips.length));
        for(const {name,dirs,count,poses} of clips){
            assert.equal(poses.length,dirs*count);
            fs.writeFileSync(fd,Buffer.concat([ints(name.length,dirs,count),Buffer.from(name)]));
            for(const pose of poses){
                const variants=[];
                for(let i=0;i<18;i++)variants.push(draw(pose,i));
                fs.writeFileSync(fd,Buffer.concat(variants));
            }
            console.log(name,fs.fstatSync(fd).size);
        }
    }finally{fs.closeSync(fd);}
};
