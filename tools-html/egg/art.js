/* 피부(비늘·젖은 살갗) 입체, 알 도구, 공통 그림 */
function worley(x,y){const i=Math.floor(x),j=Math.floor(y);let a=9,b=9;for(let v=-1;v<2;v++)for(let u=-1;u<2;u++){const p=i+u,q=j+v,dx=p+hash(p,q)-x,dy=q+hash(q+71,p+13)-y,d=Math.sqrt(dx*dx+dy*dy);if(d<a){b=a;a=d}else if(d<b)b=d}return[a,b]}
const m3=(a,b,t)=>[mix(a[0],b[0],t),mix(a[1],b[1],t),mix(a[2],b[2],t)];
/* blobs: [x,y,rx,ry,각도] 타원 또는 [x1,y1,r1,x2,y2,r2] 굵기가 변하는 막대 */
function hide(o){const q=o.q||1.5,W=o.w*q|0,H=o.h*q|0,F=new Float32Array(W*H),Z=new Float32Array(W*H),k=o.k||18;
 const B=o.blobs.map(e=>e.length>5?{s:1,e,dx:e[3]-e[0],dy:e[4]-e[1],n:((e[3]-e[0])**2+(e[4]-e[1])**2)||1}:{e,c:Math.cos(e[4]||0),i:Math.sin(e[4]||0),m:Math.min(e[2],e[3])});
 for(let j=0;j<H;j++)for(let i=0;i<W;i++){const x=(i+.5)/q-o.ox,y=(j+.5)/q-o.oy;let f=1e9,R=10;
  for(const b of B){const e=b.e;let d,r;if(b.s){const t=cl(((x-e[0])*b.dx+(y-e[1])*b.dy)/b.n);r=mix(e[2],e[5],t);d=Math.hypot(x-e[0]-b.dx*t,y-e[1]-b.dy*t)-r}else{const u=((x-e[0])*b.c+(y-e[1])*b.i)/e[2],v=(-(x-e[0])*b.i+(y-e[1])*b.c)/e[3];r=b.m;d=(Math.hypot(u,v)-1)*r}
   if(f>1e8){f=d;R=r}else{const m=cl(.5+.5*(d-f)/k);f=mix(d,f,m)-k*m*(1-m);R=mix(r,R,m)}}
  const p=j*W+i;F[p]=f;if(f<2){const dd=cl(-f,0,R);Z[p]=Math.sqrt(Math.max(0,R*R-(R-dd)*(R-dd)))+(o.bump?o.bump(x,y)*cl(-f/10):0)}}
 const c=mk(W,H),x2=c.getContext('2d'),im=x2.createImageData(W,H),d=im.data;
 for(let j=0;j<H;j++)for(let i=0;i<W;i++){const p=j*W+i,f=F[p];if(f>1)continue;const x=(i+.5)/q-o.ox,y=(j+.5)/q-o.oy;
  const l=i?p-1:p,r=i<W-1?p+1:p,u=j?p-W:p,v=j<H-1?p+W:p;const nx=-(Z[r]-Z[l])*q/2,ny=-(Z[v]-Z[u])*q/2,n=Math.hypot(nx,ny,1),df=(nx*LX+ny*LY+LZ)/n,w=cl((df+.38)/1.38);
  const li=(o.amb||.3)+.86*Math.pow(w,1.2)+cl(ny/n)*.1,a=o.col(x,y,f,ny/n,w);
  const hz=LZ+1,hl=Math.hypot(LX,LY,hz),sp=o.gloss?Math.pow(cl((nx*LX+ny*LY+hz)/n/hl),o.rough||30)*o.gloss*255:0,rim=Math.pow(1-1/n,4)*(o.rim===undefined?24:o.rim);
  d[p*4]=a[0]*li+sp+rim;d[p*4+1]=a[1]*li+sp+rim;d[p*4+2]=a[2]*li*.97+sp+rim*.8;d[p*4+3]=255*cl(-f*q+.4)*(a[3]===undefined?1:a[3])}
 x2.putImageData(im,0,0);if(o.fade){x2.setTransform(q,0,0,q,o.ox*q,o.oy*q);x2.globalCompositeOperation='destination-in';const z=x2.createLinearGradient(...o.fade);z.addColorStop(0,'#000');z.addColorStop(1,'rgba(0,0,0,0)');x2.fillStyle=z;x2.fillRect(-o.ox,-o.oy,o.w,o.h)}
 return{c,w:o.w,h:o.h,ox:o.ox,oy:o.oy}}
const LYR=(s,x=g)=>put(s,x);
let shadowImg;function shadowInit(){shadowImg=mk(200,40);const x=shadowImg.getContext('2d');x.scale(1,.2);const q=x.createRadialGradient(100,100,10,100,100,100);q.addColorStop(0,'rgba(34,22,8,.8)');q.addColorStop(.5,'rgba(34,22,8,.42)');q.addColorStop(1,'rgba(34,22,8,0)');x.fillStyle=q;x.fillRect(0,0,200,200)}
function shade(x,y,rx,a){g.save();g.globalAlpha*=a;g.drawImage(shadowImg,x-rx,y-rx*.2,rx*2,rx*.4);g.restore()}
/* 눈: 종마다 홍채 색과 동공 모양만 바꾼다 */
function eyeball(x,y,r,o={}){g.save();g.translate(x,y);let q=g.createRadialGradient(0,0,r*.6,0,0,r*1.7);q.addColorStop(0,`rgba(20,12,6,${o.soft===undefined?.5:o.soft})`);q.addColorStop(1,'rgba(20,12,6,0)');g.fillStyle=q;g.beginPath();g.arc(0,0,r*1.7,0,TAU);g.fill();
 g.beginPath();g.ellipse(0,0,r,r*.95,0,0,TAU);g.save();g.clip();q=g.createRadialGradient(-r*.2,r*.4,r*.1,0,0,r*1.05);const I=o.iris||['#5a3418','#24140a','#0a0604'];q.addColorStop(0,I[0]);q.addColorStop(.6,I[1]);q.addColorStop(1,I[2]);g.fillStyle=q;g.fillRect(-r,-r,2*r,2*r);
 if(o.pupil){g.fillStyle='#0b0705';g.beginPath();g.ellipse(0,0,r*o.pupil[0],r*o.pupil[1],o.pa||0,0,TAU);g.fill()}
 g.fillStyle='rgba(255,255,255,.93)';g.beginPath();g.ellipse(r*.34,-r*.38,r*.25,r*.2,.4,0,TAU);g.fill();g.fillStyle='rgba(180,210,235,.28)';g.beginPath();g.ellipse(-r*.25,r*.45,r*.4,r*.17,-.3,0,TAU);g.fill();
 const s=cl(o.shut||0);if(s>.02){g.fillStyle=o.lid||'#6b6a52';g.fillRect(-r,-r*1.05,2*r,r*2.1*s);g.strokeStyle='rgba(20,12,6,.7)';g.lineWidth=r*.16;g.beginPath();g.moveTo(-r,-r+r*1.9*s);g.quadraticCurveTo(0,-r+r*2.25*s,r,-r+r*1.9*s);g.stroke()}
 g.restore();g.strokeStyle=o.ring||'rgba(24,14,6,.75)';g.lineWidth=r*.15;g.stroke();g.restore()}

/* ---------- 알 도구 ---------- */
function eggKit(o){const A=o.A,B=o.B,W=o.W,TILT=rad(o.tilt===undefined?24:o.tilt),K={A,B,TILT,o};
 const prof=K.prof=y=>{const L=2*A,q=(L*L-4*y*y)/(L*L+8*W*y+4*W*W);return q>0?B*Math.sqrt(q):0};
 const P=new Path2D();for(let i=0;i<=80;i++){const y=-A+2*A*i/80;P.lineTo(prof(y),y)}for(let i=80;i>=0;i--){const y=-A+2*A*i/80;P.lineTo(-prof(y),y)}P.closePath();
 const S=RES,w=(B+24)*2*S|0,h=(A+14)*2*S|0,img=mk(w,h);{const x=img.getContext('2d'),im=x.createImageData(w,h),d=im.data,lx=LX*Math.cos(TILT)+LY*Math.sin(TILT),ly=-LX*Math.sin(TILT)+LY*Math.cos(TILT),base=hex(o.base),spot=hex(o.spot||o.base);
 const bump=o.bump||((u,y)=>vn(u*.75,y*.75)*.0);
 for(let j=0;j<h;j++){const y=(j+.5)/S-h/S/2,r=prof(y);if(!r)continue;const dr=(prof(y+1)-prof(y-1))/2;
  for(let i=0;i<w;i++){const X=(i+.5)/S-w/S/2,e=r-Math.abs(X);if(e<-.6)continue;const z=Math.sqrt(Math.max(0,r*r-X*X));let nx=X,ny=-r*dr,nz=z;const n=Math.hypot(nx,ny,nz)||1;nx/=n;ny/=n;nz/=n;
   const pu=Math.asin(cl(X/r,-1,1))*r,gr2=fbm(pu*.02+o.seed,y*.02);nx+=(vn(pu*.75,y*.75)-.5)*.07;ny+=(vn(pu*.75+40,y*.75)-.5)*.07;
   if(o.bump){const b0=bump(pu,y);nx+=b0-bump(pu+1.2,y);ny+=b0-bump(pu,y+1.2)}
   const df=nx*lx+ny*ly+nz*LZ,wr=cl((df+.32)/1.32);const l=.36+.72*Math.pow(wr,1.15)+cl(ny*Math.cos(TILT)+nx*Math.sin(TILT))*.12,hl=Math.hypot(lx,ly,LZ+1),sp=Math.pow(cl((nx*lx+ny*ly+nz*(LZ+1))/hl),26)*(o.gloss===undefined?.2:o.gloss),rim=Math.pow(1-nz,3)*.16*cl(-df+.55);
   let s=0;if(o.amt){s=ss(o.cut,o.cut+.09,fbm(pu*.085+o.seed*3,y*.085))*.75;s=Math.max(s,ss(.8,.87,vn(pu*.26+o.seed,y*.26))*.6)*o.amt}
   const p=(j*w+i)*4,cc=c=>mix(base[c]*(.93+gr2*.14),spot[c],s);d[p]=cc(0)*l+255*sp+rim*190;d[p+1]=cc(1)*l*.985+248*sp+rim*165;d[p+2]=cc(2)*l*(.8+.14*cl(l))+230*sp+rim*110;d[p+3]=255*cl(e*S+.5)}}x.putImageData(im,0,0)}
 K.img=img;const eggImg=()=>g.drawImage(img,-w/S/2,-h/S/2,w/S,h/S);K.eggImg=eggImg;
 // 비쳐 보이는 속
 const gl=mk((B+10)*2.6,(A+10)*2.6);{const x=gl.getContext('2d'),R=rng(5+o.seed);x.setTransform(1.3,0,0,1.3,gl.width/2,gl.height/2);x.save();x.clip(P);let q=x.createRadialGradient(10,-10,20,0,0,A*1.08);q.addColorStop(0,'#ffd27a');q.addColorStop(.45,'#f79a3c');q.addColorStop(.8,'#c4501d');q.addColorStop(1,'#6e2210');x.fillStyle=q;x.fillRect(-250,-250,500,500);x.lineCap='round';
 const vein=(a,b,an,len,w)=>{if(w<.5)return;const set=()=>{x.lineWidth=w;x.strokeStyle='rgba(140,24,10,.55)'};set();x.beginPath();x.moveTo(a,b);for(let i=0;i<len;i++){an+=(R()-.5)*.5;a+=Math.cos(an)*9;b+=Math.sin(an)*9;x.lineTo(a,b);if(R()<.28){x.stroke();vein(a,b,an+(R()<.5?-.8:.8),len*.6|0,w*.6);x.beginPath();x.moveTo(a,b);set()}}x.stroke()};for(let i=0;i<9;i++)vein(0,40,i/9*TAU+R()*.4,16,5);
 if(o.air){x.beginPath();x.ellipse(0,-A*.87,150,62,0,0,TAU);x.fillStyle='rgba(255,232,170,.75)';x.fill();x.lineWidth=3;x.strokeStyle='rgba(150,50,18,.55)';x.stroke()}x.restore()}
 const glow=soft(gl,1),em=mk(300,340);{const x=em.getContext('2d');x.translate(150,170);x.fillStyle=x.strokeStyle='#4a130b';x.lineCap='round';o.embryo(x)}const emb=soft(em,3);
 // 깨지는 선
 const ZY=o.zy,ZB=26,ZR=prof(ZY)-1,PIP=[34,ZY+25],Rz=rng(44+o.seed),J=o.jag===undefined?1:o.jag,N=J<.6?14:26,front=[];
 for(let i=0;i<=N;i++){const u=-1+2*i/N,a=Math.asin(u*.9999);front.push([ZR*Math.sin(a),ZY+ZB*Math.cos(a)+(i&&i<N?(Rz()-.5)*(i%3?17:27)*(J<.6?1.3:1):0)])}
 const back=front.map((p,i)=>[p[0],ZY-ZB*.8*Math.sqrt(Math.max(0,1-(p[0]/ZR)**2))+(i&&i<N?(Rz()-.5)*15:0)]);
 const line=(c,l,s)=>{if(J<.6){for(let i=1;i<l.length-1;i++)c.quadraticCurveTo(...l[i],(l[i][0]+l[i+1][0])/2,(l[i][1]+l[i+1][1])/2);c.lineTo(...l[l.length-1])}else l.forEach((p,i)=>i&&c.lineTo(...p))};
 let pi=0;front.forEach((p,i)=>{if(Math.abs(p[0]-PIP[0])<Math.abs(front[pi][0]-PIP[0]))pi=i});
 const reg=pts=>{const p=new Path2D();p.moveTo(...front[0]);line(p,front);pts.forEach(q=>p.lineTo(...q));p.closePath();return p},bodyP=reg([[190,ZY],[190,230],[-190,230],[-190,ZY]]),capP=reg([[190,ZY],[190,-230],[-190,-230],[-190,ZY]]);
 const holeP=new Path2D();holeP.moveTo(...front[0]);line(holeP,front);line(holeP,back.slice().reverse());holeP.closePath();
 const rays=[];for(let k=0;k<7;k++){let a=k/7*TAU+Rz()*.5,x=PIP[0],y=PIP[1];const l=[[x,y]];for(let i=0;i<(J<.6?3:5+k%3);i++){a+=(Rz()-.5)*1.3;x+=Math.cos(a)*(9+Rz()*7);y+=Math.sin(a)*(9+Rz()*7);l.push([x,y])}rays.push(l)}
 const pip=[];for(let i=0;i<11;i++){const a=i/11*TAU,r=i%2?11+Rz()*5:18+Rz()*7;pip.push([Math.cos(a)*r*1.15,Math.sin(a)*r])}
 const lite=o.edge||'#fbeed4',dark=o.crack||'#3d2413';
 function poly(l,f){const n=(l.length-1)*cl(f);if(!(n>0))return;g.beginPath();g.moveTo(...l[0]);for(let i=1;i<l.length;i++){if(i<=n)g.lineTo(...l[i]);else{const t=n-(i-1);g.lineTo(mix(l[i-1][0],l[i][0],t),mix(l[i-1][1],l[i][1],t));break}}g.lineJoin='round';g.lineCap='round';g.save();g.translate(-1.3,1.6);g.strokeStyle='rgba(255,244,222,.75)';g.lineWidth=2.6;g.stroke();g.restore();g.strokeStyle=dark;g.lineWidth=o.cw||2.7;g.stroke()}
 const edge=(l,w,c)=>{g.beginPath();g.moveTo(...l[0]);line(g,l);g.lineJoin='round';g.lineWidth=w;g.strokeStyle=c;g.stroke()};
 K.inner=()=>{const q=g.createLinearGradient(-ZR,0,ZR,0),I=o.inner||['#e2cdaa','#a98a63','#5e4228'];q.addColorStop(0,I[0]);q.addColorStop(.55,I[1]);q.addColorStop(1,I[2]);g.fillStyle=q;g.fill(holeP);edge(back,3.4,lite)};
 K.draw=e=>{eggImg();if(e.glow>.01){g.save();g.globalAlpha=e.glow*.92;g.drawImage(glow,-(B+10),-(A+10),(B+10)*2,(A+10)*2);g.clip(P);g.translate(0,(o.emY===undefined?34:o.emY)+e.stir*4);g.rotate(e.stir*.09);const es=o.emS||.86;g.scale(es,es);g.globalAlpha=e.glow*.85;g.drawImage(emb,-150,-170,300,340);g.restore();g.save();g.globalAlpha=.32*e.glow;eggImg();g.restore()}
  if(e.crack>0){rays.forEach((l,i)=>poly(l,e.crack*1.5-i*.07));if(e.zip>0){poly(front.slice(pi),e.zip*1.15);poly(front.slice(0,pi+1).reverse(),e.zip)}
   if(e.hole>0){g.save();g.translate(...PIP);g.beginPath();pip.forEach((p,i)=>i?g.lineTo(p[0]*e.hole,p[1]*e.hole):g.moveTo(p[0]*e.hole,p[1]*e.hole));g.closePath();g.fillStyle='#1d0f07';g.fill();g.lineWidth=3;g.strokeStyle=lite;g.lineJoin='round';g.stroke();g.clip();if(e.beak>0){g.translate(-26+e.beak*17,5);g.rotate(-.12);o.poke(e.gape||0)}g.restore()}}};
 K.body=()=>{g.save();g.clip(bodyP);eggImg();g.restore();edge(front,4.2,lite);rays.forEach((l,i)=>{if(i%2&&l[3][1]>PIP[1]){g.save();g.clip(bodyP);poly(l,1);g.restore()}})};
 K.cap=f=>{g.save();g.clip(capP);eggImg();g.restore();if(f>=.5){const q=g.createLinearGradient(-ZR,0,ZR,0),I=o.inner||['#ecd9b6','','#7b5c39'];q.addColorStop(0,I[2]);q.addColorStop(1,I[0]);g.fillStyle=q;g.fill(holeP);edge(back,3,lite)}edge(front,4.2,lite)};
 K.whole=(s=1)=>{g.save();g.scale(s,s);eggImg();g.restore()};return K}
