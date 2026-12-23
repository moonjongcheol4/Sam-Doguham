/* 다 자란 닭, 바다거북, 살타사우루스, 참개구리의 몸 만들기와 그리기 */

/* ---------- 닭 ---------- */
/* 깃털 한 장씩 겹쳐 덮기: 끝에서 앞쪽으로 */
function plume(o){const base=fluff({...o,fade:0,n:o.under||0,len:6,wid:2}),x=base.c.getContext('2d'),R=rng((o.seed||1)+50),S=RES,col=ramp(o.pal);x.setTransform(S,0,0,S,o.ox*S,o.oy*S);
 const hit=base.c.getContext('2d').getImageData(0,0,base.c.width,base.c.height).data,al=(X,Y)=>hit[((Y+o.oy)*S|0)*base.c.width*4+((X+o.ox)*S|0)*4+3]>120;
 const lum=(X,Y)=>{const p=((Y+o.oy)*S|0)*base.c.width*4+((X+o.ox)*S|0)*4;return(hit[p]*.4+hit[p+1]*.45+hit[p+2]*.15)/255},pk=o.pal.map(hex).map(c=>(c[0]*.4+c[1]*.45+c[2]*.15)/255);
 const inv=v=>{for(let i=1;i<pk.length;i++)if(v<pk[i])return(i-1+cl((v-pk[i-1])/(pk[i]-pk[i-1]||1)))/(pk.length-1);return 1};
 const pts=[];const st=o.gap;for(let Y=-o.oy;Y<o.h-o.oy;Y+=st*.8)for(let X=-o.ox;X<o.w-o.ox;X+=st){const a=X+(R()-.5)*st*.9,b=Y+(R()-.5)*st*.8;if(a>-o.ox+2&&a<o.w-o.ox-2&&b>-o.oy+2&&b<o.h-o.oy-2&&al(a,b))pts.push([a,b,inv(lum(a,b))])}
 const d=o.dir;pts.sort((p,q)=>(q[0]*d[0]+q[1]*d[1])-(p[0]*d[0]+p[1]*d[1]));
 for(const[X,Y,l]of pts){const a=o.flow(X,Y)+(R()-.5)*.25,L=(o.fl?o.fl(X,Y):o.len)*(.85+R()*.35),w=L*(o.fw||.42);x.save();x.translate(X,Y);x.rotate(a);const v=l+(R()-.5)*.1;const q=x.createLinearGradient(-L*.2,0,L,0);q.addColorStop(0,rgb(col(v-.12)));q.addColorStop(.65,rgb(col(v+.04)));q.addColorStop(1,rgb(col(v+.14)));x.fillStyle=q;x.beginPath();x.moveTo(-L*.3,0);x.bezierCurveTo(0,-w,L*.75,-w*.9,L,0);x.bezierCurveTo(L*.75,w*.9,0,w,-L*.3,0);x.fill();x.strokeStyle=rgb(col(v-.3),.45);x.lineWidth=1.2;x.stroke();x.strokeStyle=rgb(col(v+.22),.35);x.lineWidth=.9;x.beginPath();x.moveTo(-L*.1,0);x.lineTo(L*.85,0);x.stroke();x.restore()}
 if(o.fade){x.globalCompositeOperation='destination-in';const q=x.createLinearGradient(...o.fade);q.addColorStop(0,'#000');q.addColorStop(1,'rgba(0,0,0,0)');x.fillStyle=q;x.fillRect(-o.ox,-o.oy,o.w,o.h)}return base}
const HENPAL=[['#2f1206','#6b2c0e','#a34c1b','#c96f30','#e39a57','#f6c994'],['#6f6a62','#a39d92','#cfcac0','#e9e5dc','#f8f5ee','#ffffff'],['#08090d','#15171f','#262b36','#3c4654','#5d6c78','#9fb0b4']];
function makeHen(v){const p=HENPAL[v];return{v,
 body:plume({pal:p,w:470,h:360,ox:260,oy:180,seed:4,R:110,k:50,gap:17,len:34,fw:.45,flow:(x,y)=>Math.PI+.12-(y+20)*.0022-(x>90?.5:0),fl:(x,y)=>x<-60?46:x>90?24:34,dir:[-1,.15],inset:2,blobs:[[0,0,158,112,-.12],[86,-26,86,96,.2],[-120,-34,80,58,.45],[14,92,52,46]]}),
 tail:plume({pal:p,w:260,h:260,ox:220,oy:190,seed:9,R:60,k:26,gap:20,len:88,fw:.2,flow:(x,y)=>Math.PI+.72+(x+50)*.003-(y+30)*.004,dir:[-1,-1],inset:3,blobs:[[-44,-44,74,44,.8],[-6,0,60,46,.5]]}),
 wing:plume({pal:p.map((c,i)=>p[Math.max(0,i-(v===1?0:0))]),w:330,h:190,ox:215,oy:80,seed:12,R:50,k:20,gap:17,len:52,fw:.3,fl:(x,y)=>x<-40?88:x<30?50:30,flow:(x,y)=>Math.PI-.16+(y)*-.002,dir:[-1,.1],inset:3,fade:[40,6,92,-10],blobs:[[-12,4,98,52,-.12],[-90,14,62,30,-.12]]}),
 head:plume({pal:p.map((c,i)=>p[Math.min(5,i+(v===2?0:.0))]),w:250,h:320,ox:110,oy:250,seed:20,R:50,k:26,gap:9,len:26,fw:.24,fl:(x,y)=>y<-150?10:mix(20,38,ss(-150,10,y)),flow:(x,y)=>y<-160?Math.PI-.2:Math.PI*.6+.05,dir:[-.4,1],inset:2,fade:[20,-6,-6,56],blobs:[[52,-180,41,37,.05],[34,-120,40,74,.26],[14,-40,60,74,.3]]})}}
function henHead(open,shut){// 볏, 육수, 부리, 눈
 const red=(y0,y1)=>{const q=g.createLinearGradient(0,y0,20,y1);q.addColorStop(0,'#ea5a45');q.addColorStop(.5,'#c22d22');q.addColorStop(1,'#7f1613');return q};
 g.save();g.translate(52,-180);g.fillStyle=red(-74,-20);g.beginPath();g.moveTo(-26,-22);g.bezierCurveTo(-46,-36,-44,-54,-30,-48);g.bezierCurveTo(-28,-70,-12,-72,-9,-52);g.bezierCurveTo(-6,-78,14,-78,14,-53);g.bezierCurveTo(20,-70,33,-62,29,-46);g.bezierCurveTo(40,-50,44,-34,36,-20);g.bezierCurveTo(20,-32,-6,-36,-26,-22);g.fill();g.strokeStyle='rgba(255,190,170,.45)';g.lineWidth=2.4;g.beginPath();g.moveTo(-28,-40);g.quadraticCurveTo(0,-50,30,-34);g.stroke();
 g.fillStyle=red(-24,30);g.beginPath();g.ellipse(17,2,24,21,.1,0,TAU);g.fill();// 얼굴 맨살
 g.fillStyle='rgba(120,20,16,.35)';for(let i=0;i<26;i++){const a=i*2.4,r=Math.sqrt(i/26)*20;g.beginPath();g.arc(17+Math.cos(a)*r,2+Math.sin(a)*r,1.5,0,TAU);g.fill()}
 g.fillStyle='#e6d2c4';g.beginPath();g.ellipse(-11,14,8,11,.2,0,TAU);g.fill();
 g.save();g.translate(38,4);g.save();g.rotate(open*.3);g.fillStyle='#a8763a';g.beginPath();g.moveTo(-4,4);g.quadraticCurveTo(18,9,28,8);g.quadraticCurveTo(12,18,-4,14);g.fill();g.restore();const q=g.createLinearGradient(0,-12,4,10);q.addColorStop(0,'#f2d391');q.addColorStop(.55,'#d6a355');q.addColorStop(1,'#8e6028');g.fillStyle=q;g.beginPath();g.moveTo(-8,-13);g.quadraticCurveTo(22,-14,36,9);g.quadraticCurveTo(34,13,29,9);g.quadraticCurveTo(12,5,-8,7);g.fill();g.fillStyle='rgba(70,36,12,.7)';g.beginPath();g.ellipse(7,-5,4,1.6,.4,0,TAU);g.fill();g.restore();
 g.fillStyle=red(14,64);g.beginPath();g.moveTo(28,16);g.bezierCurveTo(46,18,52,60,34,62);g.bezierCurveTo(18,62,18,34,20,20);g.fill();g.strokeStyle='rgba(255,180,160,.35)';g.lineWidth=2.5;g.beginPath();g.moveTo(39,26);g.quadraticCurveTo(44,42,38,54);g.stroke();
 eyeball(15,-5,9,{iris:['#f0a63a','#c8651c','#6e2c0c'],pupil:[.52,.55],shut,lid:'#c98a78',soft:.25});g.restore()}
function henLeg(hx,hy,fx,fy,far){const c0=far?'#8a5a1e':'#c48a2c',c1=far?'#b07a2c':'#efc665',kx=fx-22,ky=fy-84;g.lineCap='round';g.lineJoin='round';const st=(c,w,...p)=>{g.strokeStyle=c;g.lineWidth=w;g.beginPath();g.moveTo(p[0],p[1]);for(let i=2;i<p.length;i+=2)g.lineTo(p[i],p[i+1]);g.stroke()};
 const toe=(dx,dy,w)=>{g.strokeStyle=c0;g.lineWidth=w;g.beginPath();g.moveTo(fx,fy-6);g.quadraticCurveTo(fx+dx*.5,fy-12+dy*.4,fx+dx,fy+dy);g.stroke();g.strokeStyle=c1;g.lineWidth=w*.35;g.beginPath();g.moveTo(fx+1,fy-9);g.quadraticCurveTo(fx+dx*.5+1,fy-15+dy*.4,fx+dx*.9,fy+dy-3);g.stroke();st('#6a5136',4,fx+dx,fy+dy,fx+dx*1.18,fy+dy+4)};
 toe(-30,2,8);toe(56,-8,10);st(c0,19,hx,hy,kx,ky);st(c0,14,kx,ky,fx,fy-7);toe(40,16,11);toe(68,4,11);st(c1,4,kx+4,ky,fx+3,fy-10);g.strokeStyle='rgba(90,54,10,.4)';g.lineWidth=1.5;for(let i=1;i<11;i++){const t=i/11,x=mix(kx,fx,t),y=mix(ky,fy-7,t);g.beginPath();g.moveTo(x-6,y+1);g.lineTo(x+6,y-3);g.stroke()}}
function hen(H,o){const{x,gy,s=1,br=0,hr=0,shut=0,open=0,rot=0}=o;g.save();g.translate(x,gy);g.scale(s,s);henLeg(34,-120,52,-10,true);henLeg(-6,-112,6,0,false);g.translate(0,-212);g.rotate(rot);
 g.save();g.translate(-128,-56);g.rotate(br*.012);put(H.tail);g.restore();g.save();g.scale(1+br*.008,1+br*.014);put(H.body);g.restore();
 g.save();g.translate(92,-34-br*1.5);g.rotate(hr);put(H.head);henHead(open,shut);g.restore();g.save();g.translate(-4,-14-br);g.globalAlpha*=.35;g.fillStyle='#120804';g.beginPath();g.ellipse(-46,44,110,26,-.12,0,TAU);g.fill();g.restore();g.save();g.translate(-4,-20-br);put(H.wing);g.restore();g.restore()}

/* ---------- 바다거북 ---------- */
const TPAL=[{sh:['#2c2a16','#6d6430','#b09a4e'],sk:'#7d8156',ln:'#ddd7a8',be:'#e9e0b4'},{sh:['#33200f','#7c4a20','#c58a3e'],sk:'#6f6650',ln:'#e2d3a6',be:'#efdfb0'},{sh:['#1a2420','#3f5a48','#7f9668'],sk:'#5d7264',ln:'#cfd8b4',be:'#dfe2be'}];
function makeTurtle(v,baby){const P=TPAL[v],c=P.sh.map(hex),sk=hex(baby?'#3f4448':P.sk),ln=hex(baby?'#b9bcb4':P.ln),be=hex(P.be),b0=hex('#23272b'),b1=hex('#474d50');
 const scute=(x,y)=>{// 등딱지 판: 큰 판 다섯 줄 + 둘레판
  const vv=(y+26)/50,tri=q=>Math.abs((q%1+1)%1-.5)*2,u=(x+6)/112,row=vv>.6?2:vv>-.3-.2*tri(u*2+.5)?1:0,w=[.95,mix(.74,1.04,cl((vv+.4)/1)),1][row],n=[4,4,12][row],t=(u/w*.5+.5)*n+[.5,.0,0][row]+(row===1?Math.sin(vv*2)*.08:0),f=Math.abs(t-Math.round(t))/n*224*w,h=Math.min(Math.abs(vv-.6)*50,row<2?Math.abs(vv+.3+.2*tri(u*2+.5))*46:99),id=Math.floor(t)+row*17,cx=(Math.floor(t)+.2)/n*2-1;return[Math.min(f,h),id,Math.atan2(vv+.55,u-cx*w)]};
 const skin=(x,y,sc=.12)=>{const[a,b]=worley(x*sc,y*sc);return cl((b-a)*2.6)};
 const skCol=(x,y)=>m3(ln,sk,ss(.12,.42,skin(x,y))).map(q=>q*(.9+fbm(x*.05,y*.05)*.2));
 const shell=hide({w:290,h:150,ox:145,oy:92,q:baby?1.4:2.4,k:14,gloss:.16,rough:22,blobs:[[16,-24,98,49,.02],[-46,-10,76,33,-.2],[0,3,118,19,-.02]],bump:(x,y)=>y>10?0:-3.2*(1-ss(0,3.4,scute(x,y)[0])),
  col:(x,y,f)=>{if(y>9)return m3(be,skCol(x,y),baby?.5:.15);const[d,id,an]=scute(x,y),r=hash(id,3),st=vn(an*7+r*20,Math.hypot(x,y)*.02+id)*.65+fbm(x*.05+id,y*.05)*.35,t=baby?m3(b0,b1,st):m3(m3(c[0],c[1],ss(.2,.55,st)),c[2],ss(.48,.75,st));return m3(baby?hex('#6b7070'):ln,t,ss(.5,2.4,d))}});
 const head=hide({w:130,h:90,ox:34,oy:48,q:baby?1.4:2.4,k:12,gloss:.18,fade:[14,0,-20,6],blobs:[[56,-8,30,24],[74,-3,20,17],[-6,6,20,44,-4,21]],bump:(x,y)=>x>84?0:-1.4*(1-skin(x,y,.085)),col:(x,y)=>{if(x>80&&y>-9)return m3(m3(be,hex('#8b7a4c'),.6),skCol(x,y),1-ss(80,90,x));return y>7?m3(be,skCol(x,y),.25):m3(ln,m3(sk,hex(baby?'#25292c':'#4d5134'),.35),ss(.08,.3,skin(x,y,.085)))}});
 const fl=(o)=>hide({...o,q:baby?1.4:2.4,k:16,gloss:.12,bump:(x,y)=>-1.2*(1-skin(x,y,.11)),col:(x,y,f)=>{const e=ss(-7,-1,f);return m3(m3(ln,m3(sk,hex(baby?'#1f2326':'#4a4e33'),.45),ss(.1,.36,skin(x,y,.11))),ln,e*.8)}});
 const o={shell,head,ff:fl({w:210,h:120,ox:30,oy:30,blobs:[[0,0,20,48,18,23],[48,18,23,110,42,16],[110,42,16,164,72,6]]}),rf:fl({w:120,h:80,ox:92,oy:24,blobs:[[0,0,17,-40,16,17],[-40,16,17,-76,34,9]]}),lid:baby?'#3a3f43':'#6c6f4a',baby};o.dk=new Map([o.ff,o.rf].map(q=>[q,tinted(q,'rgba(16,24,28,.42)')]));return o}
function turtle(M,o){const{x,y,s=1,rot=0,ph=0,amp=1,shut=0,hr=0,fly=0}=o;g.save();g.translate(x,y);g.rotate(rot);g.scale(s,s);const f=Math.sin(ph)*amp,f2=Math.sin(ph-1)*amp,B=o.B||(M.baby?1.18:1);
 const fin=(sp,X,Y,a,k,far)=>{g.save();g.translate(X,Y);g.rotate(a);g.scale(k,k*(far?.8:1));put(far?M.dk.get(sp):sp);g.restore()};
 fin(M.ff,72,8,mix(-.1,-.75,fly)+f*.5,.82*B,true);fin(M.rf,-84,8,.05+f2*.2,.85*B,true);
 g.save();g.translate(94,2);g.rotate(hr+f*.03);g.scale(B,B);put(M.head);eyeball(66,-12,M.baby?6.6:5.4,{shut,lid:M.lid,soft:.45,iris:['#3a2c1c','#17110b','#080504']});g.strokeStyle='rgba(30,22,10,.6)';g.lineWidth=1.6;g.beginPath();g.moveTo(93,2);g.quadraticCurveTo(80,8,62,5);g.stroke();g.restore();
 put(M.shell);fin(M.rf,-80,14,.25-f2*.3,B);fin(M.ff,60,12,mix(-.05,.62,fly)-f*.62*(fly?1.3:.55),1.02*B);g.restore()}

/* ---------- 살타사우루스 ---------- */
const DPAL=[['#6f6a4c','#3f3d2a','#c7b88a'],['#7b5a42','#46301f','#d3b48c'],['#58685f','#2e3a34','#bfc3a2']];
function makeSauro(v,baby){const[bk,st,be]=DPAL[v].map(hex);const K=baby?{rx:98,ry:66,q:1.6}:{rx:200,ry:122,q:1.5},b=baby?1:2;
 const sc=(x,y)=>{const[a,c]=worley(x*(baby?.13:.075),y*(baby?.13:.075));return cl((c-a)*2.2)};
 const bony=(x,y,on)=>{if(baby||!on)return 0;const[a]=worley(x*.021+3,y*.021);return 1-ss(.12,.24,a)};
 const paint=(belly,top)=>(x,y,f,ny)=>{const n=fbm(x*.016/b*2+v,y*.012),t=cl(ny*1.5-.12+belly(x,y)),band=ss(.5,.6,vn(x*.034/b*1.6+n*2,y*.006+4))*cl(-ny*1.4+.45);let c=m3(bk,st,band*.75);c=m3(c,be,ss(0,.8,t)*.85);const e=bony(x,y,top&&top(x,y));if(e)c=m3(c,be,e*.55);return c.map(q=>q*(.78+.22*sc(x,y))*(.88+n*.24))};
 const bmp=(x,y,on)=>1.5*sc(x,y)*(baby?.8:1.2)+9*bony(x,y,on);
 const G=.07;
 const torso=hide({w:K.rx*2+90,h:K.ry*2+90,ox:K.rx+45,oy:K.ry+45,q:K.q,k:40,gloss:G,blobs:[[0,0,K.rx,K.ry,-.06],[K.rx*.55,-K.ry*.05,K.rx*.42,K.ry*.86],[-K.rx*.6,-K.ry*.06,K.rx*.4,K.ry*.8]],bump:(x,y)=>bmp(x,y,y<-K.ry*.15),col:paint((x,y)=>y/K.ry*.7-.3,(x,y)=>y<-K.ry*.15)});
 let neck,hx,hy,tail,leg;
 if(baby){hx=112;hy=-104;neck=hide({w:260,h:230,ox:60,oy:180,q:K.q,k:16,gloss:G,fade:[2,-10,-34,16],bump:(x,y)=>bmp(x,y),col:paint((x,y)=>x>80?-.05:.12),blobs:[[-14,8,46,26,-34,33],[26,-34,33,66,-84,25],[66,-84,25,100,-106,24],[118,-106,34,25,.12],[146,-97,21,16,.1]]});
  tail=hide({w:250,h:120,ox:220,oy:50,q:K.q,k:14,gloss:G,bump:bmp,col:paint(()=>0),blobs:[[10,0,44,-50,14,28],[-50,14,28,-120,32,14],[-120,32,14,-200,30,3]]});
  leg=hide({w:90,h:140,ox:45,oy:40,q:K.q,k:12,gloss:G,fade:[0,0,0,-34],bump:bmp,col:paint(()=>-.1),blobs:[[0,-10,31,0,34,20],[0,34,20,2,78,16],[4,82,21,12]]})}
 else{hx=330;hy=-330;neck=hide({w:560,h:500,ox:110,oy:420,q:K.q,k:26,gloss:G,fade:[10,-20,-74,34],bump:(x,y)=>bmp(x,y),col:paint((x,y)=>x>280?0:.1),blobs:[[-40,20,92,60,-70,70],[60,-70,70,140,-180,50],[140,-180,50,220,-280,38],[220,-280,38,300,-330,31],[330,-332,44,32,.1],[368,-320,28,21,.12]]});
  tail=hide({w:560,h:250,ox:490,oy:90,q:K.q,k:20,gloss:G,bump:(x,y)=>bmp(x,y,y<0&&x>-240),col:paint(()=>0,(x,y)=>y<0&&x>-240),blobs:[[30,0,84,-110,26,54],[-110,26,54,-260,62,29],[-260,62,29,-460,70,4]]});
  leg=hide({w:180,h:310,ox:90,oy:80,q:K.q,k:22,gloss:G,fade:[0,20,0,-66],bump:bmp,col:paint(()=>-.1),blobs:[[0,-20,68,0,80,41],[0,80,41,4,176,33],[8,190,44,22]]})}
 return{baby,K,torso,neck,tail,leg,legD:tinted(leg,'rgba(24,20,16,.45)'),hx,hy,lid:rgb(m3(bk,st,.3))}}
function sauro(M,o){const{x,gy,s=1,br=0,hr=0,shut=0,open=0,rot=0,cr=0,tw=0,tuck=0,legs=1,step=0}=o,b=M.baby,K=M.K,L=b?92:206;g.save();g.translate(x,gy);g.scale(s,s);const cy=-(L+K.ry*.62)+cr;g.translate(0,cy);
 const leg=(X,Y,far,ph)=>{if(!legs)return;g.save();g.translate(X,Y);g.rotate(Math.sin(step+ph)*.18*(step?1:0));const sq=cl((L+K.ry*.62-cr-Y-(b?0:0))/(b?96:212),.35,1.2);g.scale(1,sq);put(far?M.legD:M.leg);
  const f=b?[82,20,6]:[196,42,13];g.fillStyle=far?'#8f8567':'#d8caa2';if(X<0)for(let i=0;i<3;i++){g.beginPath();g.ellipse((b?4:8)+f[1]*(.95-i*.55),f[0]+(b?6:10),f[2]*.62,f[2]*.8,0,0,TAU);g.fill()}g.restore()};
 g.rotate(rot);const hp=K.rx*.56,yy=K.ry*.42;
 leg(-hp+K.rx*.3,yy-(b?4:12),true,1.6);leg(hp+K.rx*.2,yy-(b?4:12),true,3.6);g.save();g.translate(-hp-K.rx*.16,-K.ry*.12);g.rotate(tw);g.scale(mix(1,.1,tuck),1);if(tuck<.98)put(M.tail);g.restore();
 g.save();g.scale(1+br*.008,1+br*.016);put(M.torso);g.restore();leg(-hp,yy,false,0);leg(hp,yy,false,2);
 g.save();g.translate(K.rx*(b?.72:.74),-K.ry*.28-br);g.rotate(hr);put(M.neck);const E=b?[124,-112,8.4]:[334,-343,8];eyeball(E[0],E[1],E[2],{shut,lid:M.lid,iris:['#c99a3c','#7a4c16','#2c1606'],pupil:[.5,.62],soft:.55});
 g.strokeStyle='rgba(30,18,8,.65)';g.lineCap='round';g.lineWidth=b?2:2.6;g.beginPath();if(b){g.moveTo(166,-93+open*3);g.quadraticCurveTo(146,-85+open*6,120,-92)}else{g.moveTo(395,-315+open*4);g.quadraticCurveTo(364,-303+open*8,326,-314)}g.stroke();g.fillStyle='rgba(30,18,8,.6)';g.beginPath();b?g.ellipse(154,-107,2.6,1.6,.5,0,TAU):g.ellipse(374,-334,4,2.4,.5,0,TAU);g.fill();g.restore();g.restore()}

/* ---------- 참개구리 ---------- */
const FPAL=[['#6f9a3a','#2b3416','#d9d58a'],['#8d7a45','#3b2c14','#e0cf92'],['#5f7f5c','#23302a','#d5dcae']];
function makeFrog(v){const[bk,sp,ln]=FPAL[v].map(hex),be=hex('#efead0');const wet={gloss:.26,rough:26,q:1.7};
 const spots=(x,y)=>ss(.3,.24,worley(x*.028+v*5,y*.034+2)[0]);
 const skin=(belly)=>(x,y,f,ny)=>{const n=fbm(x*.03,y*.03);let c=m3(bk,bk.map(q=>q*.72),n);c=m3(c,sp,spots(x,y)*(belly>1?.7:.9));return m3(c,be,ss(.0,.55,ny+(y+belly)*.009))};
 const body=hide({...wet,w:330,h:290,ox:160,oy:250,k:34,bump:(x,y)=>fbm(x*.13,y*.13)*1.1,blobs:[[-72,-62,66,54,-.3],[-6,-100,84,62,-.5],[66,-140,74,46,-.2],[104,-124,44,30,.05],[46,-78,54,46,-.3]],
  col:(x,y,f,ny)=>{const c=skin(88)(x,y,f,ny),t=-112-x*.62+(x>40?(x-40)*.45:0),d=Math.abs(y-t);// 옆 등선
   return y<-30&&x<62?m3(ln,c,ss(4,8.5,d)):c}});
 const thigh=hide({...wet,w:240,h:120,ox:120,oy:80,k:14,blobs:[[-26,-30,74,31,-.2]],bump:(x,y)=>fbm(x*.13,y*.13)*1,col:(x,y,f,ny)=>{const b=ss(.45,.55,vn(x*.045+3,1.5));return m3(m3(m3(bk,sp,b*.85),be,ss(.35,.9,ny)),bk,0)}});
 const shank=hide({...wet,w:240,h:90,ox:110,oy:50,k:12,blobs:[[-74,-4,17,50,-8,21],[50,-8,21,66,2,12]],bump:(x,y)=>fbm(x*.13,y*.13)*1,col:(x,y,f,ny)=>{const b=ss(.45,.55,vn(x*.05+9,.5));return m3(m3(bk,sp,b*.85),be,ss(.3,.9,ny))}});
 const arm=hide({...wet,w:130,h:130,ox:50,oy:30,k:14,fade:[4,8,-10,-26],blobs:[[0,0,27,-8,44,18],[-8,44,18,18,82,11]],bump:(x,y)=>fbm(x*.13,y*.13)*1,col:skin(-30)});
 const tad=hide({...wet,q:1.8,w:190,h:140,ox:95,oy:70,k:14,blobs:[[0,0,72,47],[34,2,42,38]],col:(x,y,f,ny)=>{const n=fbm(x*.05+4,y*.05),fl=ss(.74,.8,vn(x*.3,y*.3));let c=m3(hex('#4a4228'),hex('#221d12'),n);c=m3(c,hex('#c9a957'),fl*.7);return m3(c,hex('#b9ab84'),ss(.2,.95,ny)*.75)}});
 return{v,body,thigh,shank,arm,tad,bk,be,sp,lid:rgb(bk)}}
function toes(pts,x,y,c,w){g.lineCap='round';for(const[dx,dy]of pts){g.strokeStyle=c[1];g.lineWidth=w+2;g.beginPath();g.moveTo(x,y);g.quadraticCurveTo(x+dx*.5,y+dy-6,x+dx,y+dy);g.stroke();g.strokeStyle=c[0];g.lineWidth=w;g.stroke();g.fillStyle=c[0];g.beginPath();g.arc(x+dx,y+dy,w*.72,0,TAU);g.fill()}}
function frog(M,o){const{x,gy,s=1,br=0,shut=0,hr=0,tail=0,low=0}=o,c=[rgb(M.bk.map(q=>q*.95)),rgb(M.sp)];g.save();g.translate(x,gy);g.scale(s,s*(1-low*.12));
 if(tail>0){g.fillStyle=c[0];g.beginPath();g.moveTo(-110,-66);g.quadraticCurveTo(-110-90*tail,-40,-120-130*tail,-22);g.quadraticCurveTo(-120-40*tail,-16,-104,-26);g.fill()}
 toes([[58,2],[48,-7],[62,-3]],70,-8,[rgb(M.bk.map(q=>q*.7)),c[1]],6);// 먼 앞발
 // 먼 쪽 눈
 eyeball(113,-186,15,{iris:['#e3b94a','#9a6c1c','#3a2408'],pupil:[.7,.3],shut,lid:M.lid});
 g.save();g.scale(1+br*.006,1+br*.012);put(M.body);
 // 울음주머니 쪽 숨쉬기
 g.save();g.globalAlpha*=.5;g.fillStyle=rgb(M.be);g.beginPath();g.ellipse(104,-101+br*1.6,31,9+br*3.4,-.12,0,TAU);g.fill();g.restore();
 g.strokeStyle='rgba(30,30,12,.75)';g.lineWidth=3;g.lineCap='round';g.beginPath();g.moveTo(146,-132);g.quadraticCurveTo(112,-108,44,-124);g.stroke();
 g.fillStyle='rgba(60,48,20,.6)';g.beginPath();g.ellipse(32,-142,13,14,0,0,TAU);g.fill();g.strokeStyle='rgba(225,215,150,.5)';g.lineWidth=2;g.stroke();g.fillStyle='rgba(30,30,12,.8)';g.beginPath();g.ellipse(136,-150,3,2,.6,0,TAU);g.fill();
 {const q=g.createRadialGradient(80,-196,4,76,-180,31);q.addColorStop(0,rgb(M.bk.map(v=>v*1.25)));q.addColorStop(1,rgb(M.bk.map(v=>v*.62)));g.fillStyle=q;g.beginPath();g.ellipse(76,-178,30,27,-.1,0,TAU);g.fill()}
 eyeball(82,-181,20,{iris:['#f0cc5c','#b07f24','#4a2d0a'],pupil:[.72,.3],shut,lid:M.lid,soft:.35});g.restore();
 // 접은 뒷다리
 g.save();g.translate(-26,-6);toes([[104,4],[116,-3],[92,8],[78,9]],-18,-4,c,7);put(M.shank);g.restore();g.save();g.translate(-24,-16);put(M.thigh);g.restore();
 g.save();g.translate(50,-92);put(M.arm);g.restore();toes([[30,3],[38,-4],[22,7],[-14,6]],70,-10,c,7.5);g.restore()}
/* 올챙이: 다리와 꼬리 길이를 따로 조절 */
function tadpole(M,o){const{x,y,s=1,rot=0,ph=0,hl=0,fl=0,tail=1,shut=0,flip=1,munch=0}=o;g.save();g.translate(x,y);g.rotate(rot);g.scale(s*flip,s);
 const N=16,L=190*tail,A=[],T=[],U=[];for(let i=0;i<=N;i++){const t=i/N,X=-46-t*L,w=Math.sin(ph-t*4.2)*t*26;A.push([X,w]);T.push(w-(1-t)*17-4*(1-t));U.push(mix(20,1,t)+Math.sin(t*Math.PI)*24)}
 if(tail>.03){const q=g.createLinearGradient(0,-40,0,40);q.addColorStop(0,'rgba(150,132,86,.75)');q.addColorStop(.5,'rgba(110,94,56,.6)');q.addColorStop(1,'rgba(158,142,98,.75)');g.fillStyle=q;g.beginPath();A.forEach((p,i)=>i?g.lineTo(p[0],p[1]-U[i]):g.moveTo(p[0],p[1]-U[i]));A.slice().reverse().forEach((p,i)=>g.lineTo(p[0],p[1]+U[N-i]));g.fill();g.fillStyle='rgba(50,40,20,.35)';for(let i=1;i<N*2;i++){const t=i/(N*2),k=Math.min(N,t*N|0);g.beginPath();g.arc(A[k][0]-(i%2)*5,A[k][1]+(hash(i,2)-.5)*U[k]*1.7,1.6+hash(i,4)*2.4,0,TAU);g.fill()}
 g.fillStyle='#4c4128';g.beginPath();A.forEach((p,i)=>{const w=mix(17,1.5,i/N);i?g.lineTo(p[0],p[1]-w):g.moveTo(p[0]+20,p[1]-w)});A.slice().reverse().forEach((p,i)=>g.lineTo(p[0]+(i===N?20:0),p[1]+mix(17,1.5,1-i/N)));g.fill()}
 const c=[rgb(M.bk.map(q=>q*.7)),'#2a2414'],lim=(X,Y,k,a)=>{if(k<=.02)return;g.save();g.translate(X,Y);g.scale(k,k);g.rotate(a);g.lineCap='round';g.lineJoin='round';for(const[cc,w]of[[c[1],17],[c[0],14]]){g.strokeStyle=cc;g.lineWidth=w;g.beginPath();g.moveTo(0,0);g.lineTo(-34,24);g.lineTo(4,46);g.stroke()}toes([[26,8],[18,16],[4,18]],4,46,c,5);g.restore()};
 lim(-46,22,hl,Math.sin(ph*.7)*.12);put(M.tad);lim(18,34,fl*.75,-.5);
 eyeball(42,-16,9,{iris:['#d9b45a','#7a5a24','#2c1c0a'],pupil:[.6,.6],shut,lid:'#3a3220',soft:.3});g.strokeStyle='rgba(20,14,6,.7)';g.lineWidth=2.4;g.lineCap='round';g.beginPath();g.arc(70,12,5+munch*3,-.6,1.6);g.stroke();g.restore()}
