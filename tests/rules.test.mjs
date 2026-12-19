import test from 'node:test';
import assert from 'node:assert/strict';
import {Round,Surface,position,centerRay,intersects,targetAt,ROUND} from '../prototype/target-lab/rules.mjs';
import {geometry} from '../prototype/target-lab/render.mjs';

const matrix = (y=1,d=1) => [1,0,0,0,0,y,0,0,0,0,1,0,0,0,-d,1];
const eye=[0,0,0];
function run() { const r=new Round(); r.start(0); return r; }
function advance(r,ms) {
  for(let i=0;i<ms;i+=100) r.tick(r.last+Math.min(100,ms-i));
}
test('room reference survives a change in viewing direction',()=>{
  const base=position(matrix());
  const target=targetAt(base,[1,0,0],0);
  assert.deepEqual(target,[0,.16,-1]);
  assert.equal(intersects(eye,centerRay({projectionMatrix:matrix(),transform:{matrix:matrix()}}),target),false);
  assert.equal(intersects(eye,target,target),true);
  assert.equal(intersects(eye,[0,0,1],base),false);
  assert.equal(intersects(eye,[0,0,0],base),false);
  assert.equal(intersects(eye,[0,0,-1],[.075,0,-1]),false);
});
test('off-centre mobile projection aims at the visible reticle',()=>{
  const p=matrix();
  p[8]=.16;
  p[9]=-.11;
  const ray=centerRay({projectionMatrix:p,transform:{matrix:matrix()}});
  assert.equal(intersects(eye,ray,[.16,-.11,-1]),true);
  assert.equal(intersects(eye,ray,[0,0,-1]),false);
});
test('targets use local arena orientation and stay within the tabletop footprint',()=>{
  for (let i=0;i<40;i++) {
    const [x,y,z]=targetAt(eye,[0,0,1],i);
    assert.ok(Math.abs(x)<=.04 && Math.abs(z)<=.18 && y>=.12 && y<=.22);
    assert.deepEqual(targetAt(eye,[0,0,1],i+8),[x,y,z]);
  }
});
test('no placement on missing, distant, wall, too close or invalid poses',()=>{
  for (const m of [null,matrix(0),matrix(-1),matrix(1,3),matrix(1,.1),matrix(NaN),matrix(1,NaN)]) {
    const s=new Surface();
    for(let t=0;t<1000;t+=50) assert.equal(s.observe(m,eye,t),false);
  }
});
test('placement requires consecutive stable frames, resets on drift and long gaps',()=>{
  const s=new Surface();
  for (const t of [0,100,200,300]) assert.equal(s.observe(matrix(),eye,t),false);
  assert.equal(s.observe(matrix(),eye,350),true);
  assert.equal(s.observe(matrix(1,1.1),eye,400),false);
  assert.equal(s.observe(matrix(1,1.1),eye,750),false);
  assert.equal(s.observe(null,eye,800),false);
});
test('one pulse per target and no rapid duplicate events',()=>{
  const r=run();
  assert.equal(r.pulse(0,true),100);
  assert.equal(r.pulse(1,true),0);
  advance(r,400);
  assert.equal(r.pulse(0,true),0);
  assert.equal(r.pulse(1,true),125);
  assert.equal(r.score,225);
  assert.equal(r.energy,80);
});
test('streak capped at 2x and misses break the streak',()=>{
  const r=run();
  for (const points of [100,125,150,175,200,200]) {
    assert.equal(r.pulse(r.hits,true),points);
    advance(r,400);
  }
  assert.equal(r.pulse(r.hits,false),0);
  advance(r,400);
  assert.equal(r.pulse(r.hits,true),100);
  assert.equal(r.attempts,8);
});
test('recharge waits 1.5 seconds after final shot and caps at 100',()=>{
  const r=run();
  for (let i=0;i<10;i++) { r.pulse(i,true); if(i<9) advance(r,400); }
  assert.equal(r.energy,0);
  advance(r,1500);
  assert.equal(r.pulse(10,true),0);
  advance(r,1000);
  assert.equal(r.energy,15);
  advance(r,7000);
  assert.equal(r.energy,100);
});
test('lost frames pause and do not charge for background time',()=>{
  const r=run();
  advance(r,500);
  r.tick(1200);
  assert.equal(r.state,'paused');
  assert.equal(r.time,500);
  assert.equal(r.pulse(0,true),0);
  r.start(50000);
  advance(r,100);
  assert.equal(r.time,600);
  r.tick(50099);
  assert.equal(r.state,'paused');
});
test('round ends exactly at 60 seconds, replay is isolated',()=>{
  const r=run();
  r.pulse(0,true);
  advance(r,ROUND-1);
  assert.equal(r.state,'playing');
  r.tick(ROUND);
  assert.equal(r.state,'finished');
  assert.equal(r.pulse(1,true),0);
  r.start(ROUND+200);
  assert.equal(r.state,'finished');
  assert.equal(run().score,0);
});
test('ring and prism geometry have finite, interleaved triangle data',()=>{
  for (const placed of [true,false]) for(const locked of [true,false]) {
    const v=geometry(placed,2,locked);
    assert.ok(v.length>0 && v.length%18===0 && v.every(Number.isFinite));
    if(!placed) for(let i=1;i<v.length;i+=6) assert.equal(Math.abs(v[i]),0);
  }
});
