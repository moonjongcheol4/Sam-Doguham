/* 화면과 규칙 */
{
const $=i=>document.getElementById(i),el=(t,p={},...k)=>{const e=document.createElement(t);for(const a in p)a in e?e[a]=p[a]:e.setAttribute(a,p[a]);e.append(...k);return e};
cv=$('c');g=cv.getContext('2d');
const RARE=['흔함','희귀','전설'],IDS=['hen','frog','turtle','sauro'],TOTAL=IDS.length*3;
const CAND=['과학 시범 실험 보기','야외 생물 관찰','과학 퀴즈 대항전','선생님께 질문 10분','우리 반 동물 이름 짓기','시험 전 자습 때 노래 듣기','시험 후 과학 영상 보고 감상 1~2줄 쓰기'];
const uid=()=>Date.now().toString(36)+Math.random().toString(36).slice(2,7);
const freshCfg=()=>({N:3,rewards:[{id:'r4',n:2,text:'우리 반 동물 이름 짓기'},{id:'r1',n:3,text:'시험 전 자습 때 노래 듣기'},{id:'r5',n:5,text:'선생님께 질문 10분'},{id:'r6',n:7,text:'과학 퀴즈 대항전'},{id:'r3',n:10,text:'시험 후 과학 영상 보고 감상 1~2줄 쓰기'}],at:0});
const today=()=>{const d=new Date;return`${d.getFullYear()}.${d.getMonth()+1}.${d.getDate()}`};
const ga=w=>{const c=w.charCodeAt(w.length-1)-0xAC00;return w+(c>=0&&c%28?'이':'가')};
Store.load();if(!Store.cfg||!Store.cfg.at)Store.cfg=freshCfg();
const cfg=()=>Store.cfg,C=()=>{const c=Store.cls[Store.cur];return c&&!c.gone?c:null};

/* ---------- 알 고르기: 등급에 따라, 못 만난 동물은 더 잘 나오게 ---------- */
function pick(c){const w=[],last=c.book[c.book.length-1];for(const s of IDS)for(let v=0;v<3;v++){let x=[5,2.6,1.2][SP[s].rare];if(!c.book.some(b=>b.sp===s))x*=2.5;if(!c.book.some(b=>b.sp===s&&b.v===v))x*=3;if(last&&last.sp===s)x*=.12;w.push([s,v,x])}
 let r=Math.random()*w.reduce((a,b)=>a+b[2],0);for(const[s,v,x]of w)if((r-=x)<=0)return{sp:s,v,n:0,lv:0,done:false};return{sp:'hen',v:0,n:0,lv:0,done:false}}
const phase=(n,N,done)=>done?5:n<=0?0:N===3?(n===1?2:3):n===1?1:n===2?2:n===3?3:4;
const steps=N=>N===3?['첫 금','부화','도감']:['빛','첫 금','부화',...Array(N-4).fill('먹이'),'도감'];

/* ---------- 장면 ---------- */
const V={T:99,t:0,cold:0,hid:0,rain:0,warm:99,ph:0,two:false,key:'',A:null,jolt:9,load:0},CACHE=new Map();
function art(s,v){const k=s+v;if(CACHE.has(k)){const a=CACHE.get(k);CACHE.delete(k);CACHE.set(k,a);return a}const a=SP[s].build(v);CACHE.set(k,a);if(CACHE.size>4)CACHE.delete(CACHE.keys().next().value);return a}
const DEMO={sp:'hen',v:0,n:0,lv:0,done:false};
function sync(settled=true){const c=C(),q=c?c.cur:DEMO,k=q.sp+q.v;V.ph=phase(q.n,cfg().N,q.done);V.two=false;if(settled){V.T=99;V.warm=99;V.cold=[0,.5,.78,1][q.lv];V.hid=q.lv>2?1:0;V.rain=q.lv>1?1:0}
 if(V.key!==k){V.key=k;V.A=null;V.load++;const id=V.load;setTimeout(()=>{if(V.load===id){V.A=art(q.sp,q.v);getBg(V.A.hab)}},30)}}
function size(){const r=$('stage').getBoundingClientRect();if(r.width<2||r.height<2)return;const d=Math.min(devicePixelRatio||1,2,2200/r.width);cv.width=r.width*d;cv.height=r.height*d;const w=cv.width,h=cv.height,L=w/h>1.2;SC=Math.min(w/790,h/880);OX=w/2-(L?830:805)*SC;OY=h-(L?878:985)*SC;resetBg()}
const GO=q=>GROW_T[q.sp],RUN=q=>runTime(q.sp,V.ph,V.two),busy=q=>V.ph>0&&V.T<RUN(q);
function frame(){const c=C(),q=c?c.cur:DEMO;if(!V.A)return;let ph=V.ph,T=V.T;if(V.two){if(T<LIGHT)ph=1;else T-=LIGHT}const RT=T;T=V.two&&ph===1?lerpT([[0,0],[1.5,3.2],[LIGHT,7.5]],T):sceneT(q.sp,ph,T,V.A);
 SP[q.sp].scene(V.A,{ph,T,mk:!busy(q),t:V.t,k:V.cold,hid:ss(0,1,V.hid),warm:bump(V.warm,0,.7,1.8,3.4)*.55});g.setTransform(1,0,0,1,0,0);const w=cv.width,h=cv.height,k=V.cold;
 if(V.rain>.01){g.save();g.strokeStyle=`rgba(216,232,240,${.42*V.rain})`;g.lineWidth=2.1*SC;g.beginPath();for(let i=0;i<150;i++){const sp=1.5+hash(i,1),y=((V.t*sp+hash(i,2)*3)%1.15)*h,x=((hash(i,3)*1.25-y/h*.16)*w),l=(26+hash(i,4)*30)*SC;g.moveTo(x,y);g.lineTo(x-l*.2,y+l)}g.stroke();g.restore()}
 if(k>0){g.save();g.globalCompositeOperation='multiply';g.fillStyle=rgb([mix(255,86,k),mix(255,110,k),mix(255,150,k)]);g.fillRect(0,0,w,h);g.restore();g.globalAlpha=k*.62;g.drawImage(VIG,0,0,w,h);g.globalAlpha=1}
 $('say').classList.toggle('dark',ph===1&&T>.9&&T<6.6||k>.4||V.ph===5&&q.sp==='turtle'&&RT>2.7)}
let pt=0,manual=false;function tick(dt){const c=C(),q=c?c.cur:DEMO;V.t+=dt;V.T+=dt;V.warm+=dt;const to=(a,b,r)=>{const x=a+(b-a)*(1-Math.exp(-dt*r));return Math.abs(x-b)<.004?b:x};V.cold=to(V.cold,[0,.5,.78,1][q.lv],2);V.rain=to(V.rain,q.lv>1?1:0,2);const h=q.lv>2?1:0;V.hid=cl(V.hid+Math.sign(h-V.hid)*dt/1.5);if(h===0&&V.hid<.001)V.hid=0;if(c&&q.done&&!V.shown&&V.T>GO(q)){V.shown=true;ui()}const b=!!c&&(busy(q)||V.warm<2.2);if(b!==V.busy){V.busy=b;ui()}const li=$('prog').children[q.n-1];if(li)li.style.setProperty('--p',V.ph>0&&V.T<RUN(q)?Math.min(1,V.T/RUN(q)).toFixed(3):1)}
function loop(n){const dt=Math.min(.05,(n-pt)/1000||0);pt=n;if(!manual&&!document.hidden){tick(dt);frame()}requestAnimationFrame(loop)}

/* ---------- 글과 단추 ---------- */
let noteT=0;function note(t,s=4200){const n=$('note');clearTimeout(noteT);n.textContent=t;n.hidden=!t;if(t)noteT=setTimeout(()=>n.hidden=true,s)}
function words(c){if(!c)return['우리 반 알을 키워 볼까요?','오른쪽 위에서 학급을 먼저 추가해 주세요'];const q=c.cur,S=SP[q.sp],ph=phase(q.n,cfg().N,q.done),egg=ph<3;
 if(q.lv===1)return[egg?'알이 식고 있어요':ga(S.young)+' 움츠러들었어요','다음 칭찬에 따뜻해지면서 함께 자라요'];
 if(q.lv===2)return[egg?'비바람에 알이 차가워졌어요':ga(S.young)+' 비를 맞고 떨고 있어요','칭찬 1번으로 회복하면 다시 자랄 수 있어요'];
 if(q.lv===3)return[egg?(q.sp==='frog'?'알이 물풀 사이로 가라앉았어요':'알이 둥지 깊이 파묻혔어요'):ga(S.young)+' 숨어 버렸어요','칭찬 2번으로 회복해요. 자란 만큼은 그대로 남아요'];
 if(ph===0)return['어떤 동물이 나올까요?',S.hint[q.v]];if(busy(q)){if(ph===3)return[q.sp==='frog'?'젤리 막을 빠져나오고 있어요':'껍데기를 깨고 나오고 있어요','누가 나올지 잘 지켜봐요'];if(ph===5)return[ga(S.young)+' 자라고 있어요',S.say.feed]}if(ph===1)return['알 속 그림자가 움직여요',S.say.light];if(ph===2)return[q.sp==='frog'?'알 속에서 꿈틀거려요':q.sp==='turtle'?'껍데기가 찢어지기 시작했어요':'첫 금이 갔어요',S.say.crack];
 if(ph===3)return[ga(S.young)+' 태어났어요',S.say.hatch];if(ph===4)return[ga(S.young)+' 쑥쑥 자라요',S.say.feed];
 return V.shown||V.T>GO(q)?[S.vars[q.v]+' 도감 등록!',S.say.grow]:['무럭무럭 자라고 있어요',S.say.feed]}
function ui(){const c=C(),q=c&&c.cur,ok=Store.ready&&!!c,[a,b]=words(c);if($('t1').textContent!==a)$('t1').textContent=a;if($('t2').textContent!==b)$('t2').textContent=b;
 $('cls').textContent=c?c.name:'학급 추가';$('praise').textContent=q&&q.done?'새 알 맞이하기':'칭찬';$('praise').disabled=!ok||q.done&&!(V.shown||V.T>GO(q));$('warn').disabled=!ok||q.done;$('undo').disabled=!ok||!c.hist.length;$('dex').disabled=!c;$('dexn').textContent=c?c.book.length:0;
 chip(c);goal(c);const L=steps(cfg().N),n=q?q.n:0;const p=$('prog');if(p.children.length!==L.length||p.dataset.k!==L.join())p.replaceChildren(...L.map(x=>el('li',{textContent:x})));p.dataset.k=L.join();[...p.children].forEach((x,i)=>{x.className=i<n?'on':'';if(i!==n-1)x.style.removeProperty('--p')});
 const s=Store;$('sync').textContent=s.inside?(s.err?'한결과 연결이 끊겼어요. 한결을 켜고 알깨기를 다시 열면 이어서 저장돼요.':'이 컴퓨터의 한결 폴더에 저장돼요. 인터넷으로 나가지 않아요. 다른 컴퓨터로 옮길 때는 백업 파일을 저장해서 그 컴퓨터에서 불러오세요.'):!s.ready?'온라인 기록을 확인하고 있어요.':s.online&&!s.err?'온라인에 저장되고 있어요. 다른 컴퓨터에서 같은 링크를 열어도 이어져요.':s.online?'지금은 온라인 저장이 안 돼서 이 컴퓨터에만 저장하고 있어요. 연결되면 자동으로 올라가요.':'이 컴퓨터에만 저장하고 있어요. 클로드에 로그인한 상태로 링크를 열면 온라인에 저장돼요.'}

/* 지금 움직이는 중인지, 칭찬을 기다리는 중인지 */
function chip(c){const k=$('chip');k.hidden=!c;if(!c)return;const q=c.cur,run=busy(q),w=V.warm<2.2;k.className=run||w?'run':q.done?'new':'';
 $('chipt').textContent=run?(V.two?'알이 깨어나는 중':['','빛을 비추는 중','금이 가는 중','태어나는 중','먹이 먹는 중','자라는 중'][V.ph]):w?'따뜻해지는 중':q.done?'새 알을 맞이할 수 있어요':'칭찬을 기다리는 중'}
/* 지금 받을 보상과 다음 보상 */
function plan(c){const n=c.book.length,R=cfg().rewards.filter(r=>r.text).sort((a,b)=>a.n-b.n),nx=R.find(r=>r.n>n);return{n,R,due:R.filter(r=>r.n<=n&&!c.used[r.id]),hit:R.filter(r=>r.n===n),next:nx?R.filter(r=>r.n===nx.n):[],to:nx?nx.n:0}}
const names=l=>l.map(r=>r.text).join(', ');
function nextRow(P){if(!P.next.length)return P.R.length?el('p',{className:'nx',textContent:'보상을 모두 열었어요'}):null;const dots=el('span',{className:'dots','aria-hidden':'true'});if(P.to<=14)for(let i=0;i<P.to;i++)dots.append(el('i',{className:i<P.n?'on':''}));return el('p',{className:'nx'},el('b',{textContent:`다음 보상 ${P.to}마리`}),el('span',{className:'tx',textContent:names(P.next)}),dots,el('em',{textContent:`${P.to-P.n}마리 남았어요`}))}
function goal(c){const G=$('goal');if(!c){G.hidden=true;return}const P=plan(c),fresh=c.cur.done&&(V.shown||V.T>GO(c.cur)),big=fresh&&P.hit.length,due=big?P.hit:P.due,run=busy(c.cur)&&!c.cur.done;
 const wait=c.cur.done&&!fresh;if(wait){P.due=P.due.filter(r=>r.n<P.n);const m=P.n-1;P.n=m;const nx=P.R.find(r=>r.n>m);P.next=nx?P.R.filter(r=>r.n===nx.n):[];P.to=nx?nx.n:0}
 const D=big?P.hit:P.due,key=JSON.stringify([D,P.next,P.n,big,run]);if(G.dataset.k===key)return;G.dataset.k=key;G.hidden=!P.R.length;G.className=big?'big':'';
 const k=[];if(D.length)k.push(el('p',{className:'now'},el('b',{textContent:big?`도감 ${P.n}마리 달성! 지금 받는 보상`:'지금 받을 수 있는 보상'}),el('strong',{textContent:names(D)})));else if(fresh)k.push(el('p',{className:'now'},el('b',{textContent:`우리 반 도감 ${P.n}마리째`})));const x=nextRow(P);if(x)k.push(x);G.replaceChildren(...k)}

/* ---------- 규칙 ---------- */
const keep=c=>{c.hist.push({cur:{...c.cur},b:c.book.length,pr:c.pr,wn:c.wn});if(c.hist.length>30)c.hist.shift()};
let lastAct=0;const quick=()=>{const n=performance.now();if(n-lastAct<700)return true;lastAct=n;return false};
function praise(){const c=C();if(!c||!Store.ready||quick())return;const q=c.cur;note('');
 if(q.done){if(!(V.shown||V.T>GO(q)))return;keep(c);c.cur=pick(c);V.shown=false;Store.save(c);sync();ui();return}
 keep(c);c.pr++;const N=cfg().N;
 if(q.lv>1){q.lv--;V.warm=0;V.T=Math.max(V.T,40)}
 else{const cold=q.lv;q.lv=0;q.n++;if(cold)V.warm=0;V.two=false;V.shown=false;if(q.n>=N){q.n=N;q.done=true;c.book.push({sp:q.sp,v:q.v,d:today(),id:uid(),name:''})}V.ph=phase(q.n,N,q.done);V.T=0;if(N===3&&q.n===1)V.two=true;
  }
 Store.save(c);ui()}
function warn(){const c=C();if(!c||!Store.ready||c.cur.done||quick())return;keep(c);c.wn++;const q=c.cur;if(q.lv<3)q.lv++;else note('이미 깊이 숨어 있어요. 이제 칭찬으로 꺼내 주세요');V.T=Math.max(V.T,40);Store.save(c);ui()}
function undo(){const c=C();if(!c||!c.hist.length)return;const h=c.hist.pop();c.cur=h.cur;c.book.length=Math.min(c.book.length,h.b);c.pr=h.pr;c.wn=h.wn;V.shown=c.cur.done;note('바로 전으로 되돌렸어요',2200);Store.save(c);sync();ui()}
$('praise').onclick=praise;$('warn').onclick=warn;$('undo').onclick=undo;

/* ---------- 학급 ---------- */
const open=d=>{for(const x of document.querySelectorAll('dialog[open]'))x.close();$(d).showModal()};
document.querySelectorAll('[data-x]').forEach(b=>b.onclick=()=>b.closest('dialog').close());document.querySelectorAll('dialog').forEach(d=>d.addEventListener('click',e=>{if(e.target===d)d.close()}));
const stageWord=c=>{const q=c.cur,p=phase(q.n,cfg().N,q.done);return p<3?'알':p===5?'다 자랐어요':SP[q.sp].young};
let ask=null;const gone=()=>Object.values(Store.cls).filter(c=>c.gone&&c.name).sort((a,b)=>b.at-a.at).slice(0,8);
function remove(c){c.gone=true;Store.save(c);if(Store.cur===c.id)choose((Store.list()[0]||{}).id||null)}
function classes(){$('clist').replaceChildren(...Store.list().map(c=>{const box=el('div',{className:'cl'});if(c.id===Store.cur)box.classList.add('on');
  if(ask===c.id)box.append(el('p',{},el('b',{textContent:`${c.name} 학급을 지울까요?`}),`도감 ${c.book.length}마리도 함께 지워져요. 잘못 지우면 아래에서 되살릴 수 있어요.`),el('div',{className:'chips'},el('button',{className:'del',textContent:'지우기',onclick(){ask=null;remove(c);classes()}}),el('button',{textContent:'그만두기',onclick(){ask=null;classes()}})));
  else{const b=el('button',{className:'pick',onclick(){choose(c.id);$('dC').close()}},c.name,el('span',{textContent:`지금은 ${stageWord(c)}, 도감 ${c.book.length}마리`}));if(c.id===Store.cur)b.setAttribute('aria-current','true');box.append(b,el('button',{className:'x',textContent:'삭제','aria-label':c.name+' 삭제',onclick(){ask=c.id;classes()}}))}return box}));
 const G=gone();$('cgone').hidden=!G.length;$('cgl').replaceChildren(...G.map(c=>el('button',{textContent:`${c.name} 되살리기 (도감 ${c.book.length}마리)`,onclick(){c.gone=false;if(Store.list().some(x=>x!==c&&x.name===c.name))c.name=(c.name+' (2)').slice(0,20);Store.save(c);choose(c.id);classes()}})))}
function choose(id){Store.cur=id;Store.local();note('');V.shown=C()?C().cur.done:false;sync();ui()}
$('cls').onclick=()=>{ask=null;classes();open('dC');if(!Store.list().length)$('cname').focus()};
$('cadd').onsubmit=e=>{e.preventDefault();const n=$('cname').value.trim();if(!n||!Store.ready)return;if(Store.list().some(c=>c.name===n)){$('cname').select();note('같은 이름의 학급이 이미 있어요');return}const c={id:uid(),name:n,ord:Date.now(),book:[],hist:[],pr:0,wn:0,used:{}};c.cur=pick(c);Store.cls[c.id]=c;Store.save(c);$('cname').value='';choose(c.id);classes()};

/* ---------- 도감 ---------- */
const PORT={hen:[o=>({x:900,gy:796,...o}),868,560,800],turtle:[o=>({x:790,y:500,s:1.72,ph:.4,rot:-.07,...o}),800,505,780],sauro:[o=>({x:650,gy:806,s:.96,...o}),655,500,1230],frog:[o=>({x:985,gy:296,s:1.12,...o}),985,178,480]};
const BACK={yard:['#e9ecc4','#a3b062'],beach:['#8fd6cf','#1d6480'],forest:['#d8dbb0','#7d7a4c'],pond:['#e6ebca','#7fa678']},PC=new Map();
function portrait(canvas,s,v){const key=s+v;let im=PC.get(key);if(!im){const A=art(s,v);im=mk(960,640);const x=im.getContext('2d'),old=g,[f,cx,cy,w]=PORT[s];const q=x.createLinearGradient(0,0,0,640),b=BACK[SP[s].hab];q.addColorStop(0,b[0]);q.addColorStop(1,b[1]);x.fillStyle=q;x.fillRect(0,0,960,640);const k=960/w;x.setTransform(k,0,0,k,480-cx*k,320-cy*k);g=x;const o=f({});if(o.gy)shade(o.x+20,o.gy+2,s==='sauro'?380:s==='hen'?215:150,.7);A.adult(o);g=old;PC.set(key,im)}const x=canvas.getContext('2d');x.drawImage(im,0,0,canvas.width,canvas.height)}
function rewards(c){const P=plan(c),n=P.n,R=P.R;$('rtop').replaceChildren(el('div',{className:P.due.length?'t got':'t'},el('b',{textContent:'지금 받을 수 있는 보상'}),el('strong',{textContent:P.due.length?names(P.due):'아직 없어요'})),el('div',{className:'t'},el('b',{textContent:P.next.length?`다음 보상 (${P.to}마리)`:'다음 보상'}),el('strong',{textContent:P.next.length?names(P.next):'모두 열었어요'}),P.next.length?el('span',{textContent:`${P.to-n}마리만 더 모으면 돼요`}):''));$('rtop').hidden=!R.length;$('rw').replaceChildren(...R.map(r=>{const got=n>=r.n,use=c.used[r.id],li=el('li',{className:got&&!use?'got':r.n===P.to?'next':''},el('b',{textContent:r.n+'마리'}),el('span',{textContent:r.text}));if(!got)li.append(el('em',{textContent:`${r.n-n}마리 남음`}));else li.append(el('em',{textContent:use?`${use}에 사용함`:'받을 수 있어요'}),el('button',{textContent:use?'사용 취소':'사용함',onclick(){if(use)delete c.used[r.id];else c.used[r.id]=today();Store.save(c);rewards(c);ui()}}));return li}));if(!R.length)$('rw').append(el('li',{},'설정에서 보상을 추가해 주세요'))}
function dex(){const c=C();if(!c)return;$('dh').textContent=c.name+' 도감';rewards(c);const met=new Set(c.book.map(b=>b.sp+b.v));$('dcount').textContent=`만난 동물 ${met.size}종류 / ${TOTAL}종류`;const jobs=[];
 $('dgrid').replaceChildren(...IDS.flatMap(s=>[0,1,2].map(v=>{const S=SP[s],n=c.book.filter(b=>b.sp===s&&b.v===v),r=el('span',{className:'rare r'+S.rare,textContent:RARE[S.rare]});
  if(!n.length)return el('div',{className:'card'},el('div',{className:'un'},el('i')),el('div',{className:'tx'},r,el('b',{textContent:'아직 못 만났어요'})));
  const k=el('canvas',{width:480,height:320});jobs.push(()=>portrait(k,s,v));const nm=n.map(b=>b.name).filter(Boolean);return el('button',{className:'card',onclick:()=>detail(s,v)},k,el('div',{className:'tx'},r,el('b',{textContent:S.vars[v]}),el('small',{textContent:(nm.length?nm.join(', ')+' · ':'')+n.length+'마리'})))})));
 open('dD');(function run(){const j=jobs.shift();if(j&&$('dD').open){j();setTimeout(run,12)}})()}
function detail(s,v){const c=C(),S=SP[s];$('ah').textContent=S.vars[v];$('arare').replaceChildren(el('span',{className:'rare r'+S.rare,textContent:RARE[S.rare]}));$('afact').textContent=S.fact;portrait($('acv'),s,v);
 $('names').replaceChildren(...c.book.filter(b=>b.sp===s&&b.v===v).map(b=>el('div',{className:'row'},el('input',{value:b.name||'',maxLength:14,placeholder:'이름 짓기','aria-label':b.d+'에 등록한 동물 이름',onchange(){const x=c.book.find(q=>q.id===b.id);if(x){x.name=this.value.trim();Store.save(c)}}}),el('span',{className:'soft',textContent:b.d}))));open('dA')}
$('dex').onclick=dex;$('aback').onclick=dex;

/* ---------- 설정 ---------- */
function settings(){const F=cfg();$('nv').textContent=`칭찬 ${F.N}번에 1마리`;$('nm').disabled=F.N<=3;$('np').disabled=F.N>=8;$('ninfo').textContent=`일주일에 칭찬 2번이면 한 학기(약 17주)에 ${Math.floor(34/F.N)}마리쯤 키워요. 자라는 중인 동물도 바뀐 속도를 따라요.`;
 $('rlist').replaceChildren(...F.rewards.map(r=>el('div',{className:'row'},el('input',{type:'number',className:'num',min:1,max:99,value:r.n,'aria-label':'마릿수',onchange(){r.n=cl(Math.round(+this.value)||1,1,99);this.value=r.n;Store.save(F)}}),el('span',{textContent:'마리'}),el('input',{value:r.text,maxLength:60,placeholder:'보상 내용','aria-label':'보상 내용',onchange(){r.text=this.value.trim();Store.save(F);cand()}}),el('button',{className:'del',textContent:'삭제',onclick(){F.rewards=F.rewards.filter(x=>x!==r);Store.save(F);settings()}}))));cand();
 $('clist2').replaceChildren(...Store.list().map(c=>{let sure=false;return el('div',{className:'row'},el('input',{value:c.name,maxLength:20,'aria-label':'학급 이름',onchange(){const n=this.value.trim();if(n){c.name=n;Store.save(c);ui()}else this.value=c.name}}),el('button',{className:'del',textContent:'삭제',onclick(){if(!sure){sure=true;this.textContent='정말 지우기';setTimeout(()=>{sure=false;this.textContent='삭제'},4000);return}remove(c);settings();ui()}}))}));if(!Store.list().length)$('clist2').append(el('p',{className:'soft',textContent:'아직 추가한 학급이 없어요.'}));$('rsu').hidden=!before;ui()}
function addR(t){const F=cfg(),m=Math.max(0,...F.rewards.map(r=>r.n));F.rewards.push({id:uid(),n:Math.min(99,m+2),text:t});Store.save(F);settings()}
function cand(){$('rcand').replaceChildren(...CAND.filter(t=>!cfg().rewards.some(r=>r.text===t)).map(t=>el('button',{textContent:t,onclick:()=>addR(t)})))}
$('radd').onclick=()=>{addR('');const i=$('rlist').querySelectorAll('.row input:not(.num)');i[i.length-1].focus()};
const speed=d=>{const F=cfg();F.N=cl(F.N+d,3,8);for(const c of Store.list())if(!c.cur.done&&c.cur.n>=F.N){c.cur.n=F.N-1;Store.save(c)}Store.save(F);sync();settings()};$('nm').onclick=()=>speed(-1);$('np').onclick=()=>speed(1);
$('set').onclick=()=>{$('rask').hidden=$('bktext').hidden=true;settings();open('dS')};

/* ---------- 백업 ---------- */
let before=null,wait=null;const pack=()=>({app:'hatch',v:1,made:new Date().toISOString(),cfg:{N:cfg().N,rewards:cfg().rewards},classes:Store.list().map(({dirty,base,...c})=>c)});
$('bk').onclick=async()=>{const data=JSON.stringify(pack(),null,1),d=new Date,name=`알도감_백업_${d.getFullYear()}-${String(d.getMonth()+1).padStart(2,'0')}-${String(d.getDate()).padStart(2,'0')}.json`;let dl=null;try{dl=window.claude&&claude.use?await claude.use('downloads'):null}catch(e){}
 if(dl)try{await dl.save({filename:name,data});note('백업 파일을 저장했어요');return}catch(e){if(e&&e.code==='declined')return}
 if(!window.claude){const a=el('a',{href:URL.createObjectURL(new Blob([data],{type:'application/json'})),download:name});a.click();return}
 const t=$('bktext');t.value=data;t.hidden=false;t.select();$('sync').textContent='여기서는 파일 저장이 안 돼요. 아래 내용을 복사해 메모장에 붙여 넣고 .json 파일로 저장해 주세요.'};
$('rs').onclick=()=>$('rf').click();
const okC=c=>c&&typeof c.id==='string'&&/^[\w-]{1,60}$/.test(c.id)&&typeof c.name==='string'&&c.cur&&SP[c.cur.sp]&&[0,1,2].includes(c.cur.v)&&Array.isArray(c.book)&&c.book.every(b=>b&&SP[b.sp]&&[0,1,2].includes(b.v));
$('rf').onchange=async e=>{const f=e.target.files[0];e.target.value='';if(!f)return;$('rask').hidden=false;$('ryes').hidden=false;try{const d=JSON.parse(await f.text());if(d.app!=='hatch'||!Array.isArray(d.classes)||!d.classes.every(okC))throw 0;wait=d;$('raskt').textContent=`${d.classes.length}개 학급의 기록이 들어 있어요. 지금 기록을 이 백업으로 바꿀까요?`}catch(x){wait=null;$('raskt').textContent='이 앱에서 만든 백업 파일이 아니에요. 다른 파일을 골라 주세요.';$('ryes').hidden=true}$('rask').scrollIntoView({block:'nearest'})};
function restore(d){for(const c of d.classes)if(!/^[a-z0-9]{6,32}$/.test(c.id))c.id=uid();const ids=new Set(d.classes.map(c=>c.id));for(const c of Store.list())if(!ids.has(c.id)){c.gone=true;Store.save(c)}for(const c of d.classes){const old=Store.cls[c.id];const n={name:c.name.slice(0,20),id:c.id,ord:+c.ord||Date.now(),book:c.book.map(b=>({sp:b.sp,v:b.v,d:String(b.d||''),id:String(b.id||uid()),name:String(b.name||'').slice(0,14)})),hist:Array.isArray(c.hist)?c.hist.filter(h=>h&&h.cur&&SP[h.cur.sp]&&[0,1,2].includes(h.cur.v)).slice(-30).map(h=>({cur:{sp:h.cur.sp,v:h.cur.v,n:cl(+h.cur.n||0,0,8),lv:cl(+h.cur.lv||0,0,3),done:!!h.cur.done},b:+h.b||0,pr:+h.pr||0,wn:+h.wn||0})):[],pr:+c.pr||0,wn:+c.wn||0,used:Object.fromEntries(Object.entries(c.used||{}).map(([k,v])=>[k,String(v).slice(0,20)])),cur:{sp:c.cur.sp,v:c.cur.v,n:cl(+c.cur.n||0,0,8),lv:cl(+c.cur.lv||0,0,3),done:!!c.cur.done},at:old?old.at:0,base:old&&old.base};Store.cls[c.id]=n;Store.save(n)}
 if(d.cfg&&Array.isArray(d.cfg.rewards)){const F=cfg();F.N=cl(+d.cfg.N||3,3,8);F.rewards=d.cfg.rewards.map(r=>({id:String(r.id||uid()),n:cl(+r.n||1,1,99),text:String(r.text||'').slice(0,60)}));Store.save(F)}
 if(!C())Store.cur=(Store.list()[0]||{}).id||null;choose(Store.cur)}
$('ryes').onclick=()=>{if(!wait)return;before=JSON.parse(JSON.stringify(pack()));restore(wait);wait=null;$('rask').hidden=true;settings();note('백업을 불러왔어요')};$('rno').onclick=()=>{wait=null;$('rask').hidden=true};
$('rsu').onclick=()=>{if(!before)return;restore(before);before=null;settings();note('불러오기 전으로 되돌렸어요')};

/* ---------- 전체 화면, 글쇠, 시작 ---------- */
const full=()=>{const d=document;(d.fullscreenElement?d.exitFullscreen():d.documentElement.requestFullscreen()).catch(()=>note('이 화면에서는 전체 화면을 쓸 수 없어요. F11을 눌러 주세요'))};$('full').onclick=full;if(!document.documentElement.requestFullscreen)$('full').hidden=true;
document.addEventListener('fullscreenchange',()=>$('full').textContent=document.fullscreenElement?'화면 줄이기':'전체 화면');addEventListener('keydown',e=>{if(e.target.matches('input,textarea')||e.ctrlKey||e.metaKey)return;if(e.key==='f'||e.key==='F'||e.key==='ㄹ')full()});
let lost=false;Store.onchange=w=>{if(w==='new'||w==='clash'||w==='cfg'||w==='ready'){if(!C()){const l=Store.list();Store.cur=l.length?l[0].id:null}const c=C();if(w!=='ready'||V.key!==(c?c.cur.sp+c.cur.v:'hen0')){V.shown=c?c.cur.done:false;sync()}}if(w==='clash')note('두 컴퓨터의 기록이 달라서 칭찬이 더 많은 쪽으로 맞췄어요',7000);if(w==='ready'&&Store.err)note(Store.inside?'한결과 연결하지 못했어요. 한결에서 알깨기를 다시 열어 주세요':'온라인 기록을 불러오지 못했어요. 지금은 이 컴퓨터에 저장할게요',7000);if(w==='sync'&&Store.err&&Store.inside&&!lost)note('한결과 연결이 끊겨 저장을 기다리고 있어요. 한결이 켜져 있는지 확인해 주세요',8000);lost=Store.err;if($('dC').open)classes();ui()};
shadowInit();size();Morph.init();{const c=C();V.shown=c?c.cur.done:false}sync();ui();requestAnimationFrame(loop);let to=0;new ResizeObserver(()=>{clearTimeout(to);to=setTimeout(()=>{size();if(V.A)frame()},140)}).observe($('stage'));Store.connect();
window.hatch={V,busy,Store,C,sync,ui,tick,frame,hold(b){manual=b},pick,skip(s){V.T+=s}};
}
