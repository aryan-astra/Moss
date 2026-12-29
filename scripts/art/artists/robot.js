import { gripWeights } from './bears.js';
import { contactPoint } from './footing.js';
import { hasPawTarget, pawStep } from './gait.js';
import { tint } from './look.js';
import { clearFace, limitReach, localHand, rise } from './reach.js';
import { arc, cream, honey, ink, oval, paint, sides, unit, wash } from './visitorart.js';
import { wallHold } from './visitors.js';
import { garment, mitten, sleeve } from './wardrobe.js';

const { abs, atan2, cos, hypot, max, min, PI, sin, sqrt } = Math;
const mix = (a,b,t) => a + (b-a)*t;

function enamel(look = {}) {
  const silver = color => tint(color,look.coatColor,'#c9d6ec');
  const red = color => tint(color,look.earColor,'#e33943');
  return {
    light: silver('#f8fdff'), coat: silver('#c9d6ec'), shade: silver('#7585a9'), steel: silver('#455574'),
    glow: red('#ff9581'), red: red('#e33943'), rust: red('#8d1939'), cap: look.earSize || 1,
    iris: look.eyeColor || '#419bc5', size: look.eyeSize || 1,
  };
}

function panel(c,x,y,w,h,r,color,line) {
  c.beginPath();
  c.roundRect(x,y,w,h,r);
  paint(c,color,line);
}

// The metal rim stays circular when the shutters meet behind the glass.
function lens(c,v,side) {
  const { p,d,eyes,x,z,rest } = v;
  const depth = z - .55*side*x;
  if (depth <= -.14) return;
  const visible = unit((depth+.14)*2.25);
  const width = visible*(.66+.34*max(0,z));
  const shut = unit(max(rest,p.blink,p.purr*.93));
  c.save();
  const center = x*8.7 + side*5.51*(.22+.78*max(0,z));
  c.translate(center*mix(.76,1,visible), -.25 - side*x*.67);
  c.scale(width,.72+.28*visible);
  oval(c,0,.52,5.41,5.65,d.steel,.81);
  oval(c,0,0,5.32,5.39,wash(c,-5,5,'#fff',d.shade,d.light),.52);
  oval(c,0,0,4.38,4.47,wash(c,-4,4,d.shade,'#fff',d.coat),.57);
  c.save();
  c.clip();
  const r = (eyes ? 3.36 : 3.11)*d.size;
  c.save();
  c.translate(1.22*p.gazeX-.22*side,.93*p.gazeY);
  c.scale(r,r);
  if (eyes) eyes(c,p,d.iris);
  else {
    oval(c,0,0,1,1,wash(c,-1,1,ink,d.iris,'#9defff'),.17);
    oval(c,0,-.1,.75,.78,'#11142b');
    oval(c,-.34,-.48,.31,.27,'#fff');
    oval(c,.44,.39,.13,.13,cream);
  }
  c.restore();
  if (shut) {
    const edge = .43*shut, bend = (p.purr ? -2.6 : 2.2)*shut;
    for (const s of sides) {
      const y = edge+s*5.4*(1-shut);
      c.beginPath();
      c.moveTo(-5,6*s);
      c.lineTo(-5,y);
      c.quadraticCurveTo(0,y+bend,5,y);
      c.lineTo(5,6*s);
      paint(c,wash(c,-4,4,d.light,d.coat,d.shade),.66);
    }
  }
  oval(c,-2.42,-2.75,1.62,.59,'#ffffffb5',0,-.68);
  c.restore();
  c.restore();
}

function chassis(c,v) {
  const { p,d,hx,hy,roll,x,z,beat,rest } = v;
  const w = 12.94 - 2.93*x*x;
  const talk = p.action === 'speak' ? .55+.45*sin(p.time*17) : p.speech || p.yawn || 0;
  c.save();
  c.translate(hx,hy);
  c.rotate(roll);
  c.anchor('head',0,0,w,x);
  // The jet takes the load as the second boot lifts. Keep its tip at the
  // floor while the chassis leans so the cast follows the hovering robot.
  if (v.hover) {
    c.save();
    c.translate(0,7);
    c.rotate(-roll);
    c.scale(1,v.hover);
    const pulse = sin(p.time*19);
    const end = max(4,-hy-7*cos(roll)-.45+.35*pulse);
    c.beginPath();
    c.moveTo(-3,0);
    c.quadraticCurveTo(-3.32,.58*end,0,end);
    c.quadraticCurveTo(3.32,.58*end,3,0);
    paint(c,wash(c,0,end,'#f4ffff','#63f8ec','#2190df'),.73);
    oval(c,0,.39*end,1.32,(.31+.05*pulse)*end,'#efffff');
    panel(c,-4.5,-.6,9,3.22,1.52,wash(c,0,2.62,d.coat,d.steel,d.shade),.74);
    c.restore();
  }
  if (p.outfit && p.outfit !== 3) garment(c,p,0,8.42,w*.91,5.4,0,z);
  // The ruby lamp on the crown rocks on its spring with the beat.
  c.save();
  c.translate(-1.6*x,-6.36-beat*.83);
  c.scale(d.cap*(1-.27*x*x),d.cap);
  oval(c,0,-.45,5.61,3.06,wash(c,-3.6,.6,d.glow,d.red,d.rust),.91);
  oval(c,-1.73,-2.23,1.63,.56,'#fff6dc',0,-.22);
  if (beat) oval(c,.43,-1.57,2.44*beat,1.45*beat,'#ffeb91');
  c.restore();
  panel(c,-w,-7.24,2*w,15.25,5.42,wash(c,-7,8,d.light,d.coat,d.steel),1.04);
  panel(c,-w+.76,-6.64,2*w-1.52,12.85,4.73,wash(c,-7,7,d.light,d.shade,d.coat));
  arc(c,'#fff',.74,-w+2,-3.63,-w+3.32,-6.51,-w+8,-5.92);
  if (z < 0) {
    c.save();
    c.translate(-x*7.52,.45);
    c.scale(-z,1);
    panel(c,-7.14,-4.72,14.28,9.44,2.81,d.shade,.56);
    for (const i of [-1,0,1]) panel(c,-4.6,i*2.43-.61,9.2,1.22,.61,d.steel);
    oval(c,5.64,2.31,.66,.68,rest ? honey : '#76ffda');
    c.restore();
  }
  if (z > 0) {
    c.save();
    c.translate(x*8.76,5.81);
    c.scale(z,1);
    if (talk) {
      panel(c,-3.54,-.84,7.08,1.68,1,ink);
      for (let i=-2; i<=2; i++) {
        const a = .15+.62*talk*(1-.29*abs(i));
        panel(c,1.14*i-.35,-a,.7,2*a,.28,'#94ffe8');
      }
    } else arc(c,ink,.65,-1.86,-.49,0,1.36+1.12*p.purr,1.86,-.49);
    c.restore();
  }
  lens(c,v,x > 0 ? 1 : -1);
  lens(c,v,x > 0 ? -1 : 1);
  if (p.outfit === 3) garment(c,p,0,10.1,w*.93,6.65,0,z);
  c.restore();
}

function boot(c,p,leg) {
  const { tx,ty,angle } = leg;
  c.save();
  c.translate(tx,ty);
  c.rotate(angle);
  if (p.mittens) mitten(c,p,0,0,4.47);
  else {
    panel(c,-3.13,-5.08,6.26,3.93,1.6,wash(c,-5,-2,cream,honey,'#ac5e30'),.76);
    panel(c,-4.85,-3.86,9.7,7.78,3.37,wash(c,-4,4,'#fff',cream,'#ca9056'),.91);
    arc(c,'#93542d',.69,-4.37,2.21,0,3.48,4.37,2.21);
    arc(c,'#fff',.88,-3.64,-1.42,-3.26,-2.85,-1.24,-2.92);
    for (const s of sides) arc(c,'#bc8149',.46,1.38*s,2.67,1.51*s,1.54,1.37*s,1.01);
  }
  c.restore();
}

function piston(c,v,x,y,u,w,r,upper) {
  const { d,p } = v;
  const length = hypot(u-x,w-y);
  c.save();
  c.translate(x,y);
  c.rotate(atan2(x-u,w-y));
  panel(c,-r,-.1,2*r,length+.2,.83,wash(c,0,length+.2,d.red,d.rust,d.red),.74);
  arc(c,d.glow,.61,-.48*r,0,-.48*r,.5*length,-.48*r,length);
  if (upper && p.outfit) sleeve(c,p,0,0,r,length);
  c.restore();
}

function leg(c,v,a) {
  const { sx,sy,kx,ky,tx,ty } = a;
  const { d } = v;
  piston(c,v,sx,sy,kx,ky,1.84,true);
  piston(c,v,kx,ky,tx,ty,1.39);
  for (const [x,y,r] of [[sx,sy,3.06],[kx,ky,2.42]]) {
    oval(c,x,y,r,r,wash(c,y-r,y+r,d.glow,d.red,d.rust),.78);
    oval(c,x,y,r*.49,r*.49,wash(c,y-1,y+1,cream,honey,'#b65629'),.52);
    oval(c,x-.35,y-.47,.51,.43,'#fff');
  }
}

// The same two grippers walk, wave and catch. Project their sockets with
// the head and let the knee fold as the chassis settles over a planted sole.
function poseLeg(v,s) {
  const { p,hx,hy,x,z,walk,rest,roll,hit,aimed } = v;
  const side = s*z, near = -s*x;
  const [reach,weight] = p.side && s !== p.side ? [0,0] : gripWeights(p,s);
  const strike = reach*hit;
  const wave = p.action === 'wave' && s === (p.side || 1) ? p.paw : 0;
  const dance = p.action === 'dance' ? p.paw*(.5+.5*s*sin(.5*p.stride)) : 0;
  const wind = p.action === 'wave' || p.action === 'dance' ? 0 : reach*max(0,p.paw-hit)*(1-p.climb);
  const raised = max(wave,dance,p.stretch*.66,wind);
  const open = max(raised,strike);
  const socket = 12.36*side, drop = .94+1.11*near;
  const sx = hx + socket*cos(roll)-drop*sin(roll);
  const sy = hy + socket*sin(roll)+drop*cos(roll);
  const step = pawStep(p.stride+(s > 0 ? PI : 0),p.strideDistance || 24,.5-.13*p.sprint);
  const stride = step.forward*walk;
  const lift = max(p.jump,p.lift,p.curl,walk*step.lift,p.climb,open);
  const seated = p.action === 'wake' ? p.sit : p.action === 'sit' || p.action === 'sleep' || p.action === 'yawn' ? 1 : 0;
  const spread = mix(13.18+1.27*rest,7.2,seated);
  let tx = spread*side + x*(1.5+stride) + 2.12*s*x*x*(1-walk);
  let ty = -3.92 + 2.26*near + .62*z*stride - 5.94*lift;
  [tx,ty] = contactPoint(p,0,s,tx,ty,lift,1,open > 0);
  let loaded = false;
  if (p.climb) {
    const grip = wallHold(v,s,false);
    tx = mix(tx,grip.x,p.climb);
    ty = mix(ty,grip.y,p.climb);
    loaded = grip.planted;
  }
  if (raised) {
    const sweep = wave ? p.sweep ?? sin(p.time*14) : s*sin(p.stride);
    const [u,w] = localHand(p,s,sx,sy,10+3*sweep,17+2*sweep,-10+2.5*sweep);
    [tx,ty] = clearFace(sx,sy,mix(tx,u,raised),mix(ty,w,raised),24,hx,hy,16,12);
  }
  if (strike) {
    let [u,w] = aimed ? [p.aimX,p.aimY-18] : localHand(p,s,sx,sy,7,14,1);
    if (!p.side && aimed) {
      const join = gripWeights(p,-s)[0];
      const angle = atan2(u-hx,max(6,abs(w-hy)));
      u += s*3.41*cos(angle)*join;
      w += s*3.41*sin(angle)*join;
    }
    [tx,ty] = limitReach(sx,sy,mix(tx,u,strike),mix(ty,w,strike),33);
  }
  const dx = tx-sx, dy = ty-sy, length = max(2,hypot(dx,dy));
  const flex = sqrt(max(0,121-length*length*.25));
  const bend = flex*((.78*side-.92*x)*dy-.6*dx)/(length*length);
  const kx = (sx+tx)*.5 + dy*bend;
  const ky = (sy+ty)*.5 - dx*bend;
  const angle = .24*walk*step.roll*x + wave*.54*(p.sweep ?? sin(p.time*14)) + .32*strike*s;
  return { sx,sy,kx,ky,tx,ty,angle,loaded,weight,open,pressure: 1-lift,far: near < -.22 || strike > 0 };
}

export function drawRobot(c,p,eyes,pet) {
  const yaw = p.facing+.11*p.turn+.1*(p.gazeY*cos(p.facing)-p.gazeX*sin(p.facing));
  const x = cos(yaw), z = sin(yaw), beat = p.beat || 0;
  const rest = max(p.sleep,p.curl,.06*(p.doze || 0)), walk = p.travel*(1-rest);
  const aimed = hasPawTarget(p), hit = max(p.attack,p.drag);
  const wall = p.wallSide || p.side || 1;
  const stride = walk*sin(p.stride), breath = sin(p.time*2.36);
  // Leave the grippers in pointer space. When a catch goes over the crown,
  // duck under it, then extend the leg pistons for the last part of the lift.
  const above = aimed ? unit((-p.aimY-2)/10) : 0;
  const dodge = aimed ? hit*unit((19-abs(p.aimX))/11) : 0;
  const bend = 4*above*(1-above);
  const lean = aimed ? hit*p.aimX/4 - 12*dodge*bend*max(-1,min(1,1+p.aimX/4)) : 0;
  const wave = p.action === 'wave' ? p.paw*(p.side || 1) : 0;
  const hx = mix(lean+1.63*x*p.push+.83*p.turn+1.23*z*stride-3.67*z*wave,wall*1.5,p.climb);
  const hy = -23.82+.48*breath+1.31*walk*cos(2*p.stride)+10.56*rest+(p.nod || 0)
    + dodge*mix(-6.29,11.86,above) - 8*rise(p) - 1.67*p.stretch + 1.17*p.purr - 1.24*beat;
  const roll = p.tilt+.13*rest+.061*stride-.062*z*wave;
  const v = { p,eyes,x,z,d:enamel(p.look),hx,hy,beat,roll,rest,walk,aimed,hit,wall };
  const legs = sides.map(s => poseLeg(v,s));
  v.hover = min(legs[0].open,legs[1].open);
  c.lineJoin = c.lineCap = 'round';
  for (const a of legs) if (a.far) leg(c,v,a);
  chassis(c,v);
  for (const a of legs) if (!a.far) leg(c,v,a);
  for (const a of legs) if (a.far) boot(c,p,a);
  for (const a of legs) if (!a.far) boot(c,p,a);
  for (const a of legs) c.anchor('foot',a.tx,a.ty+3.92,a.pressure);
  const [first,next] = legs[0].loaded || (!legs[1].loaded && legs[0].weight > legs[1].weight)
    ? legs : [legs[1],legs[0]];
  const share = first.loaded ? 0 : min(next.weight/(first.weight+next.weight),3.4/max(1,hypot(next.tx-first.tx,next.ty-first.ty)));
  c.anchor('paw',mix(first.tx,next.tx,share),mix(first.ty,next.ty,share),0);
}
