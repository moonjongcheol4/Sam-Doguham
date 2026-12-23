/* 저장: 이 컴퓨터(localStorage) + 온라인(db). 두 컴퓨터의 기록을 학급별로 맞춘다 */
const KEY='hatch.v1';
/* 한결 안에서 열었을 때: 이 컴퓨터의 한결과만 주고받는다. 열쇠는 주소의 # 뒤에 있고 읽은 뒤 지운다 */
const INSIDE=location.protocol==='http:'&&/^(127\.0\.0\.1|localhost)$/.test(location.hostname);
function insideDb(){let key='';try{const m=location.hash.match(/k=([A-Za-z0-9_-]+)/);if(m){key=m[1];sessionStorage.setItem('hangyeol-key',key);history.replaceState(null,'',location.pathname)}else key=sessionStorage.getItem('hangyeol-key')||''}catch(e){}
 const call=async(m,p,b)=>{let r;try{r=await fetch('/api/egg'+p,{method:m,headers:{'X-Hangyeol':key,...(b?{'Content-Type':'application/json'}:{})},body:b?JSON.stringify(b):undefined})}catch(e){throw{code:'unavailable'}}if(!r.ok)throw{code:r.status===403?'revoked':'failed'};return r.json()};
 const subs=[];let last='';const load=async first=>{let d;try{d=await call('GET','')}catch(e){if(first)subs.forEach(s=>s[1](e));return}const t=JSON.stringify(d);if(!first&&t===last)return;last=t;const snap=(id,b)=>({id,exists:!!b,data:()=>b,metadata:{fromCache:false}});for(const[f,,p]of subs)f(p==='classes'?{docs:Object.keys(d.classes).map(i=>snap(i,d.classes[i])),metadata:{fromCache:false}}:snap('main',d.settings))};
 setTimeout(load,0,true);addEventListener('focus',()=>load(false));addEventListener('hashchange',()=>{const m=location.hash.match(/k=([A-Za-z0-9_-]+)/);if(m){try{sessionStorage.setItem('hangyeol-key',m[1])}catch(e){}history.replaceState(null,'',location.pathname);location.reload()}});
 return{collection:p=>({onSnapshot:(f,e)=>subs.push([f,e,p])}),doc:p=>({set:b=>call('PUT','/'+p,b),onSnapshot:(f,e)=>subs.push([f,e,p])})}}
const Store={inside:INSIDE,cls:{},cfg:null,cur:null,online:null,ready:false,err:false,busy:{},onchange:()=>{},
 load(){try{const d=JSON.parse(localStorage.getItem(KEY)||'null');if(d){this.cls=d.cls||{};this.cfg=d.cfg||null;this.cur=d.cur||null}}catch(e){}},
 local(){try{localStorage.setItem(KEY,JSON.stringify({cls:this.cls,cfg:this.cfg,cur:this.cur}));return true}catch(e){return false}},
 list(){return Object.values(this.cls).filter(c=>!c.gone).sort((a,b)=>a.ord-b.ord)},
 /* 한 학급(또는 설정)을 바꾼 뒤 부른다 */
 save(d){d.at=Math.max(Date.now(),(d.at||0)+1);d.dirty=true;this.local();this.push(d)},
 path(d){return d===this.cfg?'settings/main':'classes/'+d.id},
 get(p){return p==='settings/main'?this.cfg:this.cls[p.slice(8)]},
 async push(d){const p=this.path(d);if(!this.online||this.busy[p])return;this.busy[p]=true;let tries=0;
  while(true){const x=this.get(p);if(!x||!x.dirty)break;const at=x.at,body=JSON.parse(JSON.stringify(x));delete body.dirty;delete body.base;
   try{await this.online.doc(p).set(body);const y=this.get(p);if(y){y.base=at;if(y.at===at)y.dirty=false}this.err=false;tries=0;this.local()}
   catch(e){if(e&&e.code==='unavailable'&&tries++<(INSIDE?1:3)){await new Promise(r=>setTimeout(r,INSIDE?500:900*tries+Math.random()*500));continue}this.err=true;break}}
  this.busy[p]=false;if(this.err){clearTimeout(this.again);this.again=setTimeout(()=>{for(const x of[this.cfg,...Object.values(this.cls)])if(x&&x.dirty)this.push(x)},5000)}this.onchange('sync')},
 /* 온라인에서 온 기록과 비교: 바뀐 쪽을 받고, 둘 다 바뀌었으면 더 많이 자란 쪽 */
 merge(p,r){const l=this.get(p);const put=v=>{if(p==='settings/main')this.cfg=v;else this.cls[p.slice(8)]=v};const take=()=>{const v=JSON.parse(JSON.stringify(r));v.base=r.at;v.dirty=false;put(v)};
  if(!l){take();return'new'}if(l.at===r.at){l.base=r.at;l.dirty=false;return''}
  if(!l.dirty){if(r.at>l.at||l.base!==r.at){take();return'new'}return''}
  if(l.base===r.at)return'push';
  if(p==='settings/main'){if(r.at>l.at){take();return'new'}return'push'}
  const w=c=>(c.gone?-1:0)+(c.pr||0);if(w(r)>=w(l)){take();return'clash'}l.base=r.at;l.at=Math.max(l.at,r.at+1);return'push'},
 async connect(){let db=null;try{db=INSIDE?insideDb():window.claude&&claude.use?await Promise.race([claude.use('db'),new Promise(r=>setTimeout(r,12000,null))]):null}catch(e){}
  if(!db){this.ready=true;this.onchange('ready');return}
  this.online=db;let a=false,b=false;const done=()=>{if(a&&b&&!this.ready){this.ready=true;clearTimeout(to);this.onchange('ready')}},to=setTimeout(()=>{if(!this.ready){this.err=true;this.ready=true;this.onchange('ready')}},10000);
  const fail=()=>{this.err=true;a=b=true;done();this.onchange('sync')};
  const apply=(p,s)=>{const m=this.merge(p,s);if(m==='push')this.push(this.get(p));return m};
  db.collection('classes').onSnapshot(q=>{if(q.metadata.fromCache)return;this.err=false;const got={};let ch='';for(const d of q.docs){got[d.id]=1;const m=d.data()&&apply('classes/'+d.id,d.data());if(m&&m!=='push')ch=ch==='clash'?ch:m}
   for(const c of Object.values(this.cls))if(!got[c.id]){c.dirty=true;this.push(c)}this.local();a=true;done();this.onchange(ch||'sync')},fail);
  db.doc('settings/main').onSnapshot(s=>{if(s.metadata.fromCache)return;let ch='';if(s.exists)ch=apply('settings/main',s.data());else if(this.cfg&&this.cfg.at){this.cfg.dirty=true;this.push(this.cfg)}this.local();b=true;done();if(ch==='new')this.onchange('cfg')},fail)}};
