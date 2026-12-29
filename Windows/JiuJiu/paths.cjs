const assert=require('node:assert/strict');
const tau=2*Math.PI;

// Flatten and simplify in the 2x canvas coordinate space, then store positions
// as deltas in eighths of a pixel. End points are always retained.
function simplify(p,tolerance){
    const keep=new Uint8Array(p.length);
    function visit(l,r){
        const [x,y]=p[l],dx=p[r][0]-x,dy=p[r][1]-y,len=dx*dx+dy*dy;
        let best=tolerance*tolerance,split=-1;
        for(let j=l+1;j<r;j++){
            const u=p[j][0]-x,v=p[j][1]-y;
            const t=len?Math.max(0,Math.min(1,(u*dx+v*dy)/len)):0;
            const d=(u-t*dx)**2+(v-t*dy)**2;
            if(d>best){split=j;best=d;}
        }
        if(split>0){keep[split]=1;visit(l,split);visit(split,r);}
    }
    keep[0]=keep[p.length-1]=1;visit(0,p.length-1);
    return p.filter((_,i)=>keep[i]);
}

module.exports=class Recorder {
    matrix=[1,0,0,1,0,0];
    globalAlpha=1;
    lineWidth=1;
    stack=[];
    ops=[];
    clipped=false;
    paths=[];
    getTransform(){return {a:this.matrix[0],b:this.matrix[1]};}
    save(){
        const {matrix,globalAlpha,lineWidth,strokeStyle,fillStyle,clipped}=this;
        this.stack.push({matrix,globalAlpha,lineWidth,strokeStyle,fillStyle,clipped});
    }
    restore(){Object.assign(this,this.stack.pop());}
    point(x,y){
        const [a,b,c,d,e,f]=this.matrix;
        return [a*x+c*y+e,b*x+d*y+f];
    }
    translate(x,y){this.matrix=[...this.matrix.slice(0,4),...this.point(x,y)];}
    scale(x,y){
        const [a,b,c,d,e,f]=this.matrix;
        this.matrix=[a*x,b*x,c*y,d*y,e,f];
    }
    rotate(t){
        const [a,b,c,d,e,f]=this.matrix,x=Math.cos(t),y=Math.sin(t);
        this.matrix=[a*x+c*y,b*x+d*y,c*x-a*y,d*x-b*y,e,f];
    }
    beginPath(){this.paths=[];this.current=null;}
    moveTo(x,y){this.current=[this.point(x,y)];this.paths.push(this.current);}
    lineTo(x,y){if(!this.current)this.moveTo(x,y);else this.current.push(this.point(x,y));}
    closePath(){if(this.current)this.current.closed=true;}
    quadraticCurveTo(a,b,x,y){
        if(!this.current)this.moveTo(a,b);
        const [u,v]=this.current.at(-1),[m,n]=this.point(a,b),p=this.point(x,y);
        const N=Math.min(48,Math.ceil(Math.sqrt(Math.max(Math.abs(u-2*m+p[0]),Math.abs(v-2*n+p[1]))*2)));
        for(let j=1;j<N;j++){
            const t=j/N,s=1-t;
            this.current.push([s*s*u+2*s*t*m+t*t*p[0],s*s*v+2*s*t*n+t*t*p[1]]);
        }
        this.current.push(p);
    }
    bezierCurveTo(a,b,c,d,x,y){
        if(!this.current)this.moveTo(a,b);
        const p=this.current.at(-1),q=this.point(a,b),r=this.point(c,d),s=this.point(x,y);
        for(let j=1;j<=24;j++){
            const t=j/24,u=1-t;
            this.current.push([0,1].map(i=>u**3*p[i]+3*u*u*t*q[i]+3*u*t*t*r[i]+t**3*s[i]));
        }
    }
    arc(x,y,r,a,b,ccw){
        let span=b-a;
        if(ccw&&span>0)span-=tau;
        if(!ccw&&span<0)span+=tau;
        const [u,v,w,z]=this.matrix;
        const radius=r*Math.max(Math.hypot(u,v),Math.hypot(w,z));
        const n=Math.max(8,Math.ceil(Math.abs(span)*Math.sqrt(radius*2)));
        for(let j=0;j<=n;j++){
            const t=a+span*j/n;
            this.lineTo(x+r*Math.cos(t),y+r*Math.sin(t));
        }
    }
    clip(){this.clipped=true;}
    stroke(){this.paint(this.strokeStyle,this.lineWidth*Math.hypot(...this.matrix.slice(0,2)));}
    fill(){this.paint(this.fillStyle,0);}
    paint(color,width){
        const dynamic=typeof color==='number';
        let rgb=color,alpha=this.globalAlpha;
        if(!dynamic){
            if(color.startsWith('#')){
                const hex=color.slice(1);
                rgb=parseInt(hex.length===3?hex.replace(/./g,'$&$&'):hex,16);
            }else{
                const [,r,g,b,a]=color.match(/^rgba?\((.*?),(.*?),(.*?)(?:,(.*?))?\)$/)||[];
                assert(r!==undefined,color);rgb=(+r<<16)|(+g<<8)|+b;alpha*=a===undefined?1:+a;
            }
        }
        const paths=[];
        for(const path of this.paths){
            if(path.length<2)continue;
            const p=simplify(path,path.length>160 ? .33 : .21);
            if(p.length<(width?2:3))continue;
            p.closed=path.closed||!width;
            paths.push(p);
        }
        if(!paths.length)return;
        const mask=dynamic&&color===0;
        this.ops.push({paths,rgb,alpha,width,flags:(dynamic?4:0)|(mask?2:0)|(this.clipped?1:0)});
        // The original orange coat also clips stripes to its outline.
        if(color==='#EE8E35')this.ops.at(-1).flags|=2;
    }
    shadow(s,p){
        const opacity=p.shadow.alpha;
        if(opacity<=0)return;
        const feet=[s.legFL,s.legFR,s.legBL,s.legBR].map(l=>l.foot);
        const body=[...feet,s.spine,s.chest,s.pelvis];
        const xs=body.map(v=>v.x),left=Math.min(...xs)-11,right=Math.max(...xs)+11;
        const y=(s.spine.z*.375-p.root.y*.927)*2;
        const rx=(right-left)*p.shadow.scale;
        for(let j=0;j<3;j++){
            this.save();this.translate(left+right,y);
            this.scale(rx+j*4,11+j*3);this.beginPath();this.arc(0,0,1,0,tau);
            this.globalAlpha=.035*opacity;this.fillStyle='#101220';this.fill();
            this.ops.unshift(this.ops.pop());this.restore();
        }
    }
    encode(){
        const buf=Buffer.allocUnsafe(65536);
        let i=12,left=Infinity,right=-Infinity,top=Infinity,bottom=-Infinity;
        const delta=x=>{
            let v=x<0?-2*x-1:2*x;
            assert(v<16384);
            if(v>=128){buf[i++]=128|(v&127);v>>=7;}
            buf[i++]=v;
        };
        for(const {paths,rgb,alpha,width,flags} of this.ops){
            buf.writeUInt32LE((rgb|Math.min(255,Math.round(alpha*255))<<24)>>>0,i);i+=4;
            buf[i++]=flags;buf[i++]=Math.max(0,Math.min(255,Math.round(width*8)));
            buf.writeUInt16LE(paths.length,i);i+=2;
            for(const path of paths){
                buf.writeUInt16LE(path.length|(path.closed?32768:0),i);i+=2;
                let x=0,y=0;
                for(const [u,v] of path){
                    left=Math.min(left,u-width/2);right=Math.max(right,u+width/2);
                    top=Math.min(top,v-width/2);bottom=Math.max(bottom,v+width/2);
                    const xx=Math.round(u*8),yy=Math.round(v*8);
                    delta(xx-x);delta(yy-y);x=xx;y=yy;
                }
            }
        }
        const x=Math.floor(left)-1,y=Math.floor(top)-1;
        assert(i<buf.length&&x>=-280&&y>=-280&&right<279&&bottom<279);
        buf.writeInt16LE(x,0);buf.writeInt16LE(y,2);
        buf.writeInt16LE(Math.ceil(right)+1-x,4);buf.writeInt16LE(Math.ceil(bottom)+1-y,6);
        buf.writeInt32LE(i-12,8);
        return buf.subarray(0,i);
    }
};
