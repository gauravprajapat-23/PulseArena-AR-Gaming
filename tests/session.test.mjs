// Browser boundary tests with synthetic poses. No camera or device is involved.
import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
const markup=readFileSync(new URL('../prototype/target-lab/index.html',import.meta.url),'utf8');
const nodes={};
for(const [,id] of markup.matchAll(/ id="([^"]+)"/g)){
  nodes[id]=Object.assign(new EventTarget(),{
    classList:{toggle(){},remove(){}},style:{},focus(){},
    contains(e){return e===this;}
  });
}
const el=id=>nodes[id];
let clock=0,scheduled=null,session=null,denied=false;
const frames=[];
const gl=new Proxy({
  getShaderParameter:()=>true,getProgramParameter:()=>true,
  createShader:()=>({}),createProgram:()=>({}),createBuffer:()=>({}),
  drawArrays:(_mode,_start,count)=>frames.push(count)
},{get:(o,k)=>k in o ? o[k] : ()=>{}});
globalThis.window=Object.assign(new EventTarget(), {isSecureContext:true});
globalThis.document=Object.assign(new EventTarget(),{
  getElementById:el, createElement:()=>Object.assign(new EventTarget(),{getContext:()=>gl})
});
globalThis.requestAnimationFrame=fn=>{ scheduled=fn; return 1; };
globalThis.cancelAnimationFrame=()=>{ scheduled=null; };
globalThis.performance={now:()=>clock};
globalThis.XRWebGLLayer=class { getViewport(){return {x:0,y:0,width:800,height:360};} };
const matrix=(y,z)=>[1,0,0,0,0,1,0,0,0,0,1,0,0,y,z,1];
let anchorRemoved=0;
class Session extends EventTarget {
  visibilityState='visible';
  domOverlayState={type:'screen'};
  space=new EventTarget();
  requestReferenceSpace(){return this.space;}
  updateRenderState(){}
  requestHitTestSource(){return {cancel(){}};}
  requestAnimationFrame(cb){this.next=cb;}
  end(){this.dispatchEvent(new Event('end')); return Promise.resolve();}
  frame({valid=true,plane=true,y=.16,z=0}={}) {
    clock+=50;
    const view={transform:{matrix:matrix(y,z),inverse:{matrix:matrix(-y,-z)}},projectionMatrix:matrix(0,0)};
    const planePose={transform:{matrix:matrix(0,-1)}};
    this.next(clock,{
      session:this,
      getViewerPose:()=>valid ? {transform:{matrix:matrix(y,z)},views:[view]} : null,
      getPose:()=>planePose,
      getHitTestResults:()=>plane ? [{getPose:()=>planePose,createAnchor:async()=>({
        anchorSpace:{},delete:()=>anchorRemoved++
      })}] : []
    });
  }
}
Object.defineProperty(globalThis,'navigator',{value:{xr:{
  isSessionSupported:async type=>type==='immersive-ar',
  requestSession:async (type,opts)=>{
    assert.equal(type,'immersive-ar');
    assert.deepEqual(opts.requiredFeatures,['hit-test','dom-overlay']);
    if(denied) throw new DOMException('no','NotAllowedError');
    session=new Session();
    return session;
  }
}},configurable:true});
await import('../prototype/target-lab/app.mjs');
function confirm() { el('confirm').checked=true; el('confirm').onchange(); }
async function place() {
  for(let i=0;i<8;i++) session.frame();
  assert.equal(el('trigger').disabled,false);
  el('trigger').onclick();
  session.frame();
  await Promise.resolve();
  session.frame();
  assert.equal(el('trigger').textContent,'Pulse');
}
test('requires safety confirmation and handles permission refusal',async()=>{
  assert.equal(el('start').disabled,true);
  await el('start').onclick();
  assert.equal(session,null);
  confirm();
  denied=true;
  await el('start').onclick();
  assert.match(el('notice').textContent,/denied/);
  assert.equal(el('confirm').checked,false);
  denied=false;
});
test('simulated room placement, hit, tracking loss, recalibration, displacement, exit',async()=>{
  confirm();
  await el('start').onclick();
  session.frame({plane:false});
  assert.equal(el('trigger').disabled,true);
  await place();
  assert.ok(frames.some(count=>count>0));
  el('trigger').onclick();
  el('trigger').onclick();
  assert.equal(el('points').textContent,'100');
  session.frame({valid:false});
  assert.equal(el('dialog').hidden,false);
  assert.equal(el('trigger').disabled,true);
  const before=el('seconds').textContent;
  clock+=10000;
  el('resume').onclick();
  assert.equal(el('trigger').disabled,true);
  await place();
  assert.equal(el('seconds').textContent,before);
  session.frame({z:.6});
  assert.match(el('detail').textContent,/alignment/);
  el('quit').onclick();
  assert.equal(el('game').hidden,true);
  assert.equal(anchorRemoved,2);
});
test('reference reset and session end require a new placement',async()=>{
  confirm();
  await el('start').onclick();
  await place();
  session.space.dispatchEvent(new Event('reset'));
  assert.equal(el('dialog').hidden,false);
  await session.end();
  assert.equal(el('home').hidden,false);
  assert.equal(el('confirm').checked,false);
});
test('screen practice is separate, scores, pauses, finishes and replays',()=>{
  el('practice').onclick();
  assert.equal(el('field').hidden,false);
  el('field').onclick({target:el('target')});
  assert.equal(el('points').textContent,'100');
  el('pause').onclick();
  clock+=5000;
  scheduled();
  el('resume').onclick();
  for(let i=0;i<600;i++){ clock+=100; scheduled(); }
  assert.equal(el('title').textContent,'Round complete');
  assert.match(el('detail').textContent,/100 points/);
  el('resume').onclick();
  assert.equal(el('points').textContent,'0');
  assert.equal(el('seconds').textContent,'60');
  el('exit').onclick();
  assert.equal(scheduled,null);
});
