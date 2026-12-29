import { hasPawTarget, pawStep } from './gait.js';
import { contactPoint } from './footing.js';
import { clearFace, limitReach, localHand, rise } from './reach.js';
import { gripWeights } from './bears.js';
import { garment, mitten, sleeve } from './wardrobe.js';
import { arc, cream, face, fold, honey, ink, oval, paint, palette, sides, star, unit, wash } from './visitorart.js';

const { abs, atan2, cos, hypot, max, min, PI, sin } = Math;
const mix = (a,b,t) => a + (b-a)*t;

// Excursion advances a scrambling or climbing body 72 pixels per cycle.
// Reverse the vertical stroke on descent, keeping the loaded pad on the lip.
export function wallHold(v, s, rear) {
  const { p, wall, beat } = v;
  const phase = p.stride + ((s < 0) !== rear ? PI : 0);
  const step = pawStep(phase,72/2.36,.52);
  return {
    x: wall*(33/2.36 - 2.5*step.lift),
    y: (rear ? -8.78 : -19.7) - step.forward + 2.69*step.lift + 3*beat/2.36,
    planted: step.lift === 0,
  };
}

// Nib carries the oat in a loop of her tail. The loop and stem share the
// same pivot even when the stalk swings behind her on the way up a wall.
function harvest(c, v) {
  const { p, bx, by, walk, beat } = v;
  const wag = .9 * sin(p.time * 2.7) + walk * sin(p.stride);
  c.save();
  c.translate(bx, by + 4.8);
  const tx = -14.2 - wag, ty = -1 + wag - 1.8*walk;
  c.beginPath();
  c.moveTo(-2,0);
  c.bezierCurveTo(-9,4.1, tx-4.7,6.7, tx-3,-.15);
  c.quadraticCurveTo(tx-2.2,ty-2.41,tx+2.13,ty-1.28);
  if (!c.singleOutline) paint(c,null,2.55);
  paint(c,null,1.14,'#ffada9');
  c.translate(tx,ty);
  c.rotate(-.22 - .06*wag - .21*p.climb - .16*v.rest + .09*beat + .14*p.turn);
  // Without the ink border the thin core can disappear between desktop pixels.
  const stalkWidth = 1.2;
  if (!c.singleOutline) arc(c,ink,stalkWidth, 0,3, -.34,-6, .81,-19.43);
  arc(c,honey,c.singleOutline ? stalkWidth : .57, 0,3, -.34,-6, .81,-19.43);
  for (let i = 0; i < 6; i++) {
    const s = i%2 === 0 ? 1 : -1;
    const y = -10.71 - i*1.41;
    oval(c,.42+s*1.53,y, 1.27,2.21, i%2 ? '#ffdd80' : honey,.61,.79*s);
    arc(c,cream,.43,.41+s*1.96,y-.65,.42+s*1.45,y-.53,.44+s*1.15,y);
  }
  oval(c,.81,-19.72,1.34,2.08,'#ffe292',.64,.11);
  if (!c.singleOutline) arc(c,ink,2.5, 2,-1.32, 3.4,1.82, -1.6,1.85);
  arc(c,'#ffada9',1.11, 2,-1.32, 3.4,1.82, -1.6,1.85);
  c.restore();
}

function rings(c, v) {
  const { p, bx, by, x, z, beat, dye, walk, rest } = v;
  const sway = sin(2.8*p.time) + 1.26*walk*sin(p.stride-.82) + beat + 1.95*p.turn;
  const roots = bx - 6*x - 2*z*z;
  // The tail stands nearly vertical while foraging. Its tip pitches
  // forward on braking, then drops in a loose curl during a nap.
  function knot(t) {
    const bend = sin(PI*t);
    const s = -15*x - 16*z*z;
    const u = t*(2-t);
    return [
      roots + s*(u+.21*bend) + (2.7*sway - 6*x*p.push)*t*t + 7*t*rest,
      by+4 + 1.68*bend - (32 - 8*walk - 20*rest)*t + 1.68*sway*t*t,
      2.39 + .96*bend + .7*t,
    ];
  }
  const tail = [];
  for (let i = 0; i <= 20; i++) {
    const t = i/20, [u,w,r] = knot(t);
    const [a,b] = knot(t-.01), [d,e] = knot(t+.01);
    const k = r / max(.01,hypot(e-b,d-a));
    tail.push([u,w,k*(b-e),k*(d-a)]);
  }
  c.beginPath();
  c.moveTo(tail[0][0]+tail[0][2],tail[0][1]+tail[0][3]);
  for (let i = 1; i <= 20; i++) {
    const [u,w,dx,dy] = tail[i];
    c.lineTo(u+dx,w+dy);
  }
  const [a,b,h,k] = tail[20];
  c.bezierCurveTo(a+h+1.36*k,b+k-1.36*h,a-h+1.36*k,b-k-1.36*h,a-h,b-k);
  for (let i = 19; i >= 0; i--) {
    const [u,w,dx,dy] = tail[i];
    c.lineTo(u-dx,w-dy);
  }
  c.closePath();
  paint(c, wash(c,b,by,dye.light,dye.coat,dye.shade),1.06);
  c.save();
  c.clip();
  for (let i = 3; i <= 20; i += 4) {
    const [u,w,dx,dy] = tail[i];
    arc(c,dye.stripe,3.44, u+1.59*dx,w+1.59*dy,u+.75*dy,w-.75*dx,u-1.59*dx,w-1.59*dy);
  }
  oval(c,a+.39*k,b-.39*h,3.43,3.37,dye.stripe);
  c.restore();
}

function mothWings(c, v) {
  const { p, bx, by, x, rest, beat, dye, flight } = v;
  for (const s of sides) {
    const flap = .04*sin(p.time*3.4+s*.34) + .12*beat + .34*flight*sin(p.stride);
    c.save();
    c.translate(bx+s*3, by-2);
    c.scale(s*(1-.48*abs(x)-.22*x*s-.18*rest),1);
    c.rotate(.3*rest - flap - .15*p.purr - .1*p.stretch);
    c.beginPath();
    c.moveTo(0,-1);
    c.bezierCurveTo(11,-4, 20,6, 14,10.2);
    c.quadraticCurveTo(12,14.2, 8.36,12.23);
    c.bezierCurveTo(6.14,16.09, 1.13,9.44, 0,-1);
    paint(c,wash(c,-1,14,dye.coat,dye.shade,dye.stripe),1.06);
    oval(c,10.61,7.81,2.19,1.92,dye.light);
    oval(c,7.47,9.57,.86,.83,dye.light);
    c.beginPath();
    c.moveTo(0,1);
    c.bezierCurveTo(-1,-10, 12.64,-20.41, 19.36,-17.73);
    c.bezierCurveTo(23.83,-16.19, 21.75,-8.25, 20.22,-6.94);
    c.quadraticCurveTo(21.15,-2.11, 17.32,-.5);
    c.quadraticCurveTo(16.39,3.67, 12.41,3.4);
    c.quadraticCurveTo(9.27,6.1, 0,1);
    paint(c,wash(c,-19,4,dye.coat,dye.shade,dye.stripe),1.03);
    c.beginPath();
    c.moveTo(2,0);
    c.bezierCurveTo(2,-6, 12,-16.41, 18.03,-15.75);
    c.bezierCurveTo(18,-7.12, 12.96,2.13, 2,0);
    paint(c,wash(c,-16,1,dye.light,dye.coat,dye.shade));
    arc(c,dye.light,.6, 3,-1, 9,-6, 12,-12);
    oval(c,12,-7.4, 3.72,4.14, dye.stripe,0,.67);
    star(c,12,-7.4, 2.98+.38*beat, '#ffdf83');
    for (let i=0; i<3; i++) oval(c,18.97-i*2.05,-8.73+i*3.81,.79,.91,cream);
    c.restore();
  }
}

function torso(c, v) {
  const { pet, p, bx, by, rx, ry, x, z, dye } = v;
  const fur = wash(c,by-ry,by+ry,dye.light,dye.coat,dye.shade);
  if (pet === 'quire') {
    fold(c,fur,1.04, bx-rx,by-2, bx,by-ry, bx+rx,by-2, bx+.6*rx,by+6, bx,by+ry, bx-.6*rx,by+6);
    fold(c,dye.light,c.singleOutline ? 0 : .6, bx-rx,by-2, bx,by-ry, bx+rx,by-2, bx+3*x,by+2);
    fold(c,dye.shade,0, bx-rx+.72,by-1, bx-3,by+1.9, bx-5.31,by+4.9);
    fold(c,dye.shade,0, bx+rx-.72,by-1, bx+3,by+1.9, bx+5.31,by+4.9);
    if (z > -.16) {
      oval(c,bx+3*x,by+1.54,2.64,2.61,'#cc4749',.78);
      oval(c,bx+3*x,by+1.29,2.11,1.94,dye.ear);
      star(c,bx+3*x,by+1.39,1.41,'#fff5b0');
    }
  } else {
    oval(c,bx,by,rx,ry,fur,1.03);
    if (z > -.2) {
      const width = rx*(.3+.33*max(0,z)), u = bx+.49*rx*x;
      oval(c,u,by+.13*ry,width,ry*.72,cream);
      if (pet === 'vesper') {
        for (let i=0; i<2; i++) arc(c,dye.shade,.92, u-3.04,by+i*2.54,u,by+i*2.54+2,u+3.04,by+i*2.54);
      }
    }
  }
  if (p.outfit) garment(c,p,bx,by,rx,ry,0,z);
  if (pet === 'vesper') {
    c.beginPath();
    c.moveTo(bx-7.41,by-5);
    c.quadraticCurveTo(bx-11,by+1,bx-5,by-1.63);
    c.quadraticCurveTo(bx-4.72,by+2,bx-1.8,by-.11);
    c.quadraticCurveTo(bx,by+3,bx+1.96,by-.11);
    c.quadraticCurveTo(bx+4.51,by+1.98,bx+5.03,by-1.41);
    c.quadraticCurveTo(bx+10,by+.81,bx+7.51,by-5.41);
    paint(c,cream,.82);
  }
}

// Every support toe uses the same stride distance as the desktop follower.
// The thigh follows the toe into a crouch while the sole stays planted.
function feet(c,v) {
  const { p, pet, walk, x, z, bx, by, dye, rest, flight, up } = v;
  const crane = pet === 'quire', moth = pet === 'vesper', coati = pet === 'tamar';
  const air = max(flight,p.jump,p.climb,p.lift);
  const near = [];
  for (const s of sides) {
    const step = pawStep(p.stride + (s > 0 ? PI : 0), p.strideDistance || 24, .47-.12*p.sprint);
    const stride = walk*step.forward - (coati ? 6.91 : 0);
    const lift = max(air,step.lift*walk,p.curl);
    const off = (coati ? 4.5 : 3.85)*s;
    let tx = stride*x + off*z + 1.64*s*rest + 1.48*s*x*x*(1-walk);
    let ty = -1.51 + .62*(stride*z - off*x)*walk - 5.12*lift;
    if (p.climb) {
      const grip = wallHold(v,s,true);
      tx = mix(tx,grip.x,p.climb);
      ty = mix(ty,grip.y,p.climb);
    }
    if (p.plant) [tx,ty] = contactPoint(p,coati ? 1 : 0,s,tx,ty,lift);
    const hip = bx + mix(off*z - (coati ? 5*x : 0),v.wall*2.2+s*1.46,p.climb);
    const knee = .5*(hip+tx) + x*(1.31+1.26*up) - p.climb*3.2*v.wall;
    const mid = .5*(by+ty)+1.81;
    const thickness = crane ? 2.89 : moth ? 2.6 : coati ? 5.84 : 4.49;
    if (!c.singleOutline) arc(c,ink,thickness,hip,by+2.2,knee,mid,tx,ty);
    arc(c,crane ? honey : dye.shade,thickness-1.45,hip,by+2.2,knee,mid,tx,ty);
    function toe() {
      const r = crane ? 2.91 : moth ? 2.32 : 3.17;
      const color = crane || moth ? honey : coati ? dye.stripe : '#fbb2ad';
      if (coati && -s*x > .28) {
        c.beginPath();
        c.moveTo(hip-4,by+3);
        c.bezierCurveTo(hip-4.8,by-1.93,hip+3.82,by-2.83,hip+3.83,by+3.52);
        c.quadraticCurveTo(hip+3.81,by+5.84,tx+1.71,ty);
        c.lineTo(tx-1.68,ty);
        c.quadraticCurveTo(hip-4.01,by+5.1,hip-4,by+3);
        paint(c,wash(c,by,by+7,dye.coat,dye.coat,dye.shade),.8);
      }
      oval(c,tx,ty,r,1.54,color,.78,step.roll*.14*walk);
      if (!moth) arc(c,ink,.47,tx+s*.41,ty+1.31,tx+s*.21,ty+.91,tx+s*.51,ty+.38);
    }
    if (!crane && !moth && (coati ? -s*x > .28 : -s*x > -.31)) near.push(toe);
    else toe();
    c.anchor('foot',tx,ty+1.54,1-lift);
  }
  return near;
}

// Reserve enough reach for both hands before separating the pads. Turning
// the contact line with the pull keeps the fingertips side by side in profile.
function grip(v, cx, cy, shoulder, span, radius) {
  const { ax, ay } = v;
  const roll = atan2(ax-cx, max(5,abs(ay-cy)));
  const dx = radius*cos(roll), dy = radius*sin(roll);
  const room = span - hypot(shoulder-dx,dy);
  // A local gesture travels under the cheek as a unit. A pointer can
  // pull both tips over the brow, with the head ducking beneath them.
  const [u,w] = v.aimed ? limitReach(cx,cy,ax,ay,room)
    : clearFace(cx,cy,ax,ay,room,v.hx,v.hy,v.cheek-2.5,v.chin-1.5);
  return { u,w,dx,dy };
}

// The left and right shoulders stay on the chest. Only the wrist advances
// through the last part of a strike. A second paw closes around the same
// target from the other side when a held button turns into a drag.
function forelimbs(v) {
  const { p, pet, x, z, walk, bx, by, up, flight, rest } = v;
  const wing = pet === 'quire', coati = pet === 'tamar', moth = pet === 'vesper';
  const attack = max(p.attack,p.drag);
  const span = mix(wing ? 21.61 : coati ? 15.94 : 14.18,wing ? 17.4 : coati ? 13.72 : 12.66,attack*(1-up));
  // The collar pivots into a catch. Keep the sockets inside the chest even
  // when the pointer is on the opposite side of the body.
  const shoulder = wing ? 6.22 : moth ? 4.98 : 5.38;
  const width = mix(shoulder*z,3.26,attack);
  const center = mix((coati ? 4.7 : 1.31)*x,3.35*max(-1,min(1,v.ax/18)) + 2.61*v.dodge,attack);
  const chest = by - mix(coati ? 1 : 2.11,4.65,p.climb) - up*3.75;
  const pair = !p.side && attack && !p.climb
    ? grip(v,bx+center,chest-1.46*attack,width,span,v.pad*.84) : null;
  const limbs = [];
  for (const s of sides) {
    const [reach,weight] = !p.side || s === p.side ? gripWeights(p,s) : [0,0];
    const strike = attack*reach;
    const wind = max(0,p.paw-p.attack)*reach*(1-p.climb);
    const wave = p.action === 'wave' && s === (p.side || 1) ? p.paw : 0;
    const dance = p.action === 'dance' ? p.paw*(.78+.22*s*sin(p.stride)) : 0;
    const raised = max(wave,dance,p.action === 'dance' || p.action === 'wave' ? 0 : wind,p.stretch,p.jump*.6);
    const open = max(raised,strike);
    const side = s*z;
    const sx = bx + mix(s*width+center,v.wall*4.63 + s*.96,p.climb);
    const sy = chest - 1.46*attack - s*x*(1-attack)*(1-p.climb);
    let tx = sx + side*(1.01-3.03*rest) + x*(2.14 + 3.43*s*walk*cos(p.stride));
    let ty = sy + 5.76 + 1.84*rest + 1.77*walk*sin(p.stride)*s;
    let pressure = 0;
    if (wing) {
      const flutter = .92*sin(3.4*p.time) + 1.12*v.beat;
      tx = sx + side*(10.61 + 6.02*flight + .38*flutter) - 6.52*x;
      ty = sy - 10.33 + 14.1*rest - flutter + flight*(6.7-11.9*sin(p.stride)) - s*x*3.8;
    } else if (coati) {
      const step = pawStep(p.stride + (s < 0 ? PI : 0), p.strideDistance || 24, .47-.12*p.sprint);
      const stride = 6.64 + walk*step.forward;
      const lift = max(walk*step.lift,p.climb,p.jump,p.lift,p.curl,open);
      tx = x*stride + 4.36*s*z + 1.83*s*rest + 1.51*s*x*x*(1-walk);
      ty = -2.21 + .62*(stride*z - 4.36*s*x)*walk - 5.12*lift;
      if (p.plant) [tx,ty] = contactPoint(p,0,s,tx,ty,lift,1,open > 0 || up > 0);
      pressure = 1-lift;
    } else {
      tx -= 3.31*side*(1-walk);
      ty -= 1.28 + .62*sin(4*p.time+s);
    }
    let loaded = false;
    if (p.climb) {
      const grip = wallHold(v,s,false);
      tx = mix(tx,grip.x,p.climb);
      ty = mix(ty,grip.y,p.climb);
      loaded = grip.planted;
    }
    const tuck = up*(1-reach);
    tx = mix(tx,bx+s*3.8,tuck);
    ty = mix(ty,by+2.7,tuck);
    if (raised) {
      const sweep = wave ? p.sweep ?? sin(14*p.time) : s*sin(p.stride);
      const show = wave || dance;
      const out = show ? (wing ? 12 : 9.7)+2.12*sweep : p.action === 'groom' ? .8 : 6.44;
      const forward = show ? 7.21+2.24*abs(x)+1.31*sweep : 4.8;
      const lift = show ? (wing ? 13.6 : 9.1)-1.67*sweep : 4.2+2.44*wind;
      const [u,w] = localHand(p,s,sx,sy,out,forward,-lift);
      tx = mix(tx,u,raised);
      ty = mix(ty,w,raised);
      if (!p.climb) [tx,ty] = clearFace(sx,sy,tx,ty,span,v.hx,v.hy,v.cheek,v.chin);
    }
    if (strike) {
      let [targetX,targetY] = v.aimed ? [v.ax,v.ay] : localHand(p,s,sx,sy,8.5,8.1,-3);
      if (pair) {
        const join = gripWeights(p,-s)[0];
        targetX = mix(targetX,pair.u+s*pair.dx,join);
        targetY = mix(targetY,pair.w+s*pair.dy,join);
      }
      tx = mix(tx,targetX,strike);
      ty = mix(ty,targetY,strike);
    }
    if (!raised || strike || p.climb) [tx,ty] = limitReach(sx,sy,tx,ty,span);
    const far = !strike && !p.climb && ((wing && !open) || x*s > .51 || z < -.3);
    limbs.push({ sx,sy,tx,ty,s,weight,pressure,open,far,loaded });
  }
  return limbs;
}

function limb(c,v,arm) {
  const { p, pet, dye } = v;
  const { sx,sy,tx,ty,s,pressure,open } = arm;
  const wing = pet === 'quire', coati = pet === 'tamar', moth = pet === 'vesper';
  const distance = hypot(tx-sx,ty-sy);
  const angle = atan2(sx-tx,ty-sy);
  c.save();
  c.translate(sx,sy);
  c.rotate(angle);
  if (wing) {
    // Two planes hinge at a crease, with a small folded cuff at the point.
    const width = (4.54 - .87*open)*unit(distance/6);
    const along = .52*distance;
    const cuff = min(v.pad*open,width*.5);
    const edge = distance-.61*cuff, point = distance+.74*cuff;
    fold(c,dye.coat,.97, -2,0, -width,along, -cuff,edge, 0,point, cuff,edge, width*.94,along-2.44, 2,-1.7);
    fold(c,dye.ear,.64, -width,along, -cuff,edge, 0,point, cuff,edge, .64,along-1);
    fold(c,dye.light,0, .64,along-1, 0,distance-1, width*.83,along-2.43);
    fold(c,dye.shade,0, 0,0, -width+.53,along-.35,.64,along-1);
    if (p.outfit) sleeve(c,p,0,0,.74*width,distance,0,arm.far);
    if (p.mittens) mitten(c,p,0,distance-1.74,2.06);
  } else {
    const r = v.pad;
    const elbow = (1.42 + 1.9*open)*unit(distance/5)*
      ((ty-sy)*s*v.z - (tx-sx))/max(4,distance);
    const width = moth ? 1.35 : coati ? 2.71 : 1.89;
    c.beginPath();
    c.moveTo(-width,0);
    c.quadraticCurveTo(elbow-width,distance*.5,-r*.62,distance);
    c.lineTo(r*.62,distance);
    c.quadraticCurveTo(elbow+width,distance*.5,width,0);
    c.quadraticCurveTo(0,-width*1.58,-width,0);
    paint(c,moth ? dye.stripe : dye.coat,.82);
    if (p.outfit) sleeve(c,p,0,0,width,distance,.5*elbow,arm.far);
    const pad = moth ? honey : coati ? dye.stripe : '#ffb7b0';
    oval(c,0,distance,r,1.02*r,pad,.79);
    if (coati) {
      for (const j of sides) arc(c,dye.light,.42, j*.72,distance+1.84, j*.84,distance+1.22,j*.71,distance+.88);
    } else if (open > .1 && !moth) {
      oval(c,.11,distance-.4,1.02,.81,'#e57583');
      for (const j of sides) oval(c,.81*j,distance+.91,.38,.45,'#e57583');
    }
    if (p.mittens) mitten(c,p,0,distance,r);
  }
  c.restore();
  if (pressure > 0) c.anchor('foot',tx,ty+2.21,pressure);
}

export function drawVisitor(c,p,iris,pet) {
  const crane = pet === 'quire', moth = pet === 'vesper', coati = pet === 'tamar';
  const x = cos(p.facing), z = sin(p.facing), beat = p.beat || 0;
  const up = rise(p), rest = max(p.sleep,p.curl*.8);
  const flight = (crane || moth) && p.flying ? 1 : 0;
  const walk = p.travel*(1-rest)*(1-flight);
  const hit = max(p.attack,p.drag), lean = hit*(p.aimX || 0)/23;
  const sway = sin(2*p.stride-.62)*walk;
  const breath = .36*sin(2.45*p.time);
  const rx = crane ? 9.9 : moth ? 7.61 : coati ? 9.77+2.43*abs(x) : 8.69;
  const ry = (crane ? 7.96 : moth ? 9 : coati ? 8.57 : 9.41) + 1.34*up - .84*rest;
  const wall = p.wallSide || p.side || 1;
  // Move the torso off the path of an overhead grip, leaving the target
  // in world coordinates. Keep the first shoulder loaded during pickup.
  const aimed = hasPawTarget(p);
  const lane = max(-1,min(1,1+(p.aimX || 0)/4));
  const pass = aimed ? unit((6-p.aimY)/9)*unit((22-abs(p.aimX))/12) : 0;
  const dodge = hit*pass*lane;
  const shift = dodge*4.65*unit(1-abs(p.aimX || 0)/12);
  const bx = mix(4.82*lean - shift + x*1.23*p.push + .43*sway + p.turn*.84,wall*4.13,p.climb);
  const ground = -(crane ? 12.91 : moth ? 12.4 : coati ? 11.91 : 11.17)
    - 5.07*up + breath + 1.71*rest + .84*sway - 1.73*flight + .68*p.purr - 1.81*walk;
  const by = mix(ground,-15.05 + .91*sway,p.climb);
  const talk = p.action === 'speak' ? .54+.46*sin(17*p.time) : p.action === 'yawn' ? p.yawn ?? p.blink : p.speech || 0;
  const pad = crane ? .81 : moth ? 1.79 : coati ? 2.44 : 2.14;
  const ax = aimed ? p.aimX : bx+x*10;
  const ay = aimed ? p.aimY-18 : by-4;
  // Keep the face beside the wrist. In profile the muzzle would otherwise
  // travel through the limb on the way up to a high catch.
  const profile = x*(coati ? 7.51 : crane ? 5.71 : 2.33) + x*p.stretch*2.61;
  const hx = bx + mix(profile*(1-abs(dodge)) - 7.83*dodge - 1.24*lean, -wall*3.18, p.climb) + .71*p.gazeX;
  const hy = by - (crane ? 16.24 : coati ? 10.48 : 12.56) + 5.51*rest + 1.49*p.purr
    - 1.46*p.stretch + .54*sway + breath + 2.34*up + 1.13*walk + (p.nod || 0);
  const v = { pet,p,iris,beat,x,z,turn:p.turn,dye:palette(pet,p.look),pad,
    bx,by,rx,ry,up,rest,flight,walk,talk,wall,aimed,ax,ay,hx,hy,dodge,
    cheek: crane ? 10.5 : 12.4, chin: crane ? 8.8 : 9.5 };
  const arms = forelimbs(v);
  c.lineJoin = c.lineCap = 'round';
  if (moth) mothWings(c,v);
  if (coati) rings(c,v);
  if (pet === 'nib') harvest(c,v);
  const near = feet(c,v);
  for (const arm of arms) if (arm.far) limb(c,v,arm);
  torso(c,v);
  for (const toe of near) toe();
  if (crane) {
    const bend = bx - 3.26*x - 1.24;
    fold(c,v.dye.coat,.94, bx-3,by-5,bend-2,by-10,hx,hy-3,hx+2.4,hy,bx+3,by-5);
    fold(c,v.dye.shade,0, bx-2.68,by-5.33,bend-1.2,by-9.6,hx,hy+1.53,bx+.96,by-5.33);
  }
  for (const arm of arms) if (!arm.far) limb(c,v,arm);
  face(c,v,hx,hy);
  const hold = arms[0].loaded ? arms[0] : arms[1].loaded ? arms[1] : null;
  if (hold) c.anchor('paw',hold.tx,hold.ty,0);
  else {
    // Through pickup and release, keep the weighted contact on the loaded
    // pad until the second tip is close enough to cover the midpoint.
    const [first,next] = arms[0].weight > arms[1].weight ? arms : [arms[1],arms[0]];
    const gap = hypot(next.tx-first.tx,next.ty-first.ty);
    const share = min(next.weight/(first.weight+next.weight), .84*pad/max(.01,gap));
    c.anchor('paw',mix(first.tx,next.tx,share),mix(first.ty,next.ty,share),0);
  }
  if (moth && p.purr > .03) {
    star(c,bx,by+3.06,4.61*p.purr,ink);
    star(c,bx,by+3.06,3.54*p.purr,'#ffdd58');
  }
}
