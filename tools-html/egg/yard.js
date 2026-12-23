function paintYard(x,w,h,hy,R){
 // 먼 풍경: 흐린 하늘과 숲, 울타리
 const f=mk(w/3,h/3),y=f.getContext('2d');y.scale(1/3,1/3);let q=y.createLinearGradient(0,0,0,hy);q.addColorStop(0,'#cfdcc4');q.addColorStop(.55,'#ecebc8');q.addColorStop(1,'#d9d796');y.fillStyle=q;y.fillRect(0,0,w,h);
 q=y.createRadialGradient(w*.86,hy*.12,0,w*.86,hy*.12,w*.55);q.addColorStop(0,'rgba(255,248,214,1)');q.addColorStop(1,'rgba(255,240,180,0)');y.fillStyle=q;y.fillRect(0,0,w,h);
 const wood=(b,ht,cols,n,r)=>{for(let i=0;i<n;i++){const a=R(),px=R()*w*1.1-w*.05,py=b-Math.pow(a,.8)*ht*(.72+.28*Math.sin(px/w*9+ht));y.fillStyle=cols[R()*cols.length|0];y.globalAlpha=.55;y.beginPath();y.ellipse(px,py,r*(.5+R()),r*(.35+R()*.6),R(),0,TAU);y.fill()}y.globalAlpha=1};
 wood(hy,250*SC,['#a9b98b','#b9c497','#97ab7e','#c9cf9f'],520,46*SC);wood(hy+10*SC,135*SC,['#7d9455','#8fa35c','#6b8449','#a7b468','#5e7741'],620,34*SC);
 q=y.createLinearGradient(0,hy-12*SC,0,h);q.addColorStop(0,'#a3ad57');q.addColorStop(.25,'#8f9a4c');q.addColorStop(1,'#5f6630');y.fillStyle=q;y.fillRect(0,hy,w,h);
 let b=soft(f,3);x.imageSmoothingQuality='high';x.drawImage(b,0,0,w,h);
 const m=mk(w/2,h/2),z=m.getContext('2d');z.scale(.5,.5);const fy=hy+14*SC,pw=26*SC;for(let px=OX+800*SC-9*210*SC;px<w+200;px+=210*SC){q=z.createLinearGradient(px,0,px+pw,0);q.addColorStop(0,'#6d5a3a');q.addColorStop(1,'#b59c6d');z.fillStyle=q;z.fillRect(px,fy-118*SC,pw,140*SC)}
 for(const k of[92,46]){q=z.createLinearGradient(0,fy-k*SC,0,fy-(k-20)*SC);q.addColorStop(0,'#c2aa7c');q.addColorStop(1,'#77623f');z.fillStyle=q;z.fillRect(0,fy-k*SC,w,20*SC)}
 b=soft(m,2);x.globalAlpha=.8;x.drawImage(b,0,0,w,h);x.globalAlpha=1;
 // 마당: 멀수록 흐리고 가까울수록 또렷한 풀과 짚
 x.lineCap='round';const gc=ramp(['#3d4a1f','#5f6e2c','#84913f','#aeb35a','#d3cf82']);const n=Math.min(9000,w*h/170);
 for(let i=0;i<n;i++){const t=Math.pow(i/n,.8),py=mix(hy-4*SC,h+20*SC,t),px=R()*w,sz=mix(5,34,t)*SC;x.strokeStyle=rgb(gc(.34+R()*.5-t*.12+(px/w-.5)*.16),mix(.25,.7,t));x.lineWidth=mix(.8,3.2,t)*SC;x.beginPath();x.moveTo(px,py);x.quadraticCurveTo(px+(R()-.5)*sz*.3,py-sz*.6,px+(R()-.5)*sz,py-sz*(.6+R()*.5));x.stroke()}
 // 둥지 앞의 다져진 흙과 흩어진 짚
 x.save();x.translate(OX+850*SC,OY+762*SC);x.scale(1,.2);q=x.createRadialGradient(0,0,0,0,0,560*SC);q.addColorStop(0,'rgba(150,118,66,.95)');q.addColorStop(.55,'rgba(138,110,60,.7)');q.addColorStop(1,'rgba(120,105,55,0)');x.fillStyle=q;x.beginPath();x.arc(0,0,560*SC,0,TAU);x.fill();x.restore();
 x.save();x.translate(OX,OY);x.scale(SC,SC);for(let i=0;i<420;i++){const a=R()*TAU,r=Math.sqrt(R());straw(x,850+Math.cos(a)*r*560,765+Math.sin(a)*r*98,18+R()*62,(R()-.5)*1.3,.3+R()*.55,1.5+R()*2.4,R)}
 for(let i=0;i<260;i++){const a=R()*TAU,r=Math.sqrt(R());x.fillStyle=`rgba(${70+R()*40},${50+R()*30},20,.45)`;x.beginPath();x.ellipse(850+Math.cos(a)*r*480,768+Math.sin(a)*r*84,1.5+R()*4,1+R()*2,0,0,TAU);x.fill()}
 x.restore();
 }
