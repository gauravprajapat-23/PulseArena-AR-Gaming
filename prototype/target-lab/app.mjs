import {Round, ROUND, Surface, position, centerRay, distance, targetAt, intersects} from './rules.mjs';
import {renderer} from './render.mjs';

const $ = id => document.getElementById(id);
const display = (id, visible) => { $(id).hidden = !visible; };
const say = (id, text) => { if ($(id).textContent !== text) $(id).textContent = text; };
const notice = text => say('notice', text);
let supported = false;
let current = null;
function availability() {
  $('start').disabled = !supported || !$('confirm').checked || !!current;
  $('practice').disabled = !!current;
}
$('confirm').onchange = availability;
async function probe() {
  try {
    supported = !!(window.isSecureContext && navigator.xr &&
      await navigator.xr.isSessionSupported('immersive-ar'));
  } catch { supported = false; }
  if (!current) notice(supported ? 'Room AR needs a well-lit, textured table.' :
    'Room AR needs an ARCore phone and Chrome over HTTPS or localhost. Screen practice works without a camera.');
  availability();
}
probe();

function begin(practice) {
  const c = { practice, round:new Round(), surface:new Surface(), valid:false,
    state:'scanning', pending:false, stamp:0, lost:false, paused:false, feedback:'' };
  current=c;
  availability();
  $('game').classList.toggle('practice',practice);
  display('field',practice);
  display('dialog',false);
  display('reticle',!practice);
  display('trigger',!practice);
  display('power',false);
  $('pause').disabled=true;
  $('trigger').disabled=true;
  say('trigger','Place');
  say('hint',practice ? 'Screen practice · Tap the prism' : 'Look at a textured, flat table.');
  stats(c);
  return c;
}
function enter() { display('home',false); display('game',true); }
function release(c, message) {
  if (current!==c) return;
  current=null;
  if (c.raf) cancelAnimationFrame(c.raf);
  c.source?.cancel();
  c.anchor?.delete();
  c.render?.free();
  if (c.session && !c.ended) c.session.end().catch(()=>{});
  display('game',false);
  display('home',true);
  $('confirm').checked=false;
  notice(message);
  availability();
}
function exit() {
  if (current) release(current, 'Session ended. Check your play space before starting room AR.');
}
$('exit').onclick=$('quit').onclick=exit;
$('game').addEventListener('beforexrselect',e=>e.preventDefault());
function stats(c) {
  const r=c.round;
  say('points',String(r.score));
  say('seconds',String(Math.ceil((ROUND-r.time)/1000)));
  $('charge').value=r.energy;
}
function stop(c, reason) {
  c.round.pause();
  c.valid=false;
  c.aim=null;
  c.paused=true;
  c.pending=false;
  c.surface.reset();
  $('trigger').disabled=true;
  const done=c.round.state==='finished';
  say('title',done ? 'Round complete' : 'Paused');
  const r=c.round;
  say('detail', done ? (c.practice ? 'Screen practice' : 'Room AR')+' · '+r.score+' points · '+r.hits+' hits from '+r.attempts+' pulses.'
    : reason + (c.practice ? '' : ' Check your space and place the arena again to continue.'));
  say('resume',done ? 'Play again' : c.practice ? 'Resume' : 'Space clear · Recalibrate');
  display('dialog',true);
  $('stats').inert=true;
  $('actions').inert=true;
  $('field').inert=true;
  $('resume').focus();
}
function unfreeze() {
  $('stats').inert=false;
  $('actions').inert=false;
  $('field').inert=false;
}
$('pause').onclick=()=>{ if (current) stop(current,'Round paused.'); };
function interrupted() {
  const c=current;
  if (!c || c.paused || (!c.practice && !c.render)) return;
  stop(c,'Session interrupted.');
}
document.addEventListener('visibilitychange',()=>{if(document.hidden) interrupted();});
window.addEventListener('pagehide',exit);
function practiceSlot(c) {
  const p = targetAt([0,0,0],[1,0,0],c.round.hits);
  $('target').style.left='calc(50% + '+(p[0]/.4)+' * (100% - 80px))';
  $('target').style.top='calc(50% + '+((.17-p[1])/.13)+' * (100% - 80px))';
}
function active(c, now) {
  c.round.tick(now);
  stats(c);
  if(c.round.state!=='playing') {
    stop(c,'Frame tracking was interrupted.');
    return false;
  }
  return true;
}
function fire(c, hit, id) {
  const r=c.round;
  const attempts=r.attempts;
  const points=r.pulse(id,hit);
  if (r.attempts===attempts) return;
  c.feedback=points ? '+'+points : 'Miss';
  c.until=r.time+480;
  stats(c);
  if(c.practice && points) practiceSlot(c);
}
function prompt(c) {
  const r=c.round;
  if (r.energy<10) return 'Recharging…';
  if (c.until>r.time) return c.feedback;
  if (c.practice) return 'Screen practice · Tap the prism';
  return c.aim?.hit ? 'Locked · Pulse now' : 'Turn gently to aim at the prism';
}
function practiceLoop(c) {
  if(current!==c) return;
  if (!c.paused && active(c, performance.now())) say('hint',prompt(c));
  c.raf=requestAnimationFrame(()=>practiceLoop(c));
}
$('practice').onclick=()=>{
  if(current) return;
  const c=begin(true);
  enter();
  unfreeze();
  c.round.start(performance.now());
  $('pause').disabled=false;
  display('power',true);
  practiceSlot(c);
  practiceLoop(c);
};
$('field').onclick=e=>{
  const c=current;
  if(c?.practice && !c.paused && active(c,performance.now()))
    fire(c,$('target').contains(e.target),c.round.hits);
};
$('resume').onclick=()=>{
  const c=current;
  if(!c || !c.paused) return;
  if(c.round.state==='finished') c.round=new Round();
  c.paused=false;
  c.feedback='';
  c.until=0;
  unfreeze();
  display('dialog',false);
  stats(c);
  if(c.practice) {
    c.round.start(performance.now());
    practiceSlot(c);
  } else {
    c.anchor?.delete();
    c.anchor=null;
    c.state='scanning';
    c.surface.reset();
    c.stamp=0;
    c.valid=false;
    $('pause').disabled=true;
    $('trigger').disabled=true;
    $('reticle').classList.remove('locked');
    say('trigger','Place');
    say('hint','Look at a textured, flat table.');
    display('power',false);
  }
};

$('start').onclick=async ()=>{
  if (!supported || !$('confirm').checked || current) return;
  const c=begin(false);
  notice('Starting the camera and AR tracking…');
  try {
    const session=await navigator.xr.requestSession('immersive-ar',{
      requiredFeatures:['hit-test','dom-overlay'],
      optionalFeatures:['anchors'],
      domOverlay:{root:$('game')}
    });
    if(current!==c) { await session.end(); return; }
    c.session=session;
    session.addEventListener('end',()=>{
      c.ended=true;
      release(c,'AR ended. Check your space to begin again.');
    });
    const canvas=document.createElement('canvas');
    canvas.addEventListener('webglcontextlost',()=>release(c,'Graphics interrupted. Restart AR.'));
    const gl=canvas.getContext('webgl',{alpha:true,antialias:true,xrCompatible:true});
    if(!gl) throw Error('Missing WebGL');
    await gl.makeXRCompatible();
    if (current!==c) return;
    c.layer=new XRWebGLLayer(session,gl);
    session.updateRenderState({baseLayer:c.layer});
    c.space=await session.requestReferenceSpace('local');
    const viewer=await session.requestReferenceSpace('viewer');
    c.source=await session.requestHitTestSource({space:viewer});
    if(current!==c) { c.source.cancel(); return; }
    if(!session.domOverlayState || !c.source) throw Error('Missing XR controls');
    c.space.addEventListener('reset',()=>{ if (current===c) interrupted(); });
    session.addEventListener('visibilitychange',()=>{
      if(current===c && session.visibilityState!=='visible') interrupted();
    });
    c.render=renderer(gl);
    enter();
    unfreeze();
    session.requestAnimationFrame(onXRFrame);
  } catch(e) {
    release(c,e.name==='NotAllowedError' ? 'Camera or AR access denied. Check browser permissions to retry.' :
      'Cannot start room AR. Check Google Play Services for AR, browser support and camera permissions.');
  }
};
$('trigger').onclick=()=>{
  const c=current;
  if(!c || c.practice || c.paused || !c.valid || performance.now()-c.stamp>160) return;
  if(c.state==='scanning') c.pending=true;
  else if(c.aim && c.state==='placed' && active(c,performance.now())) {
    fire(c,c.aim.hit,c.aim.id);
    c.aim=null;
  }
};

// Anchor creation starts only inside the active XR frame that produced the hit.
function place(c, result, matrix, eye, camera) {
  const x=camera[0], z=camera[2], len=Math.hypot(x,z);
  if(len<.1) return;
  c.right=[x/len,0,z/len];
  c.base=position(matrix);
  c.initialEye=eye;
  c.state='placed';
  c.aim=null;
  c.round.start(performance.now());
  $('pause').disabled=false;
  say('trigger','Pulse');
  display('power',true);
  if (typeof result.createAnchor==='function' &&
      (!c.session.enabledFeatures || c.session.enabledFeatures.includes('anchors'))) {
    const reference=c.base;
    result.createAnchor().then(anchor=>{
      if (current===c && !c.paused && c.base===reference) c.anchor=anchor;
      else anchor.delete();
    }).catch(()=>{}); // Keep the hit pose in local reference space when anchors are unavailable.
  }
}
function onXRFrame(_, frame) {
  const c=current;
  if(!c || c.session!==frame.session) return;
  try {
    const session=c.session;
    session.requestAnimationFrame(onXRFrame);
    const now=performance.now();
    const pose=frame.getViewerPose(c.space);
    const show=(center,placed=false,locked=false)=>c.render.draw(c.layer,pose,center,placed,c.round.time,locked);
    if(c.paused) return show(null);
    if(!pose || !pose.views.length || pose.emulatedPosition || session.visibilityState!=='visible') {
      if(c.state==='placed') stop(c,'Tracking lost.');
      c.valid=c.pending=false;
      c.surface.reset();
      $('trigger').disabled=true;
      say('hint','Waiting for room tracking…');
      return show(null);
    }
    const camera=pose.transform.matrix;
    const eye=position(camera);
    c.stamp=now;
    if(c.state==='scanning') {
      const result=frame.getHitTestResults(c.source)[0];
      const m=result?.getPose(c.space)?.transform.matrix;
      c.valid=c.surface.observe(m,eye,now);
      $('trigger').disabled=!c.valid;
      say('hint',c.valid ? 'Table found · Place the arena' : 'Hold steady over a flat, textured table');
      if (c.valid && c.pending) place(c,result,m,eye,camera);
      c.pending=false;
      return show(c.surface.base,false,c.valid);
    }
    const base=c.anchor ? frame.getPose(c.anchor.anchorSpace,c.space) : null;
    if((c.anchor && (!base || base.emulatedPosition)) || distance(eye,c.initialEye)>.45 ||
        (base && distance(c.base,position(base.transform.matrix))>.15)) {
      stop(c,'Room alignment changed.');
      return show(null);
    }
    if(!active(c,now)) return show(null);
    const center=targetAt(base ? position(base.transform.matrix) : c.base,c.right,c.round.hits);
    const view=pose.views[0];
    const hit=intersects(position(view.transform.matrix),centerRay(view),center);
    c.valid=true;
    c.aim={hit,id:c.round.hits};
    $('reticle').classList.toggle('locked',hit);
    $('trigger').disabled=c.round.energy<10 || c.round.time-c.round.lastShot<400;
    say('hint',prompt(c));
    show(center,true,hit);
  } catch {
    release(c,'Tracking or rendering stopped. Restart AR to recalibrate.');
  }
}
