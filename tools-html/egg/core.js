/* 그림 도구: 모든 동물이 함께 쓴다 */
const TAU=Math.PI*2,rad=d=>d*Math.PI/180,cl=(x,a=0,b=1)=>x<a?a:x>b?b:x,mix=(a,b,t)=>a+(b-a)*t;
const ss=(a,b,x)=>{x=cl((x-a)/(b-a));return x*x*(3-2*x)};
function rng(s){return()=>{s|=0;s=s+0x6D2B79F5|0;let t=Math.imul(s^s>>>15,1|s);t=t+Math.imul(t^t>>>7,61|t)^t;return((t^t>>>14)>>>0)/4294967296}}
const hash=(x,y)=>{let h=Math.imul(x,374761393)+Math.imul(y,668265263)|0;h=Math.imul(h^h>>>13,1274126177);return((h^h>>>16)>>>0)/4294967296};
function vn(x,y){const i=Math.floor(x),j=Math.floor(y);let u=x-i,v=y-j;u=u*u*(3-2*u);v=v*v*(3-2*v);
 return mix(mix(hash(i,j),hash(i+1,j),u),mix(hash(i,j+1),hash(i+1,j+1),u),v)}
const fbm=(x,y)=>vn(x,y)*.5+vn(x*2.1+7,y*2.1+3)*.28+vn(x*4.3+1,y*4.3+9)*.15+vn(x*8.7,y*8.7)*.07;
const hex=h=>[1,3,5].map(i=>parseInt(h.substr(i,2),16));
function ramp(p){const c=p.map(hex);return t=>{t=cl(t)*(c.length-1);const i=Math.min(c.length-2,t|0),f=t-i;return[0,1,2].map(k=>mix(c[i][k],c[i+1][k],f))}}
const rgb=(c,a=1)=>`rgba(${c[0]|0},${c[1]|0},${c[2]|0},${a})`;
const mk=(w,h)=>{const c=document.createElement('canvas');c.width=Math.max(1,Math.round(w));c.height=Math.max(1,Math.round(h));return c};
function soft(c,n){let a=c;const st=[];for(let i=0;i<n;i++){const b=mk(a.width/2,a.height/2);b.getContext('2d').drawImage(a,0,0,b.width,b.height);st.push([a.width,a.height]);a=b}
 while(st.length){const[w,h]=st.pop(),b=mk(w,h),x=b.getContext('2d');x.imageSmoothingQuality='high';x.drawImage(a,0,0,w,h);a=b}return a}
const RES=1.6,LX=.46,LY=-.66,LZ=.59;

let g,cv,SC=1,OX=0,OY=0;
const NX=740,NY=690;
/* ---------- 솜털: 덩어리 입체 + 깃 한 올씩 ---------- */
function fluff(o){const w=o.w,h=o.h,F=new Float32Array(w*h),Z=new Float32Array(w*h),L=new Float32Array(w*h),R=rng(o.seed||1),k=o.k||26;
 for(let j=0;j<h;j++)for(let i=0;i<w;i++){const x=i-o.ox,y=j-o.oy;let f=1e9;
  for(const e of o.blobs){const[a,b,p,q,t]=e,c=Math.cos(t||0),s=Math.sin(t||0),u=((x-a)*c+(y-b)*s)/p,v=(-(x-a)*s+(y-b)*c)/q,d=(Math.hypot(u,v)-1)*Math.min(p,q);
   const m=cl(.5+.5*(d-f)/k);f=f>1e8?d:mix(d,f,m)-k*m*(1-m)}
  F[j*w+i]=f;const D=o.R,dd=cl(-f,0,D);Z[j*w+i]=Math.sqrt(D*D-(D-dd)*(D-dd))}
 const at=(M,x,y)=>M[cl(y|0,0,h-1)*w+cl(x|0,0,w-1)];
 for(let j=0;j<h;j++)for(let i=0;i<w;i++){const nx=-(at(Z,i+3,j)-at(Z,i-3,j))/6,ny=-(at(Z,i,j+3)-at(Z,i,j-3))/6,n=Math.hypot(nx,ny,1),df=(nx*LX+ny*LY+LZ)/n;
  L[j*w+i]=.08+.8*cl((df+.42)/1.42)+(fbm((i-o.ox)*.028+o.seed,(j-o.oy)*.028)-.5)*(o.lump||.22)+cl(ny/n)*.07}
 const S=RES,c=mk(w*S,h*S),x=c.getContext('2d'),col=ramp(o.pal);
 const b=mk(w,h),bx=b.getContext('2d'),im=bx.createImageData(w,h);
 for(let p=0;p<w*h;p++){const q=col(L[p]-.06);im.data[p*4]=q[0];im.data[p*4+1]=q[1];im.data[p*4+2]=q[2];im.data[p*4+3]=255*cl(-(F[p]+(o.inset||4))/5)}
 bx.putImageData(im,0,0);x.imageSmoothingQuality='high';x.drawImage(b,0,0,c.width,c.height);x.setTransform(S,0,0,S,o.ox*S,o.oy*S);x.lineCap='round';
 const pts=[];let guard=0;while(pts.length<o.n&&guard++<o.n*8){const i=R()*w,j=R()*h,f=at(F,i,j);if(f>-1)continue;if(f<-22&&R()<.25)continue;const X=i-o.ox,Y=j-o.oy,a=o.flow(X,Y)+(fbm(X*.03+9,Y*.03+o.seed)-.5)*(o.curl||1.6)+(R()-.5)*.35;pts.push([X,Y,a,at(L,i,j),R(),f])}
 const fx=o.dir||[-1,.5];pts.sort((a,b)=>(b[0]*fx[0]+b[1]*fx[1]+b[4]*40)-(a[0]*fx[0]+a[1]*fx[1]+a[4]*40));
 for(const[X,Y,a,l,r,f]of pts){let len=o.len*(.55+r*.75);if(f>-9)len*=.72;const ex=X+Math.cos(a)*len,ey=Y+Math.sin(a)*len,bend=(r-.5)*len*.5;
  x.strokeStyle=rgb(col(l+(r-.5)*(o.con||.2)+.03),f>-6?.5:.62);x.lineWidth=o.wid*(.6+r*.8);x.beginPath();x.moveTo(X,Y);x.quadraticCurveTo((X+ex)/2-Math.sin(a)*bend,(Y+ey)/2+Math.cos(a)*bend,ex,ey);x.stroke()}
 if(o.fade){x.globalCompositeOperation='destination-in';const q=x.createLinearGradient(...o.fade);q.addColorStop(0,'#000');q.addColorStop(1,'rgba(0,0,0,0)');x.fillStyle=q;x.fillRect(-o.ox,-o.oy,w,h)}
 return{c,w,h,ox:o.ox,oy:o.oy}}
const put=(s,x=g)=>x.drawImage(s.c,-s.ox,-s.oy,s.w,s.h);
