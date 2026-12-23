// Pulse Arena original hard-surface kit. Node 22.2+. All dimensions in mm.
// Negative Z points toward the player. One mesh and material per moving piece.
import { writeFileSync, mkdirSync } from 'node:fs';
import { crc32, deflateSync } from 'node:zlib';
const dir = new URL('../unity/Assets/PulseArena/Runtime/Resources/Alloy/', import.meta.url);
mkdirSync(dir, {recursive:true});
const save = (name,data) => writeFileSync(new URL(name,dir),data);

// Four by four UV lookup table. Each swatch has a bevel, an edge stripe
// and a fine anodized gradient. Four texels of inset protect against bleed.
const palette = [
  '122034','25405d','487092','99bed4', // carbon to brushed metal
  '12b68a','4affcb','239adb','6aefff', // mint and ion
  '7244ca','c09aff','ff872c','ffdc65', // plasma and amber
  'dd344e','ff7050','e8ffff','f8ffff'  // alarm and optic
].map(hex => Buffer.from(hex,'hex'));
const size=256, data=Buffer.alloc(size*(1+size*3));
for(let y=0;y<size;y++) for(let x=0;x<size;x++){
  const i=(x>>6)+4*(y>>6), u=x%64, v=y%64;
  const edge=Math.min(u,63-u,v,63-v);
  let gain=1.11-.29*v/63+.05*Math.cos((u+v)*.15);
  if(edge<7) gain+=.16;
  if(edge===8 || (v===48 && u>17 && u<46)) gain*=.62;
  if(v>12 && v<18 && u>34 && u<51 && (u+v)%6<3) gain*=.7;
  if(i===15) gain=1;
  for(let k=0;k<3;k++) data[y*(size*3+1)+1+x*3+k]=Math.min(255,Math.round(palette[i][k]*gain));
}
function word(n){const b=Buffer.alloc(4); b.writeUInt32BE(n);return b;}
function chunk(type,b){
  const raw=Buffer.concat([Buffer.from(type),b]);
  return Buffer.concat([word(b.length),raw,word(crc32(raw))]);
}
save('AlloyAtlas.png',Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),
  chunk('IHDR',Buffer.concat([word(size),word(size),Buffer.from([8,2,0,0,0])])),
  chunk('IDAT',deflateSync(data,{level:9})),chunk('IEND',Buffer.alloc(0))]));

const tau=Math.PI*2, {cos,sin}=Math;
const fmt=n=>String(+n.toFixed(7));
const uv=palette.flatMap((_,i)=>[[4,4],[60,4],[60,60],[4,60]].map(([u,v])=>
  'vt '+fmt(((i%4)*64+u)/size)+' '+fmt(1-((i>>2)*64+v)/size)));
let vertices=new Map(), faces=[];
function face(tile,...points){
  const ids=points.map((p,j)=>{
    const key=p.map(n=>fmt(n*.001)).join(' ');
    if(!vertices.has(key)) vertices.set(key,vertices.size+1);
    return vertices.get(key)+'/'+(tile*4+j+1);
  });
  faces.push('f '+[ids[0],ids[1],ids[2]].join(' '));
  if(ids.length===4) faces.push('f '+[ids[0],ids[2],ids[3]].join(' '));
}
function finish(name,limit){
  const radius=Math.max(...Array.from(vertices.keys(),p=>Math.hypot(...p.split(' '))))*1000;
  if(radius>limit+.001) throw Error(name+' exceeds envelope '+radius);
  save(name+'.obj',['o '+name,...Array.from(vertices.keys(),p=>'v '+p),...uv,...faces,''].join('\n'));
  console.log(name,faces.length,'triangles',radius.toFixed(1),'mm');
  vertices.clear(); faces=[];
}
const pt=(r,a,z)=>[r*cos(a),r*sin(a),z];
const turn=(a,[x,y,z])=>[cos(a)*x-sin(a)*y,sin(a)*x+cos(a)*y,z];
const upright=([x,y,z])=>[x,-z,y];
// Bridge successive cross sections. Closing the radial profile leaves a bore.
function lathe(n,profile,vertical=false,phase=0){
  const point=([r,z],i)=>{
    const p=pt(r,phase+i*tau/n,z);
    return vertical?upright(p):p;
  };
  for(let k=1;k<profile.length;k++) for(let i=0;i<n;i++){
    const a=profile[k-1], b=profile[k], tile=b[2]+(i%2)*(b[3]||0);
    const strip=[point(a,i),point(a,i+1),point(b,i+1),point(b,i)];
    if(!a[0]) strip.shift();
    if(!b[0]) strip.pop();
    face(tile,...strip);
  }
}
// Tapered armor plates with a raised cap, graphite return and illuminated lip.
function plate(a,outline,z,depth,color,edge,vertical=false){
  const center=[0,1].map(j=>outline.reduce((s,p)=>s+p[j],0)/outline.length);
  const ring=(t,h)=>outline.map(p=>{
    const v=turn(a,[...center.map((c,j)=>c+t*(p[j]-c)),h]);
    return vertical?upright(v):v;
  });
  const base=ring(1,z), front=ring(.79,z-depth), back=ring(.84,z+depth);
  for(let i=0;i<outline.length;i++){
    const j=(i+1)%outline.length;
    face(i===1?edge:2,base[i],base[j],front[j],front[i]);
    face(0,back[i],back[j],base[j],base[i]);
  }
  face(color,...front);
  face(1,...back.reverse());
}
function eye(r,d,n,paint,light){
  lathe(n,[[0,d],[.72*r,.76*d,1,1],[r,0,paint,1],[.83*r,-.56*d,1,1],
    [.68*r,-.68*d,light],[.6*r,-.72*d,0],[.35*r,-.9*d,paint,1],
    [.25*r,-.94*d,0],[.17*r,-d,light],[0,-d,15]]);
}
eye(22,22,8,4,5);
plate(Math.PI/2,[[12,-8],[23,-6],[31,0],[23,6]],0,7,5,14);
plate(-Math.PI/2,[[13,-10],[28,-4],[35,0],[24,7]],0,6,2,5);
finish('Mite',52);
for(const sign of [-1,1]){
  plate(0,[[13,9],[40,26],[34,0],[18,-9]].map(([x,y])=>[sign*x,y]),1,5,4,5);
  plate(0,[[15,-8],[34,-6],[29,-23],[14,-16]].map(([x,y])=>[sign*x,y]),2,4,6,7);
}
finish('MiteWings',49);
eye(23,23,10,6,7);
finish('Orbiter',52);
for(let i=0;i<6;i++){
  const a=i*tau/6;
  plate(a,[[19,-5],[42,-18],[47,1],[29,9]],0,7,6,7);
  plate(a,[[28,-4],[39,-10],[43,-1],[32,4]],-8,2,7,14);
}
finish('OrbiterRotor',52);
eye(28,22,6,10,11);
for(const a of [Math.PI/2,-Math.PI/2]) plate(a,[[18,-12],[35,-9],[35,9],[18,12]],0,8,2,11);
finish('Sentinel',52);
for(const sign of [-1,1]){
  const side=p=>p.map(([x,y])=>[sign*x,y]);
  plate(0,side([[17,18],[35,29],[42,-14],[25,-26]]),-2,10,10,11);
  for(let j=-1;j<=1;j++) plate(0,side([[26,j*9-2],[34,j*9],[34,j*9+3],[26,j*9+1]]),-13,1.5,11,14);
}
finish('SentinelJaws',46);
eye(43,32,12,12,13);
for(let i=0;i<4;i++) plate((i+.5)*tau/4,[[31,-8],[50,-9],[50,9],[31,8]],0,10,2,13);
finish('Guardian',88);
for(let i=0;i<8;i++){
  const a=i*tau/8;
  plate(a,[[36,-9],[68,-20],[79,0],[53,16]],0,14,i%2?12:8,13);
  plate(a,[[48,-6],[66,-11],[71,-2],[56,5]],-15,3,i%2?13:9,14);
}
finish('GuardianCrown',81);
lathe(8,[[0,72],[43,20,8,1],[51,5,6,1],[51,-5,14],[43,-20,4,1],[0,-72,5,2]],true);
finish('Prism',74);
lathe(12,[[0,68],[36,52,1,1],[46,37,6,1],[46,30,14],[33,24,2],
  [33,-24,5,2],[46,-30,2],[46,-37,14],[36,-52,6,1],[18,-59,1],[0,-66,15]],true);
for(let i=0;i<6;i++) plate(i*tau/6,[[32,-5],[44,-5],[44,5],[32,5]],0,27,3,2,true);
finish('Reactor',73);
lathe(24,[[38,-3],[79,-3,0],[85,-7,2],[85,-10,7],[75,-14,1,1],[68,-14,5],
  [60,-10,2],[38,-10,0],[38,-3,6]],true);
for(let i=0;i<6;i++) plate(i*tau/6,[[54,-7],[90,-11],[90,11],[54,7]],-13,6,2,7,true);
finish('ReactorDock',96);
