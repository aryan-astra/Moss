import { gripWeights } from './bears.js';
import { contactPoint } from './footing.js';
import { hasPawTarget, pawStep } from './gait.js';
import { tint } from './look.js';
import { clearFace, limitReach, localHand, rise } from './reach.js';
import { arc, eye, ink, oval, paint, sides, star, unit, wash } from './visitorart.js';
import { wallHold } from './visitors.js';
import { garment, mitten, sleeve } from './wardrobe.js';

const { abs, atan2, cos, hypot, max, min, PI, sin } = Math;
const mix = (a, b, t) => a + (b - a) * t;
const skin = '#ffbd9f', snow = '#fffdf4', silver = '#c5cee3', gold = '#ffda66';
const robe = '#25488f', pad = 2.26;

function colors(look = {}) {
  const dye = color => tint(color, look.coatColor, robe);
  return {
    coat: look.coatColor || robe, shade: dye('#172862'), deep: dye('#101844'), light: dye('#537dd0'),
    ear: look.earColor || '#ff9586', ears: look.earSize || 1,
    eye: look.eyeColor || '#6188b4', eyes: look.eyeSize || 1,
  };
}

function embroidery(c, x, y, r, tilt = 0) {
  c.beginPath();
  for (let i = 0; i < 10; i++) {
    const a = tilt + i * PI / 5, d = i % 2 ? r * .46 : r;
    const u = x + d*sin(a), v = y - d*cos(a);
    if (i) c.lineTo(u, v);
    else c.moveTo(u, v);
  }
  c.closePath();
  paint(c, wash(c,y-r,y+r,'#fff7b0',gold,'#eba33d'), .31, '#663c45');
}

function moon(c, x, y, r) {
  c.save();
  c.translate(x,y);
  c.rotate(-.53);
  c.scale(r,r);
  c.beginPath();
  c.moveTo(.26,-1);
  c.bezierCurveTo(-1.42,-1.24, -1.34,1.49, .28,.92);
  c.quadraticCurveTo(.84,.72, .95,.06);
  c.bezierCurveTo(.19,.76, -.89,-.29, .26,-1);
  paint(c,wash(c,-1,1,'#fff7b0',gold,'#f0aa43'),.11,'#663c45');
  c.restore();
}

// The hem trails the shoulders. Move the embroidery around it on a cylinder
// so stars turn edge-on before disappearing into the folds at each side.
function gown(c, v) {
  const { p, bx, top, hem, drift, dye, z, rest, beat } = v;
  c.save();
  c.translate(bx,top);
  c.scale(1+.13*rest,(hem-top)/24);
  c.beginPath();
  c.moveTo(0,-1.5);
  c.bezierCurveTo(-10,-1.1, -8.83,5.17, drift-11.31,21.16);
  c.quadraticCurveTo(drift-11.72,23.12, drift-6.38,22.98);
  c.quadraticCurveTo(drift-3.65,24.62, drift+.47,23.57);
  c.quadraticCurveTo(drift+4.11,24.71, drift+6.07,23.01);
  c.quadraticCurveTo(drift+11.81,23.57, drift+11.31,21.16);
  c.bezierCurveTo(8.83,5.17, 10,-1.1, 0,-1.5);
  c.closePath();
  const satin = c.createLinearGradient(-10,0,11,4);
  satin.addColorStop(0,dye.shade);
  satin.addColorStop(.26,dye.light);
  satin.addColorStop(.59,dye.coat);
  satin.addColorStop(1,dye.deep);
  paint(c,satin,.93);
  c.clip();
  for (let i=0; i<8; i++) {
    const a = PI*i/4 + PI/2 - p.facing;
    const depth = cos(a);
    if (depth < .02) continue;
    const y = i%2 ? 14.06 : 20.22;
    c.save();
    c.translate(drift*y/24 + (i%2 ? 7.14 : 10.04)*sin(a),y+depth-1);
    c.scale(depth,1);
    if (i%4 === 3) moon(c,0,0,2.74);
    else embroidery(c,0,0,i%2 ? 3.35 : 3.08,.31-.1*i);
    star(c,2.73,-3.77,.82+.37*beat,'#fff4ba');
    c.restore();
  }
  for (const s of sides) {
    c.beginPath();
    c.moveTo(4.53*s,8);
    c.quadraticCurveTo(drift+4.94*s,18, drift+6.01*s,24);
    c.lineTo(drift+8.86*s,24);
    c.quadraticCurveTo(drift+6*s,18, 4.53*s,8);
    paint(c,'#10113747');
  }
  arc(c,'#96c5ff74',.55, drift-11.2,21.28, drift,24.14, drift+11.2,21.28);
  c.restore();
  if (p.outfit) garment(c,p,bx,top+(hem-top)*.35,9.63,(hem-top)*.46,0,z);
}

function boots(c,v) {
  const { p, x, z, walk, hem, bx, drift, wall } = v;
  for (const s of sides) {
    const step = pawStep(p.stride+(s<0 ? PI : 0),p.strideDistance || 24,.47-.12*p.sprint);
    const lift = max(step.lift*walk,p.jump,p.lift,p.climb,p.curl);
    const stride = walk*step.forward;
    let tx = 4.46*s*z + stride*x + 1.62*s*x*x;
    let ty = -1.44 + .62*walk*(stride*z - s*4.46*x) - 4.1*lift;
    if (p.climb) {
      const grip = wallHold(v,s,true);
      tx = mix(tx,grip.x,p.climb);
      ty = mix(ty,grip.y,p.climb);
    }
    [tx,ty] = contactPoint(p,0,s,tx,ty,lift);
    const hip = bx + drift + s*3.24*z + wall*p.climb;
    arc(c,ink,3.47, hip,hem-6, tx,hem-4, tx,ty);
    oval(c,tx,ty,3.19,1.49,'#49314a',.71,.21*walk*step.roll);
    oval(c,tx-.77,ty-.68,1.34,.42,'#965e65');
    c.anchor('foot',tx,ty+1.49,1-lift);
  }
}

// The forehead stays under the folded brim while the pointed end of the
// cap bounces with each stride and nods along with the music.
function cap(c,v,x,z) {
  const { p, dye, beat, walk, rest } = v;
  const flop = .23*sin(2.3*p.time)+1.1*walk*sin(2*p.stride-.94)+1.36*beat+1.03*rest;
  const tip = 5.81*z - 1.54*x - 1.17*p.turn;
  const left = max(0,-z), right = max(0,z);
  c.beginPath();
  c.moveTo(-6.07,-4.53);
  c.quadraticCurveTo(-4.61,-9.97,-2.64,-10.81);
  c.lineTo(-2.69-left*.88,-10.81+.27*left);
  c.bezierCurveTo(-2.47,-13.13+left, -2.64+tip*.46+3.03*left,-15.52+flop+2.21*left,
    tip,-14.31+flop+.81*abs(z));
  c.bezierCurveTo(2.64+tip*.46-3.03*right,-15.52+flop+2.21*right,
    2.47,-13.13+right, 2.69+right*.88,-10.81+.27*right);
  c.lineTo(2.64,-10.81);
  c.quadraticCurveTo(4.42,-9.07, 5.93,-4.46);
  c.quadraticCurveTo(0,-6.73, -6.07,-4.53);
  paint(c,wash(c,-15,-5,dye.light,dye.coat,dye.deep),.81);
  arc(c,dye.light,.52, -4.19,-7.96, -3.52,-11.13, -1.68+.27*tip,-12.99+.76*flop+1.32*left);
  arc(c,dye.deep,.59, 2.63*z,-10.78, .89*z,-10.45, .5*z,-9.32);
  embroidery(c,-.94*z,-9.19,2.34,-.24);
  star(c,1.36*z,-12.23+.46*flop,.72+.4*beat,'#fff8b0');
  c.beginPath();
  c.moveTo(-6.82,-4.24);
  c.bezierCurveTo(-6.47,-8.31, 6.62,-8.02, 6.78,-4.17);
  c.quadraticCurveTo(6.49,-3.2, 5.17,-3.99);
  c.quadraticCurveTo(-.2,-6.39, -5.64,-3.89);
  c.quadraticCurveTo(-6.77,-3.42, -6.82,-4.24);
  paint(c,wash(c,-7,-4,dye.light,dye.coat,dye.shade),.72);
  arc(c,gold,.51,-5.98,-4.58, 0,-7.74, 5.96,-4.49);
}

function beard(c,v,x) {
  const { p, walk, rest, talk } = v;
  const end = .67*sin(2.1*p.time-.7) + 2.36*p.turn - walk*x*3.82 + .82*walk*sin(p.stride);
  c.save();
  c.translate(0,2.08);
  c.scale(1,1-.25*rest);
  c.beginPath();
  c.moveTo(-6.54,-1.11);
  c.bezierCurveTo(-6.48,2.18, -8.31,4.14, -6.64,8.29);
  c.lineTo(-6.04,7.28);
  c.bezierCurveTo(-5.31,11.4,end-2.94,13.01,end,16.45);
  c.bezierCurveTo(end+3.07,13.62, 5.16,11.77,6.21,7.62);
  c.lineTo(6.72,8.36);
  c.bezierCurveTo(8.24,5.19, 6.39,2.45, 6.46,-1.12);
  c.quadraticCurveTo(0,5.1, -6.54,-1.11);
  paint(c,wash(c,0,16,'#a2adc9',snow,silver),.8);
  c.save();
  c.clip();
  c.beginPath();
  c.moveTo(3.31,3.01);
  c.quadraticCurveTo(4.44,9.37,end+.19,13.97);
  c.lineTo(end+1.48,10.34);
  c.quadraticCurveTo(end-1,14, end-3.65,15.4);
  c.lineTo(end,18.41);
  c.lineTo(9,12);
  c.lineTo(9,1);
  paint(c,'#9ba9c27e');
  arc(c,snow,.82,-4.96,4.88,-5.31,8.81,end-2.04,11.92);
  c.restore();
  c.translate(x*1.51,3.83);
  const open = 1.19+1.95*talk;
  c.beginPath();
  c.moveTo(-2.18,0);
  c.quadraticCurveTo(0,-.5,2.11,-.35);
  c.bezierCurveTo(2.04,open, -.92,open+.9, -2.18,0);
  paint(c,'#572038',.43);
  if (talk>.21) oval(c,.13,.56*open,.97,.51*talk,'#ff9088');
  for (const s of sides) {
    c.save();
    c.scale(s,1);
    c.rotate(-.12*talk-.14);
    c.beginPath();
    c.moveTo(-.37,-2.01);
    c.bezierCurveTo(3.48,-4.48, 5.91,-1.66, 7.47,1.16);
    c.quadraticCurveTo(5.44,.15, 4.21,1.01);
    c.quadraticCurveTo(1.12,1.21, 0,-.59);
    paint(c,wash(c,-2.77,1,snow,'#fffaf0',silver),.57,'#64718b');
    c.restore();
  }
  c.restore();
}

function expression(c,v,x,z) {
  const { p, dye, iris, rest } = v;
  const shut = max(p.blink,rest,.8*p.purr);
  for (const s of sides) {
    const width = unit((z + .51 - .9*x*s)*2.28);
    if (width < .06) continue;
    const u = 3.29*s*(.7+.3*abs(z)) + .69*x;
    oval(c,u+s*.97,1.53,1.81*width,.94,'#ff827c99');
    if (shut < .79) {
      const r = dye.eyes*(iris ? 1.18 : 1);
      oval(c,u,-.5,1.56*width*r,1.59*r*(1-shut),snow,.33);
    }
    eye(c,v,u,-.44,1.03,width);
    c.save();
    c.translate(u,-2.63 - .47*v.talk + .41*shut + s*.31*sin(2.4*p.time));
    c.scale(s*width,1);
    c.rotate(.09+.17*p.purr);
    c.beginPath();
    c.moveTo(-2.27,.35);
    c.bezierCurveTo(-2.49,-1.72, .48,-1.82, 2.97,-.53);
    c.lineTo(2.08,-.36);
    c.lineTo(2.86,.72);
    c.quadraticCurveTo(.56,-.09, -1.29,.91);
    c.quadraticCurveTo(-2.09,1.19, -2.27,.35);
    paint(c,snow,.51,'#695466');
    c.restore();
  }
  const sniff = p.action === 'sniff' ? .52*sin(22*p.time) : 0;
  c.translate(2.83*x,2.04+sniff);
  oval(c,.14,.95,3.21,2.31,'#6735554d');
  oval(c,0,0,3.21,2.83,wash(c,-3,3,'#ffdbb8','#ff9887','#ca5b66'),.58);
  oval(c,-.99,-1.46,1.21,.59,'#fff5daac',0,-.28);
}

function head(c,v) {
  const { p, hx, hy, dye, rest } = v;
  const yaw = p.facing + .11*p.turn + .12*(p.gazeY*v.x-p.gazeX*v.z);
  const x = cos(yaw), z = sin(yaw);
  c.save();
  c.translate(hx,hy);
  c.rotate(p.tilt+.2*rest+.07*p.turn+.09*p.purr);
  c.anchor('head',0,0,8.6,x);
  c.beginPath();
  c.moveTo(0,-7.65);
  c.bezierCurveTo(6.34,-7.74,8.48,-2.9,7.41,1.23);
  c.quadraticCurveTo(9.02,4.26,7.67,9.18);
  c.lineTo(6.6,7.99);
  c.bezierCurveTo(4.17,12.88,-3.43,12.3,-6.87,8.41);
  c.lineTo(-7.94,9.43);
  c.quadraticCurveTo(-8.82,5.32,-7.47,1.02);
  c.bezierCurveTo(-8.38,-3.08,-6.71,-7.68,0,-7.65);
  paint(c,wash(c,-7,10,snow,'#e9eaf0','#96a3c5'),.89);
  if (z < 0) {
    c.save();
    c.globalAlpha *= -z;
    c.beginPath();
    c.moveTo(-5.4,-4.8);
    c.bezierCurveTo(-5.6,1.93,-4.81,4.34,-5.52,7.97);
    c.lineTo(-3.51,6.17);
    c.quadraticCurveTo(-3.1,8.14, -.81,9.52);
    c.bezierCurveTo(-.36,6.83, 5.35,4.71,4.27,-4.38);
    c.quadraticCurveTo(0,-6.41,-5.4,-4.8);
    paint(c,wash(c,-5,9,'#e9eaf0',snow,'#cedaee'));
    arc(c,snow,.61, 5.1,2.75,4.77,5.62,3.27,7.04);
    c.restore();
  }
  for (const s of sides) {
    const ear = dye.ears*unit(1-s*x*1.23);
    if (ear < .18) continue;
    const u = s*(6.69-3.98*x*x) - .51*x;
    oval(c,u,.43,1.78*ear,2.51*ear,skin,.75,s*.32);
    oval(c,u,.68,.95*ear,1.48*ear,dye.ear,0,s*.32);
  }
  if (z > -.34) {
    c.save();
    c.globalAlpha *= unit((z+.34)/.27);
    c.translate(5.11*x,0);
    c.scale(1-.29*x*x,1);
    oval(c,0,.21,6.46,6.68,wash(c,-6,4,'#df8071','#ffcfaa','#ed897b'),.68);
    beard(c,v,x);
    expression(c,v,x,z);
    c.restore();
  }
  cap(c,v,x,z);
  c.restore();
}

// Project gestures from the shoulder, but keep a dragged pointer in screen
// coordinates. The loaded wrist stays put until its partner closes the grip.
function reach(v,s) {
  const { p, x, z, bx, top, hx, hy, walk, rest, hit, wall } = v;
  const [pull, weight] = !p.side || p.side === s ? gripWeights(p,s) : [0,0];
  const strike = hit*pull;
  const wind = max(0,p.paw-hit)*pull;
  const wave = p.action === 'wave' && s === (p.side || 1) ? p.paw : 0;
  const dance = p.action === 'dance' ? p.paw : 0;
  const lift = max(wind,wave,dance,p.stretch,.55*p.jump)*(1-p.climb);
  const sx = bx + mix(mix(6.32*s*z+x,3.51*s+.19*(p.aimX || 0)+3.1*v.dodge,hit),wall*4.1+s,p.climb);
  const sy = top+3.91 - s*x*(1-hit) - 1.25*hit;
  let tx = sx + s*z*(2.86-5.41*rest) + x*(3.62+4.67*walk*s*cos(p.stride));
  let ty = sy + 9.72 - 4.1*rest + walk*s*1.54*sin(p.stride) + .37*sin(3*p.time+s);
  if (lift) {
    const sweep = wave ? p.sweep ?? sin(14*p.time) : s*sin(p.stride);
    const out = wave || dance ? 10.26 + 2.8*sweep : p.action === 'groom' ? -1.7 : 5.83;
    const dy = wave || dance ? -13 + 1.86*sweep : -7.32;
    const [u,w] = localHand(p,s,sx,sy,out,9.62+sweep,dy);
    [tx,ty] = clearFace(sx,sy,mix(tx,u,lift),mix(ty,w,lift),19,hx,hy,11.63,10.86);
  }
  if (strike) {
    const [ax,ay] = hasPawTarget(p) ? [p.aimX,p.aimY-18] : localHand(p,s,sx,sy,7.12,7.1,-3.84);
    const pair = p.side ? 0 : gripWeights(p,-s)[0];
    const roll = atan2(ax-bx,max(5,abs(ay-sy)));
    const r = s*pad*.8*pair;
    tx = mix(tx,ax+r*cos(roll),strike);
    ty = mix(ty,ay+r*sin(roll),strike);
  }
  [tx,ty] = limitReach(sx,sy,tx,ty,21.1);
  let planted = false;
  if (p.climb) {
    const grip = wallHold(v,s,false);
    tx = mix(tx,grip.x,p.climb);
    ty = mix(ty,grip.y,p.climb);
    planted = grip.planted;
  }
  const far = !strike && !p.climb && (s*x>.52 || z<-.4);
  return { sx,sy,tx,ty,s,weight,far,planted,wave,strike };
}

function arm(c,v,a) {
  const { p, dye, z, beat } = v;
  const { sx,sy,tx,ty,s,far,wave,strike } = a;
  const length = hypot(tx-sx,ty-sy);
  const cuff = max(1,length-2.38);
  const flare = 2.34 + 1.9*unit(cuff/6);
  const swing = (ty-sy)*s*z - (tx-sx);
  const bend = 2.87*swing/max(length,5);
  c.save();
  c.translate(sx,sy);
  c.rotate(atan2(sx-tx,ty-sy));
  c.beginPath();
  c.moveTo(-2.94,0);
  c.bezierCurveTo(-2.94,-4.31,2.94,-4.31,2.94,0);
  c.quadraticCurveTo(bend+3.42,cuff*.46,flare,cuff);
  c.quadraticCurveTo(0,cuff+3.17,-flare,cuff);
  c.quadraticCurveTo(bend-3.42,cuff*.46,-2.94,0);
  const cloth = c.createLinearGradient(-3.6,0,3.6,1);
  cloth.addColorStop(0,dye.shade);
  cloth.addColorStop(.49,far ? dye.coat : dye.light);
  cloth.addColorStop(1,dye.shade);
  paint(c,cloth,.89);
  if (cuff>4.71) {
    embroidery(c,.46*bend,cuff*.29,1.96+.23*beat,-.38*s);
    arc(c,dye.shade,.52, .41*bend,cuff*.55, .68*bend-1,cuff*.68, -1.91,cuff-.73);
  }
  if (p.outfit) sleeve(c,p,0,0,3.23,length,.5*bend,far);
  oval(c,0,cuff,flare,1.68,dye.deep,.73);
  arc(c,gold,.53,-flare+.39,cuff-.51,0,cuff-2.42,flare-.39,cuff-.51);
  c.translate(0,length);
  c.rotate(.53*wave*(p.sweep ?? sin(14*p.time)));
  if (p.mittens) {
    mitten(c,p,0,0,pad+.49);
  } else {
    oval(c,0,-1.32,1.54,1.76,'#dc776c',.63);
    if (wave) {
      for (let j=-1; j<=1; j++) {
        const d = wave*(1.31-.41*abs(j));
        oval(c,j*(1.23+.34*wave),1.18+d,.83,.71+d,skin,.37,-j*.19*wave);
      }
    }
    oval(c,0,0,pad,pad+.33,skin,.69);
    oval(c,0,.26,1.89,2.03,wash(c,-1.97,2.36,'#ffdfb6',skin,'#e58072'));
    oval(c,-s*(1.87+.46*wave),-.29,.92,1.35,skin,.47,s*(.43+.54*wave));
    if (wave) oval(c,0,1.46,2.19*wave,1.48*wave,skin);
    for (const j of sides) arc(c,'#b45e59',.37,j*.8,2.07+wave,j*.64,1.44,j*.74,1.02-.43*strike);
  }
  c.restore();
}

export function drawMerlin(c,p,eyes,pet) {
  const x = cos(p.facing), z = sin(p.facing), beat = p.beat || 0;
  const rest = max(p.sleep,p.curl,.06*(p.doze || 0));
  const walk = p.travel*(1-rest), hit = max(p.attack,p.drag), up = rise(p);
  const sway = walk*sin(2*p.stride-.32), ax = p.aimX || 0;
  const breath = .33*sin(2.36*p.time);
  const wall = p.wallSide || p.side || 1;
  const dodge = hasPawTarget(p) ? hit*unit((-p.aimY-3)/10)*unit((19-abs(ax))/10)*max(-1,min(1,1+ax/4)) : 0;
  const bx = mix(.24*hit*ax + 1.32*x*p.push + .57*sway - 3.19*dodge,wall*3.38,p.climb);
  const top = -24.77 + breath + .91*sway - 1.12*walk - 3.08*up + 1.13*(hit-up) + 9.71*rest;
  const hem = -1.13 + .31*sway - 1.22*walk - 3.96*max(p.climb,p.lift,p.jump) - .81*up;
  const drift = -.7*bx - walk*x*1.47 + .43*sin(2.04*p.time);
  const hx = bx + 1.34*x*(1-abs(dodge)) - 8.94*dodge + .61*p.gazeX + .47*p.turn;
  const hy = top - 7.41 + 3.62*rest - 1.79*p.stretch + breath + p.purr + (p.nod || 0) + .62*beat;
  const talk = p.action === 'speak' ? .54+.46*sin(17*p.time) : p.action === 'yawn' ? p.yawn ?? p.blink : p.speech || 0;
  const v = { p, pet, iris:eyes, dye:colors(p.look), x,z,beat,rest,walk,wall,hit,dodge,bx,top,hem,drift,hx,hy,talk };
  const arms = [reach(v,-1),reach(v,1)];
  c.lineJoin = c.lineCap = 'round';
  boots(c,v);
  for (const a of arms) if (a.far) arm(c,v,a);
  gown(c,v);
  for (const a of arms) if (!a.far && !a.strike) arm(c,v,a);
  head(c,v);
  for (const a of arms) if (a.strike) arm(c,v,a);
  const [first,next] = arms[0].weight>arms[1].weight ? arms : [arms[1],arms[0]];
  const hold = first.planted ? first : next.planted ? next : null;
  if (hold) c.anchor('paw',hold.tx,hold.ty,0);
  else {
    const gap = hypot(next.tx-first.tx,next.ty-first.ty);
    const share = min(next.weight/(first.weight+next.weight),.81*pad/max(.01,gap));
    c.anchor('paw',mix(first.tx,next.tx,share),mix(first.ty,next.ty,share),0);
  }
}
