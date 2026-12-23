/* 저장: 이 컴퓨터(localStorage) + 온라인(db). 두 컴퓨터의 기록을 학급별로 맞춘다 */
const KEY='hatch.v1';
/* 클로드 밖(한결 등, file://)에서 열렸는지: 그때는 이 컴퓨터에만 저장한다 */
const ALONE=location.protocol==='file:'||!window.claude;
/* 기록 검사: 저장된 기록이나 백업 파일에 이상한 값이 있어도 정해진 모양으로만 받는다. 못 읽으면 null */
const own=(o,k)=>typeof k==='string'&&Object.prototype.hasOwnProperty.call(o,k),str=(v,n)=>(typeof v==='string'||typeof v==='number'?String(v):'').slice(0,n),num=(v,a,b)=>{v=+v;return Number.isFinite(v)?Math.min(b,Math.max(a,v)):a};
const kind=q=>!!q&&own(SP,q.sp)&&[0,1,2].includes(q.v),cleanCur=q=>({sp:q.sp,v:q.v,n:Math.round(num(q.n,0,8)),lv:Math.round(num(q.lv,0,3)),done:q.done===true});
const isObj=v=>!!v&&typeof v==='object'&&!Array.isArray(v),okId=v=>typeof v==='string'&&/^[a-z0-9]{6,32}$/.test(v);
function cleanClass(c){if(!isObj(c)||typeof c.name!=='string'||!kind(c.cur)||!Array.isArray(c.book)||c.book.length>2000||!c.book.every(kind))return null;
 const used={};if(isObj(c.used))for(const k of Object.keys(c.used).slice(0,60))if(/^[a-z0-9]{1,32}$/.test(k)&&!(k in Object.prototype))used[k]=str(c.used[k],20);
 const n={id:c.id,name:c.name.slice(0,20),ord:num(c.ord,0,1e15),book:c.book.map((b,i)=>({sp:b.sp,v:b.v,d:str(b.d,20),id:str(b.id,40)||'b'+i,name:str(b.name,14)})),hist:(Array.isArray(c.hist)?c.hist:[]).filter(h=>isObj(h)&&kind(h.cur)).slice(-30).map(h=>({cur:cleanCur(h.cur),b:Math.round(num(h.b,0,2000)),pr:Math.round(num(h.pr,0,1e6)),wn:Math.round(num(h.wn,0,1e6))})),pr:Math.round(num(c.pr,0,1e6)),wn:Math.round(num(c.wn,0,1e6)),used,cur:cleanCur(c.cur)};
 if(c.at)n.at=num(c.at,0,1e15);if(c.base)n.base=num(c.base,0,1e15);if(c.dirty)n.dirty=true;if(c.gone)n.gone=true;return n}
function cleanCfg(f){if(!isObj(f)||!Array.isArray(f.rewards))return null;const n={N:Math.round(num(f.N,3,8)),rewards:f.rewards.filter(isObj).slice(0,40).map((r,i)=>({id:typeof r.id==='string'&&/^[a-z0-9]{1,32}$/.test(r.id)&&!(r.id in Object.prototype)?r.id:'x'+i,n:Math.round(num(r.n,1,99)),text:str(r.text,60)})),at:num(f.at,0,1e15)};if(f.base)n.base=num(f.base,0,1e15);if(f.dirty)n.dirty=true;return n}
const Store={alone:ALONE,bad:false,broken:false,cls:Object.create(null),cfg:null,cur:null,online:null,ready:false,err:false,busy:{},onchange:()=>{},
 /* 저장된 기록 읽기. 읽지 못한 것이 있으면 원본을 따로 보관하고 알린다 */
 load(){let raw=null;try{localStorage.setItem(KEY+'.test','1');localStorage.removeItem(KEY+'.test');raw=localStorage.getItem(KEY)}catch(e){this.bad=true;try{raw=localStorage.getItem(KEY)}catch(e2){}}if(!raw)return;let d=null;try{d=JSON.parse(raw)}catch(e){}
  if(isObj(d)){if(isObj(d.cls))for(const k of Object.keys(d.cls)){const c=okId(k)&&isObj(d.cls[k])&&d.cls[k].id===k?cleanClass(d.cls[k]):null;if(c)this.cls[k]=c;else this.broken=true}this.cfg=d.cfg?cleanCfg(d.cfg):null;if(d.cfg&&!this.cfg)this.broken=true;this.cur=typeof d.cur==='string'?d.cur:null}else this.broken=true;
  if(this.broken)try{localStorage.setItem(KEY+'.broken',raw)}catch(e){}},
 local(){let ok=false;try{const t=JSON.stringify({cls:this.cls,cfg:this.cfg,cur:this.cur});localStorage.setItem(KEY,t);ok=localStorage.getItem(KEY)===t}catch(e){}if(this.bad===ok){this.bad=!ok;this.onchange('save')}return ok},
 /* 같은 컴퓨터에서 창을 두 개 열었을 때: 다른 창이 저장한 새 기록을 받는다 */
 other(raw){let d=null;try{d=JSON.parse(raw)}catch(e){}if(!isObj(d)||!isObj(d.cls))return;let ch=false;for(const k of Object.keys(d.cls)){const c=okId(k)&&isObj(d.cls[k])&&d.cls[k].id===k&&cleanClass(d.cls[k]);if(c&&(!this.cls[k]||(c.at||0)>(this.cls[k].at||0))){this.cls[k]=c;ch=true}}const f=cleanCfg(d.cfg);if(f&&(f.at||0)>((this.cfg||{}).at||0)){this.cfg=f;ch=true}if(ch)this.onchange('new')},
 list(){return Object.values(this.cls).filter(c=>!c.gone).sort((a,b)=>a.ord-b.ord)},
 /* 한 학급(또는 설정)을 바꾼 뒤 부른다 */
 save(d){d.at=Math.max(Date.now(),(d.at||0)+1);d.dirty=true;this.local();this.push(d)},
 path(d){return d===this.cfg?'settings/main':'classes/'+d.id},
 get(p){return p==='settings/main'?this.cfg:this.cls[p.slice(8)]},
 async push(d){const p=this.path(d);if(!this.online||this.busy[p])return;this.busy[p]=true;let tries=0;
  while(true){const x=this.get(p);if(!x||!x.dirty)break;const at=x.at,body=JSON.parse(JSON.stringify(x));delete body.dirty;delete body.base;
   try{await this.online.doc(p).set(body);const y=this.get(p);if(y){y.base=at;if(y.at===at)y.dirty=false}this.err=false;tries=0;this.local()}
   catch(e){if(e&&e.code==='unavailable'&&tries++<3){await new Promise(r=>setTimeout(r,900*tries+Math.random()*500));continue}this.err=true;break}}
  this.busy[p]=false;if(this.err){clearTimeout(this.again);this.again=setTimeout(()=>{for(const x of[this.cfg,...Object.values(this.cls)])if(x&&x.dirty)this.push(x)},5000)}this.onchange('sync')},
 /* 온라인에서 온 기록과 비교: 바뀐 쪽을 받고, 둘 다 바뀌었으면 더 많이 자란 쪽 */
 merge(p,r){const l=this.get(p);const put=v=>{if(p==='settings/main')this.cfg=v;else this.cls[p.slice(8)]=v};const cfgP=p==='settings/main',v0=cfgP?cleanCfg(r):okId(r&&r.id)&&'classes/'+r.id===p?cleanClass(r):null;if(!v0)return'';const take=()=>{const v=v0;v.base=r.at;v.dirty=false;put(v)};
  if(!l){take();return'new'}if(l.at===r.at){l.base=r.at;l.dirty=false;return''}
  if(!l.dirty){if(r.at>l.at||l.base!==r.at){take();return'new'}return''}
  if(l.base===r.at)return'push';
  if(p==='settings/main'){if(r.at>l.at){take();return'new'}return'push'}
  const w=c=>(c.gone?-1:0)+(c.pr||0);if(w(r)>=w(l)){take();return'clash'}l.base=r.at;l.at=Math.max(l.at,r.at+1);return'push'},
 async connect(){let db=null;try{db=!ALONE&&claude.use?await Promise.race([claude.use('db'),new Promise(r=>setTimeout(r,12000,null))]):null}catch(e){}
  if(!db){this.ready=true;this.onchange('ready');return}
  this.online=db;let a=false,b=false;const done=()=>{if(a&&b&&!this.ready){this.ready=true;clearTimeout(to);this.onchange('ready')}},to=setTimeout(()=>{if(!this.ready){this.err=true;this.ready=true;this.onchange('ready')}},10000);
  const fail=()=>{this.err=true;a=b=true;done();this.onchange('sync')};
  const apply=(p,s)=>{const m=this.merge(p,s);if(m==='push')this.push(this.get(p));return m};
  db.collection('classes').onSnapshot(q=>{if(q.metadata.fromCache)return;this.err=false;const got={};let ch='';for(const d of q.docs){got[d.id]=1;const m=d.data()&&apply('classes/'+d.id,d.data());if(m&&m!=='push')ch=ch==='clash'?ch:m}
   for(const c of Object.values(this.cls))if(!own(got,c.id)){c.dirty=true;this.push(c)}this.local();a=true;done();this.onchange(ch||'sync')},fail);
  db.doc('settings/main').onSnapshot(s=>{if(s.metadata.fromCache)return;let ch='';if(s.exists)ch=apply('settings/main',s.data());else if(this.cfg&&this.cfg.at){this.cfg.dirty=true;this.push(this.cfg)}this.local();b=true;done();if(ch==='new')this.onchange('cfg')},fail)}};
addEventListener('storage',e=>{if(e.key===KEY&&e.newValue)Store.other(e.newValue)});
