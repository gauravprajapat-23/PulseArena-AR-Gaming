// XR supplies a calibrated projection and the view transform for each eye.
export const vertex = `
attribute vec3 point;
attribute vec3 shade;
uniform mat4 projection, view;
uniform vec3 origin;
varying vec3 tint;
void main() {
  tint = shade;
  gl_Position = projection * view * vec4(point + origin, 1.0);
}`;
export const fragment = `
precision mediump float;
varying vec3 tint;
void main() { gl_FragColor = vec4(tint,1.0); }`;

const mint = [.24,1,.83], sky = [.41,.79,1], ink = [.04,.24,.47], gold = [1,.71,.23];
const tau = Math.PI*2;
export function geometry(placed, t, locked) {
  const data = [];
  function face(a,b,c,color) {
    data.push(...a,...color,...b,...color,...c,...color);
  }
  // Segmented landing ring and two oblique orbits around a faceted crystal.
  function band(radius,width,parts,tilt,spin,color) {
    const onBand = (a,r)=>[r*Math.cos(a),r*Math.sin(a)*Math.sin(tilt),r*Math.sin(a)*Math.cos(tilt)];
    for(let i=0;i<parts;i++) {
      if(i%10===0) continue;
      const a=i*tau/parts+spin,b=(i+1)*tau/parts+spin;
      const p=onBand(a,radius),q=onBand(a,radius-width);
      const s=onBand(b,radius),u=onBand(b,radius-width);
      face(p,s,q,color);
      face(q,s,u,color);
    }
  }
  if (!placed) {
    band(.105,.008,60,0,0,locked ? mint : gold);
    band(.081,.003,60,0,.12,sky);
  } else {
    const rim = i=>[.053*Math.cos(i*tau/6+t),0,.053*Math.sin(i*tau/6+t)];
    for (let i=0;i<6;i++) {
      face([0,.073,0],rim(i),rim(i+1),[sky,mint,[.14,.74,.86]][i%3]);
      face([0,-.073,0],rim(i+1),rim(i),[ink,[.08,.43,.66],[.27,.33,.90]][i%3]);
    }
    band(.078,.004,60,1.1,t*.45,locked ? gold : mint);
    band(.084,.003,60,-.83,-t*.55,locked ? gold : sky);
  }
  return new Float32Array(data);
}

export function renderer(gl) {
  function compile(type, source) {
    const shader = gl.createShader(type);
    gl.shaderSource(shader,source);
    gl.compileShader(shader);
    if (!gl.getShaderParameter(shader,gl.COMPILE_STATUS)) throw Error('Shader compilation failed');
    return shader;
  }
  const program=gl.createProgram();
  for (const [type,source] of [[gl.VERTEX_SHADER,vertex],[gl.FRAGMENT_SHADER,fragment]]) {
    const shader=compile(type,source);
    gl.attachShader(program,shader);
    gl.deleteShader(shader);
  }
  gl.linkProgram(program);
  if(!gl.getProgramParameter(program,gl.LINK_STATUS)) throw Error('Renderer link failed');
  gl.useProgram(program);
  const buffer=gl.createBuffer();
  gl.bindBuffer(gl.ARRAY_BUFFER,buffer);
  for (const [attribute,offset] of [['point',0],['shade',12]]) {
    const loc=gl.getAttribLocation(program,attribute);
    gl.enableVertexAttribArray(loc);
    gl.vertexAttribPointer(loc,3,gl.FLOAT,false,24,offset);
  }
  const uniform=name=>gl.getUniformLocation(program,name);
  const projection=uniform('projection'),view=uniform('view'),origin=uniform('origin');
  gl.enable(gl.DEPTH_TEST);
  gl.clearColor(0,0,0,0);
  return {
    draw(layer, pose, center, placed, time, locked) {
      gl.bindFramebuffer(gl.FRAMEBUFFER,layer.framebuffer);
      gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
      if (!center || !pose) return;
      const verts=geometry(placed,time/1100,locked);
      gl.bufferData(gl.ARRAY_BUFFER,verts,gl.DYNAMIC_DRAW);
      gl.uniform3fv(origin,center);
      for (const eye of pose.views) {
        const v=layer.getViewport(eye);
        gl.viewport(v.x,v.y,v.width,v.height);
        gl.uniformMatrix4fv(projection,false,eye.projectionMatrix);
        gl.uniformMatrix4fv(view,false,eye.transform.inverse.matrix);
        gl.drawArrays(gl.TRIANGLES,0,verts.length/6);
      }
    },
    free() { gl.deleteBuffer(buffer); gl.deleteProgram(program); }
  };
}
