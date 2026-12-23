/* 한 몸이 이어서 변하는 움직임: 새끼와 어른의 같은 부위(눈, 부리, 등, 발…)를 짝지어
   모양을 함께 늘이고, 겉모습은 조각조각 바뀌게 한다. 두 마리가 겹쳐 보이지 않는다. */
const Morph={gl:null,cur:null,
 init(){if(this.gl!==null)return this.gl;const c=mk(4,4),l=c.getContext('webgl',{alpha:true,premultipliedAlpha:true,antialias:false});if(!l)return this.gl=false;
  const sh=(t,s)=>{const o=l.createShader(t);l.shaderSource(o,s);l.compileShader(o);if(!l.getShaderParameter(o,l.COMPILE_STATUS))throw Error(l.getShaderInfoLog(o));return o};
  try{const p=l.createProgram();l.attachShader(p,sh(l.VERTEX_SHADER,'attribute vec2 a;varying vec2 v;void main(){v=a*.5+.5;gl_Position=vec4(a.x,-a.y,0.,1.);}'));
  l.attachShader(p,sh(l.FRAGMENT_SHADER,`precision highp float;varying vec2 v;uniform sampler2D A,B;uniform vec4 O,RA,RB;uniform vec2 P[20],DA[20],DB[20];uniform vec3 AX,AY,BX,BY;uniform float t,ns;
  float h(vec2 p){p=fract(p*vec2(123.34,456.21));p+=dot(p,p+45.32);return fract(p.x*p.y);}
  float n(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+vec2(1,1)),f.x),f.y);}
  vec4 s(sampler2D T,vec4 R,vec2 w){vec2 q=(w-R.xy)/R.zw;if(q.x<0.||q.y<0.||q.x>1.||q.y>1.)return vec4(0.);return texture2D(T,q);}
  void main(){vec2 w=O.xy+v*O.zw;vec2 a=vec2(0.),b=vec2(0.);float k=0.;for(int i=0;i<20;i++){vec2 d=w-P[i];float g=1./pow(dot(d,d)+60.,1.5);a+=g*DA[i];b+=g*DB[i];k+=g;}
  vec3 e=vec3(w,1.);vec4 ca=s(A,RA,vec2(dot(AX,e),dot(AY,e))+a/k),cb=s(B,RB,vec2(dot(BX,e),dot(BY,e))+b/k);
  float z=n(w/ns)*.65+n(w/ns*2.7)*.35,m=smoothstep(z*.45-.05,z*.45+.6,t);gl_FragColor=mix(ca,cb,m);}`));
  l.linkProgram(p);l.useProgram(p);l.bindBuffer(l.ARRAY_BUFFER,l.createBuffer());l.bufferData(l.ARRAY_BUFFER,new Float32Array([-1,-1,1,-1,-1,1,1,1]),l.STATIC_DRAW);l.enableVertexAttribArray(0);l.bindAttribLocation(p,0,'a');const at=l.getAttribLocation(p,'a');l.enableVertexAttribArray(at);l.vertexAttribPointer(at,2,l.FLOAT,false,0,0);
  this.u=k=>l.getUniformLocation(p,k);l.uniform1i(this.u('A'),0);l.uniform1i(this.u('B'),1);this.c=c;c.addEventListener('webglcontextlost',()=>{this.gl=false})}catch(e){return this.gl=false}
  return this.gl=l},
 /* a, b: {r:[x,y,너비,높이], d:그리기}, pts: [새끼x,새끼y,어른x,어른y] */
 make(a,b,pts,ns=26){const cap=o=>{const S=Math.min(2,1500/Math.max(o.r[2],o.r[3])),c=mk(o.r[2]*S,o.r[3]*S),x=c.getContext('2d'),old=g;x.setTransform(S,0,0,S,-o.r[0]*S,-o.r[1]*S);g=x;try{o.d()}finally{g=old}return c};return{a,b,A:cap(a),B:cap(b),pts,ns}},
 fit(p,q){/* p를 q로 보내는 최소제곱 1차 변환 */const n=p.length;let m=[0,0,0,0,0,0,0,0,0],r=[[0,0,0],[0,0,0]];for(let i=0;i<n;i++){const v=[p[i][0],p[i][1],1];for(let a=0;a<3;a++){for(let b=0;b<3;b++)m[a*3+b]+=v[a]*v[b];r[0][a]+=v[a]*q[i][0];r[1][a]+=v[a]*q[i][1]}}
  const D=(a,b,c,d,e,f,g2,h,i)=>a*(e*i-f*h)-b*(d*i-f*g2)+c*(d*h-e*g2),d=D(...m);return r.map(y=>[0,1,2].map(k=>{const z=m.slice();for(let j=0;j<3;j++)z[j*3+k]=y[j];return D(...z)/d}))},
 /* u: 모양 0→1, t: 겉모습 0→1 */
 draw(o,u,t){if(u<=0&&t<=0){o.a.d();return}if(u>=1&&t>=1){o.b.d();return}const l=this.init();
  if(!l){const f=u<.5?o.a:o.b,k=u<.5?mix(1,1.25,u*2):mix(.8,1,u*2-1),r=f.r,cx=r[0]+r[2]/2,cy=r[1]+r[3]-20;g.save();g.translate(cx,cy);g.scale(k,k);g.translate(-cx,-cy);f.d();g.restore();return}
  if(this.cur!==o){[o.A,o.B].forEach((c,i)=>{l.activeTexture(l.TEXTURE0+i);l.deleteTexture(this['t'+i]||null);const x=this['t'+i]=l.createTexture();l.bindTexture(l.TEXTURE_2D,x);l.pixelStorei(l.UNPACK_PREMULTIPLY_ALPHA_WEBGL,true);l.texImage2D(l.TEXTURE_2D,0,l.RGBA,l.RGBA,l.UNSIGNED_BYTE,c);for(const[k,v]of[[l.TEXTURE_MIN_FILTER,l.LINEAR],[l.TEXTURE_MAG_FILTER,l.LINEAR],[l.TEXTURE_WRAP_S,l.CLAMP_TO_EDGE],[l.TEXTURE_WRAP_T,l.CLAMP_TO_EDGE]])l.texParameteri(l.TEXTURE_2D,k,v)});this.cur=o}
  const ra=o.a.r,rb=o.b.r,x0=Math.min(ra[0],rb[0]),y0=Math.min(ra[1],rb[1]),w=Math.max(ra[0]+ra[2],rb[0]+rb[2])-x0,h=Math.max(ra[1]+ra[3],rb[1]+rb[3])-y0,S=Math.min(SC,1500/w),W=Math.round(w*S),H=Math.round(h*S);if(this.c.width!==W||this.c.height!==H){this.c.width=W;this.c.height=H}l.viewport(0,0,W,H);l.clearColor(0,0,0,0);l.clear(l.COLOR_BUFFER_BIT);
  const N=20,pa=[],pb=[],pp=[];for(let i=0;i<N;i++){const q=o.pts[i%o.pts.length];pa.push([q[0],q[1]]);pb.push([q[2],q[3]]);pp.push([mix(q[0],q[2],u),mix(q[1],q[3],u)])}
  const n=o.pts.length,fa=this.fit(pp.slice(0,n),pa.slice(0,n)),fb=this.fit(pp.slice(0,n),pb.slice(0,n)),res=(f,q)=>pp.flatMap((p,i)=>[q[i][0]-f[0][0]*p[0]-f[0][1]*p[1]-f[0][2],q[i][1]-f[1][0]*p[0]-f[1][1]*p[1]-f[1][2]]);
  l.uniform4f(this.u('O'),x0,y0,w,h);l.uniform4f(this.u('RA'),...ra);l.uniform4f(this.u('RB'),...rb);l.uniform2fv(this.u('P'),pp.flat());l.uniform2fv(this.u('DA'),res(fa,pa));l.uniform2fv(this.u('DB'),res(fb,pb));l.uniform3f(this.u('AX'),...fa[0]);l.uniform3f(this.u('AY'),...fa[1]);l.uniform3f(this.u('BX'),...fb[0]);l.uniform3f(this.u('BY'),...fb[1]);l.uniform1f(this.u('t'),t);l.uniform1f(this.u('ns'),o.ns);l.drawArrays(l.TRIANGLE_STRIP,0,4);g.drawImage(this.c,x0,y0,w,h)}};
