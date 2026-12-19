// All distances are metres and all times are monotonic milliseconds.
export const ROUND = 60_000;
export const RADIUS = 0.074;
export const GAP = 500;
const slots = [
  [0, .16, 0], [-.15, .21, .02], [.16, .13, -.02], [-.09, .12, -.04],
  [.095, .22, .01], [0, .13, .04], [.18, .17, -.02], [-.17, .14, .01]
];

export const distance = (a, b) => Math.hypot(a[0]-b[0], a[1]-b[1], a[2]-b[2]);
export const position = m => [m[12],m[13],m[14]];
// The optical centre can differ from the centre of the phone display.
// Unproject the centre reticle through the asymmetric XR view frustum.
export function centerRay(view) {
  const p = view.projectionMatrix;
  const m = view.transform.matrix;
  const x = p[8] / p[0], y = p[9] / p[5];
  return [0,1,2].map(i=>x*m[i]+y*m[4+i]-m[8+i]);
}

export function targetAt(base, right, index) {
  const [x,y,z] = slots[index % slots.length];
  return [base[0]+x*right[0]-z*right[2], base[1]+y, base[2]+x*right[2]+z*right[0]];
}

// Test the aim ray only against the current virtual sphere.
export function intersects(eye, ray, center) {
  const [x,y,z] = center.map((v,i)=>v-eye[i]);
  const t = (x*ray[0]+y*ray[1]+z*ray[2])/Math.hypot(...ray);
  return t > 0 && x*x+y*y+z*z-t*t <= RADIUS*RADIUS;
}

export class Surface {
  reset() { this.base = null; this.ready = false; this.last = null; }
  observe(hit, eye, now) {
    if (!hit || hit[5] < .94 || !Number.isFinite(hit[5])) {
      this.reset();
      return false;
    }
    const p = position(hit);
    const range = distance(p, eye);
    if (!(range >= .65 && range <= 2.25)) {
      this.reset();
      return false;
    }
    if (!this.base || distance(p,this.base) > .04 || now-this.last > 200) {
      this.base = p;
      this.since = now;
    }
    this.last = now;
    this.ready = now-this.since >= 350;
    return this.ready;
  }
}

export class Round {
  constructor() {
    this.time = 0;
    this.hits = 0;
    this.attempts = 0;
    this.streak = 0;
    this.score = 0;
    this.energy = 100;
    this.lastShot = -Infinity;
    this.state = 'ready';
  }
  start(now) {
    if (this.state !== 'ready' && this.state !== 'paused') return;
    this.last = now;
    this.state = 'playing';
  }
  pause() {
    if (this.state === 'playing') this.state = 'paused';
  }
  tick(now) {
    if (this.state !== 'playing') return;
    const delta = now - this.last;
    if (!Number.isFinite(delta) || delta > GAP || delta < 0) {
      this.pause();
      return;
    }
    this.last = now;
    this.time = Math.min(ROUND, this.time+delta);
    const regen = Math.min(delta, Math.max(0,this.time-this.lastShot-1500));
    this.energy = Math.min(100, this.energy+regen*.015);
    if (this.time >= ROUND) this.state = 'finished';
  }
  pulse(targetId, hit) {
    if (this.state !== 'playing' || targetId !== this.hits ||
        this.time-this.lastShot < 400 || this.energy < 10) return 0;
    this.lastShot = this.time;
    this.energy -= 10;
    this.attempts++;
    this.streak = hit ? this.streak+1 : 0;
    if (!hit) return 0;
    this.hits++;
    const points = Math.min(200, 100+25*(this.streak-1));
    this.score += points;
    return points;
  }
}
