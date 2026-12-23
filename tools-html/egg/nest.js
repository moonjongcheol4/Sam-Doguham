let STR=ramp(['#3c2a10','#6f5120','#a9823a','#d3af60','#f0d899']);
function straw(x,a,b,len,an,l,w,R){const c=STR(l);x.strokeStyle=rgb(c);x.lineWidth=w;const ex=a+Math.cos(an)*len,ey=b+Math.sin(an)*len,k=(R()-.5)*len*.28;
 x.beginPath();x.moveTo(a,b);x.quadraticCurveTo((a+ex)/2-Math.sin(an)*k,(b+ey)/2+Math.cos(an)*k,ex,ey);x.stroke();
 if(w>3.4&&l>.45){x.strokeStyle=rgb(STR(l+.3),.55);x.lineWidth=w*.28;x.stroke()}}
function makeNest(front){const S=RES,w=720,h=300,c=mk(w*S,h*S),x=c.getContext('2d'),R=rng(front?21:12);x.setTransform(S,0,0,S,w/2*S,150*S);x.lineCap='round';
 if(!front){const q=x.createRadialGradient(0,10,20,0,10,300);q.addColorStop(0,'#2a1c0a');q.addColorStop(.7,'#4b3514');q.addColorStop(1,'rgba(75,53,20,0)');x.save();x.scale(1,.3);x.fillStyle=q;x.beginPath();x.arc(0,30,300,0,TAU);x.fill();x.restore()}
 const N=front?900:1100;for(let i=0;i<N;i++){const d=i/N,a=front?R()*Math.PI:Math.PI+R()*Math.PI,rr=mix(.68,1.04,R()),px=Math.cos(a)*250*rr,py=Math.sin(a)*(front?62:56)*rr+(front?8:0);
  const lift=(R()-.4)*(front?26:34)*Math.pow(Math.abs(Math.sin(a)),.5),tan=Math.atan2(Math.cos(a)*62,-Math.sin(a)*250)+(R()-.5)*(R()<.12?1.7:.6),len=50+R()*95;
  const l=cl(.1+d*.62+(px/250)*.14+(R()-.5)*.28-(front?ss(20,75,py+lift)*.22:0));straw(x,px-Math.cos(tan)*len/2,py-lift-Math.sin(tan)*len/2,len,tan,l,2+R()*3.4,R)}
 return{c,w,h,ox:w/2,oy:150}}
function tinted(s,col){const c=mk(s.c.width,s.c.height),x=c.getContext('2d');x.drawImage(s.c,0,0);x.globalCompositeOperation='source-atop';x.fillStyle=col;x.fillRect(0,0,c.width,c.height);return{...s,c}}
