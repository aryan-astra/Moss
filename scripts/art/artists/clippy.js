import { gripWeights } from './bears.js';
import { hasPawTarget } from './gait.js';
import { tint } from './look.js';
import { clearFace, limitReach, localHand, rise } from './reach.js';
import { arc, oval, paint, unit, wash } from './visitorart.js';
import { wallHold } from './visitors.js';
import { garment, mitten } from './wardrobe.js';

const { abs, cos, hypot, max, min, sin } = Math;
const mix = (a,b,t) => a + (b-a)*t;
const ink = '#252139';

// The ruled sheet unfurls behind the spring. Its lower edge stays on the
// desk while the top trails a turn, then folds down with the sleeping clip.
function paper(c, v) {
  const { p, hx, hy, walk, rest, x } = v;
  const lean = 5 + .38*hx - walk*5*x - (p.turn || 0)*2;
  const top = hy - 2.2 + rest*5 + walk*1.25*sin(p.stride-.8);
  c.save();
  c.scale(1-.18*x*x,1);
  c.beginPath();
  c.moveTo(-18,-3);
  c.bezierCurveTo(-9,-7, lean-14,top+3, lean-9,top+1);
  c.quadraticCurveTo(lean+2,top-2, lean+14,top);
  c.bezierCurveTo(lean+9,top+5, 17,-6, 10,0);
  c.quadraticCurveTo(-4,-.35,-18,-3);
  c.closePath();
  paint(c,wash(c,top,0,'#e4e3bf','#fffce0','#ede9bd'),.59,'#989575');
  c.clip();
  for (let i = 1; i <= 8; i++) {
    const t = i/9, y = mix(-3,top,t), dx = (lean+3)*t;
    arc(c,'#99aabb99',.39, dx-15,y, dx,y-3*t, dx+13,y+1-t);
  }
  arc(c,'#fffef4',.68,lean-11,top+2,lean+2,top-1,lean+14,top+.3);
  c.restore();
}

// The recorder only supports solid pens. Offset the narrow reflection
// toward the light, following the same bends as the darker steel below.
function wire(c, v, path) {
  c.beginPath();
  path();
  paint(c,null,2.94,v.dark);
  paint(c,null,2.24,v.shade);
  c.save();
  c.translate(-.22,-.21);
  c.beginPath();
  path();
  paint(c,null,1.68,v.coat);
  c.translate(-.21,-.23);
  c.beginPath();
  path();
  paint(c,null,.59,v.light);
  c.restore();
}

function eye(c,v,s) {
  const { p, x, z, eyes, look, beat, rest, talk } = v;
  const far = max(0,s*x);
  const r = (look.eyeSize || 1) * (eyes ? 1.05 : 1);
  const open = 1 - max(p.blink,rest,p.purr*.92);
  const lift = .95*talk + .65*beat + .65*sin(2.6*p.time+s) - 1.3*rest;
  c.save();
  // As the far eye passes behind the near eye, the pupil on the near
  // side rolls clear of the earpiece in profile.
  c.translate(s*4.7*v.width + x*(4.34-4.75*far**3), s*.34 - far*.63);
  c.scale(r*(1-.24*far),r);
  oval(c,0,.3,4.18,4.47,v.dark);
  oval(c,0,0,3.88,4.23,wash(c,-4,4,v.light,v.coat,v.shade));
  if (z > -.43) {
    c.globalAlpha = unit((z+.43-.63*far)*3.8);
    if (open > .09) {
      c.save();
      c.scale(1,open);
      oval(c,0,0,3.53,3.67,wash(c,-2,4,'#ffffff','#fffefb','#c2cce0'));
      c.translate(.94*p.gazeX - .46*s, .34 + .94*p.gazeY);
      if (eyes) {
        c.scale(2.14,2.34);
        eyes(c,p,'#647595');
      } else {
        oval(c,0,0,1.95,2.07,look.eyeColor || '#151327',.35);
        oval(c,-.62,-.84,.61,.54,'#fff');
      }
      c.restore();
    } else arc(c,ink,.84,-2.84,0,0,p.purr ? -2 : 2,2.84,0);
    c.translate(0,-5.17-lift);
    c.scale(.93*s*(look.earSize || 1),look.earSize || 1);
    c.rotate(.21 + .22*s*p.gazeX + .22*talk - .54*rest);
    c.beginPath();
    c.moveTo(-3.53,.37);
    c.bezierCurveTo(-2.87,-2.13, 2.61,-2.31, 3.88,.58);
    c.quadraticCurveTo(.36,-.73,-2.68,1.07);
    c.quadraticCurveTo(-3.61,1.31,-3.53,.37);
    paint(c,look.earColor || ink,.36);
  }
  c.restore();
}

// The two free ends of the wire are the hands. The shorter inner end
// unwinds from its loop to join the outer end in a two-handed catch.
function tip(v,s) {
  const { p, x, hx, hy, walk, width, hit, up } = v;
  const [reach,weight] = !p.side || p.side === s ? gripWeights(p,s) : [0,0];
  const stride = walk*sin(p.stride)*s;
  let tx = width*(s < 0 ? -2.61 : 8.61) + .44*hx + 2.71*stride*x;
  let ty = hy*.74 + 2.2*stride + .52*sin(3*p.time+s) + s*.93;
  if (p.action === 'busy') {
    tx = 5.5*s + 3*x;
    ty = -8.3 + 1.6*s*sin(18*p.time);
  }
  const show = p.action === 'dance' || p.action === 'wave';
  const raised = max(p.paw-hit,p.stretch,(p.jump || 0)*.61)*reach;
  if (raised > 0) {
    const sweep = p.sweep ?? sin(p.action === 'wave' ? 14*p.time : p.stride);
    const [u,w] = localHand(p,s,0,-12,show ? 14+2.7*sweep : 10,12,show ? -15+2*sweep : -9);
    const [a,b] = clearFace(0,-11,u,w,28,hx,hy,11,7);
    tx = mix(tx,a,raised);
    ty = mix(ty,b,raised);
  }
  if (hit*reach) {
    const join = p.side ? 0 : gripWeights(p,-s)[0];
    const [u,w] = hasPawTarget(p) ? [p.aimX,p.aimY-18] : localHand(p,s,0,-14,14*(1-join),12,-5);
    const [a,b] = limitReach(.24*hx,-12-4*up,u,w,26);
    tx = mix(tx,a+s*1.08*join,hit*reach);
    ty = mix(ty,b,hit*reach);
  }
  const hold = p.climb && wallHold(v,s,false);
  if (hold) {
    tx = mix(tx,hold.x,p.climb);
    ty = mix(ty,hold.y,p.climb);
  }
  // Turn the cut end down on low taps instead of folding it back on itself.
  const bend = unit((ty+15)/9);
  return { tx,ty,weight,loaded:hold && hold.planted, bend };
}

export function drawClippy(c,p,eyes,pet) {
  const look = p.look || {}, beat = p.beat || 0;
  const x = cos(p.facing), z = sin(p.facing), width = 1-.43*x*x;
  // The shared doze nod already lowers the eyes. Keep the wire upright
  // during a seated nap and reserve the deep fold for lying down.
  const rest = max(p.sleep,.08*(p.doze || 0),p.curl*.82);
  const hit = max(p.attack,p.drag), walk = p.travel*(1-rest), up = rise(p);
  const talk = p.action === 'speak' ? .5+.5*sin(17*p.time) : p.speech || p.yawn || 0;
  const wall = p.wallSide || p.side || 1;
  const bob = walk*sin(2*p.stride-.6);
  const tilt = .16 + p.tilt + .12*rest + .095*walk*sin(p.stride) - .13*beat;
  const ax = p.aimX || 0, ay = p.aimY || 0;
  const dodge = unit((1-ay)/9)*unit((15-abs(ax))/8)*hit;
  const lean = hit*.21*ax - dodge*9*max(-1,min(1,1+ax/5));
  const hx = mix(2.9*x + lean + 1.8*(p.turn || 0) + .84*p.gazeX + 1.52*bob + x*(p.push || 0),wall*3,p.climb || 0);
  const hy = -26.6 + 10*rest + 1.3*bob + .51*sin(2.4*p.time) + .88*beat + p.purr
    + (p.nod || 0) - 2.6*p.stretch - 2*up - 1.1*talk;
  const dye = color => tint(color,look.coatColor,'#b5c1db');
  const v = { p, eyes, look, x, z, width, hx, hy, wall, rest, hit, walk, beat, talk, up,
    coat:dye('#b5c1db'), shade:dye('#677394'), dark:dye('#434d6b'), light:dye('#f5f9ff') };
  const a = tip(v,-1), b = tip(v,1);
  c.lineCap = c.lineJoin = 'round';
  paper(c,v);
  const u = width*4.78, bend = tilt*4.7, crown = hy-16+6*rest;
  const base = -1.47, waist = -12 + 3*rest - 2*up;
  wire(c,v,() => {
    c.moveTo(hx+u,hy+bend);
    c.bezierCurveTo(hx+u+13*tilt,crown+bend, hx-u+13*tilt,crown-bend, hx-u,hy-bend);
    c.bezierCurveTo(hx-u-5*tilt,hy+6,-7*width,waist,-6.1*width,-7);
    c.bezierCurveTo(-5.5*width,-3, -3.4*width,base, 0,base);
    c.bezierCurveTo(5*width,base, 8*width,-4, 8*width,-8);
    c.bezierCurveTo(8*width,waist,b.tx-1.3,b.ty+4-8*b.bend,b.tx,b.ty);
  });
  wire(c,v,() => {
    c.moveTo(hx+u,hy+bend);
    c.bezierCurveTo(hx+u-4*tilt,hy+7,4*width,waist,4*width,waist+1);
    c.bezierCurveTo(4*width,waist+6+talk, -2.42*width,waist+6+talk,-2.42*width,waist+1);
    c.bezierCurveTo(-2.42*width,waist-3,a.tx-.7,a.ty+4-8*a.bend,a.tx,a.ty);
  });
  garment(c,p,.36*hx,waist,8.4*width,8,tilt*.54,z);
  c.save();
  c.translate(hx,hy);
  c.rotate(tilt);
  c.anchor('head',0,0,10.55,x);
  const far = x > 0 ? 1 : -1;
  eye(c,v,far);
  eye(c,v,-far);
  c.restore();
  for (const t of [a,b]) mitten(c,p,t.tx,t.ty,2.36,Math.PI*(1-t.bend));
  const [first,next] = a.loaded || (!b.loaded && a.weight > b.weight) ? [a,b] : [b,a];
  const gap = hypot(a.tx-b.tx,a.ty-b.ty);
  const share = first.loaded ? 0 : min(next.weight/(a.weight+b.weight),1.08/max(.01,gap));
  c.anchor('paw',mix(first.tx,next.tx,share),mix(first.ty,next.ty,share),0);
  c.anchor('foot',0,0,1-max(p.climb || 0,p.jump || 0,p.lift || 0));
}
