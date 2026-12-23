const NECK=[44,-42],HEAD=[80,-134],HIP=[-10,42];
const WET=['#2f1c0c','#573614','#86592a','#ad7d3f','#d2a767','#ecd2a0'];
function makeChick(wet,DRY){const p=wet?WET:DRY,t=wet?.86:1,q={pal:p,len:wet?25:17,wid:wet?1.5:1.7,con:wet?.42:.2,curl:wet?2.4:1.5,lump:wet?.4:.2,inset:wet?2:5};
 const s=v=>v*t;
 const body=fluff({...q,w:340,h:300,ox:180,oy:150,seed:3,R:s(92),k:34,n:wet?5200:11000,flow:(x,y)=>Math.PI-.35-(y+20)*.0042+(x>40?-.55:0),dir:[-1,.35],
  blobs:[[-4,6,s(116),s(92),-.1],[52,-18,s(70),s(76)],[4,-56,s(58),s(46),-.5],[-88,-26,s(46),s(34),.5],[6,72,s(46),s(34)]]});
 const head=fluff({...q,len:q.len*.72,w:240,h:260,ox:110,oy:170,fade:[4,-22,-10,34],seed:8,R:s(62),k:30,n:wet?3600:7600,flow:(x,y)=>Math.atan2(y+82,x-86)*.0+(y<-40?Math.PI-.15+(x-40)*-.004:Math.PI*.62),dir:[-.7,.8],
  blobs:[[34,-76,s(64),s(60),-.1],[12,-30,s(48),s(58),.45],[2,4,s(50),s(48)]]});
 const wing=fluff({...q,len:q.len*1.15,w:180,h:130,ox:120,oy:56,fade:[10,4,52,-6],seed:15,R:s(34),k:14,n:wet?1500:2700,flow:(x,y)=>Math.PI-.3,dir:[-1,.2],pal:[p[0],p[1],p[2],p[3],p[4],p[4]],blobs:[[-14,4,s(58),s(34),-.18],[-62,14,s(30),s(14),-.25]]});
 return{body,head,wing}}
/* 부리: 윗부리 끝의 흰 점이 난치(알을 깨는 돌기) */
function beak(x,open){x.save();x.translate(88,-70);
 x.save();x.rotate(open*.36);let q=x.createLinearGradient(0,4,0,17);q.addColorStop(0,'#c98a52');q.addColorStop(1,'#8d5328');x.fillStyle=q;x.beginPath();x.moveTo(-10,4);x.quadraticCurveTo(18,9,31,7);x.quadraticCurveTo(16,20,-10,17);x.fill();x.restore();
 if(open>.05){x.fillStyle='#7c2c22';x.beginPath();x.moveTo(-4,5);x.lineTo(24,6);x.lineTo(20,7+open*9);x.lineTo(-4,8);x.fill()}
 x.save();x.rotate(-open*.12);q=x.createLinearGradient(0,-15,4,9);q.addColorStop(0,'#f3c794');q.addColorStop(.5,'#dd9f63');q.addColorStop(1,'#a8683a');x.fillStyle=q;x.beginPath();x.moveTo(-12,-15);x.quadraticCurveTo(16,-15,37,7);x.quadraticCurveTo(36,11,31,8);x.quadraticCurveTo(10,5,-12,8);x.closePath();x.fill();
 x.fillStyle='rgba(84,42,18,.75)';x.beginPath();x.ellipse(8,-6,4,1.7,.35,0,TAU);x.fill();x.fillStyle='#fffaf0';x.beginPath();x.ellipse(29,-1.5,3.6,2.4,.75,0,TAU);x.fill();x.restore();x.restore()}
function eye(x,shut,wet){x.save();x.translate(57,-86);let q=x.createRadialGradient(0,0,8,0,0,21);q.addColorStop(0,wet?'rgba(40,20,8,.75)':'rgba(120,72,18,.6)');q.addColorStop(1,'rgba(120,72,18,0)');x.fillStyle=q;x.beginPath();x.arc(0,0,21,0,TAU);x.fill();
 x.beginPath();x.ellipse(0,0,12.4,11.6,0,0,TAU);x.save();x.clip();q=x.createRadialGradient(-3,5,1,0,0,13);q.addColorStop(0,'#5a3418');q.addColorStop(.5,'#24140a');q.addColorStop(1,'#0a0604');x.fillStyle=q;x.fillRect(-14,-14,28,28);
 x.fillStyle='rgba(255,255,255,.95)';x.beginPath();x.ellipse(4.4,-4.6,3.1,2.6,.4,0,TAU);x.fill();x.fillStyle='rgba(170,205,235,.35)';x.beginPath();x.ellipse(-3,5.4,5,2.2,-.3,0,TAU);x.fill();
 if(shut>0){x.fillStyle=wet?'#b58a5c':'#e2b069';x.fillRect(-14,13-26*shut,28,30);x.fillStyle=wet?'#94683f':'#c98f45';x.fillRect(-14,-13,28,7*shut);x.strokeStyle='rgba(70,36,10,.85)';x.lineWidth=2;x.beginPath();x.moveTo(-13,13-24*shut);x.quadraticCurveTo(0,16-24*shut,13,13-24*shut);x.stroke()}
 x.restore();x.strokeStyle=wet?'#3d2410':'#8a5a1c';x.lineWidth=1.8;x.beginPath();x.ellipse(0,0,12.6,11.8,0,0,TAU);x.stroke();x.restore()}
function leg(hx,hy,fx,fy,cr,far){const kx=fx-16-cr*.55,ky=fy-52+cr*.75;g.lineCap='round';g.lineJoin='round';
 const c0=far?'#8f5226':'#c67b3e',c1=far?'#a9693a':'#eab077';
 g.strokeStyle=c0;g.lineWidth=17;g.beginPath();g.moveTo(hx,hy);g.lineTo(kx,ky);g.stroke();
 const toe=(dx,dy,w)=>{g.strokeStyle=c0;g.lineWidth=w;g.beginPath();g.moveTo(fx,fy-5);g.quadraticCurveTo(fx+dx*.5,fy-8+dy*.4,fx+dx,fy+dy);g.stroke();g.strokeStyle=c1;g.lineWidth=w*.35;g.beginPath();g.moveTo(fx+1,fy-7);g.quadraticCurveTo(fx+dx*.5+1,fy-10+dy*.4,fx+dx*.9,fy+dy-2);g.stroke();g.strokeStyle='#5b3114';g.lineWidth=3;g.beginPath();g.moveTo(fx+dx,fy+dy);g.lineTo(fx+dx*1.16,fy+dy+3);g.stroke()};
 toe(-20,2,7);toe(40,-6,8);g.strokeStyle=c0;g.lineWidth=12;g.beginPath();g.moveTo(kx,ky);g.lineTo(fx,fy-5);g.stroke();toe(28,13,8.5);toe(48,4,9);
 g.strokeStyle=c1;g.lineWidth=3.6;g.beginPath();g.moveTo(kx+3,ky);g.lineTo(fx+3,fy-8);g.stroke();
 g.strokeStyle='rgba(90,44,16,.35)';g.lineWidth=1.3;for(let i=1;i<7;i++){const t=i/7,x=mix(kx,fx,t),y=mix(ky,fy-5,t);g.beginPath();g.moveTo(x-5,y+1);g.lineTo(x+5,y-2);g.stroke()}}
/* 병아리 한 마리: 부품을 관절로 이어 움직인다 */
let chD,chW;
function chick(o){const{x,gy,s=1,rot=0,hr=0,cr=0,wet=0,br=0,shut=0,open=0,wing=0,legs=true,puff=0}=o;
 g.save();g.translate(x,gy);g.scale(s,s);const cy=-150+cr;
 if(legs){leg(18,cy+88,40,-8,cr,true);leg(-14,cy+90,-6,0,cr,false)}
 g.translate(0,cy);g.translate(HIP[0],HIP[1]);g.rotate(rot);g.translate(-HIP[0],-HIP[1]);
 const part=(n,f)=>{if(wet>0)f(chW[n]);if(wet<1){g.save();g.globalAlpha*=1-wet;f(chD[n]);g.restore()}};
 g.save();g.scale(1+br*.012+puff*.05,1+br*.022+puff*.05);part('body',p=>put(p));g.restore();
 g.save();g.translate(NECK[0],NECK[1]-br*1.6);g.rotate(hr);g.scale(1.07,1.07);beak(g,open);part('head',p=>put(p));eye(g,shut,wet>.5);g.restore();
 g.save();g.translate(4,-6-br*1.5);g.rotate(wing+.02*br);
 g.globalAlpha=.3;g.fillStyle='#6b420f';g.beginPath();g.ellipse(-18,20,58,26,-.15,0,TAU);g.fill();g.globalAlpha=1;part('wing',p=>put(p));g.restore();g.restore()}
const BEAK=[134,-66]; // 목을 기준으로 한 부리 끝
function tip(o){const r=(v,a)=>[v[0]*Math.cos(a)-v[1]*Math.sin(a),v[0]*Math.sin(a)+v[1]*Math.cos(a)];const b=r(BEAK,o.hr),q=r([NECK[0]-HIP[0]+b[0],NECK[1]-HIP[1]+b[1]],o.rot);return[o.x+HIP[0]+q[0],o.gy-150+o.cr+HIP[1]+q[1]]}

