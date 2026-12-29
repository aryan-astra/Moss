import { gripWeights } from './bears.js';
import { contactPoint } from './footing.js';
import { hasPawTarget, pawStep } from './gait.js';
import { tint } from './look.js';
import { clearFace, limitReach, localHand, rise } from './reach.js';
import { arc, cream, eye, ink, oval, paint, sides, unit, wash } from './visitorart.js';
import { wallHold } from './visitors.js';
import { garment, mitten, sleeve } from './wardrobe.js';

const { abs, atan2, cos, hypot, max, min, PI, sin } = Math;
const mix = (a,b,t) => a + (b-a)*t;
const colors = {
  possum: ['#99a6bb','#657089','#343047','#dde8f0','#f5a5ab','#7397ad'],
  otter:  ['#b66b42','#84412d','#583036','#edac6e','#ef987c','#86bcaf'],
  bao:    ['#f4a449','#bd5c2f','#844027','#ffdc88','#95c84b','#996043'],
};

function palette(pet, look = {}) {
  const [base, shade, stripe, light, ear, iris] = colors[pet];
  const dye = color => tint(color, look.coatColor, base);
  return {
    coat: look.coatColor || base, shade: dye(shade), stripe: dye(stripe), light: dye(light),
    ear: look.earColor || ear, eye: look.eyeColor || iris,
    ears: look.earSize || 1, eyes: look.eyeSize || 1,
  };
}

// The base trails along the spine. The end curls to one side so it
// remains visible head-on and crosses behind the body during the turn.
function tail(c,v) {
  const { p, bx, by, x, z, rest, walk, dye, beat } = v;
  const wave = sin(2.94*p.time) + walk*sin(p.stride-.67) + beat - p.turn;
  const turn = -x-.86*z;
  const width = 1.07*turn/hypot(.54,turn);
  if (abs(width) < .06) return;
  c.save();
  c.translate(bx-3.6*x, by+4);
  c.scale(width,1);
  if (v.possum) {
    const h = -13 + 6*rest + 1.22*wave;
    const end = 18 + .73*wave;
    // A single continuous spiral, with short rings on its bare section.
    c.beginPath();
    c.moveTo(0,0);
    c.bezierCurveTo(9,6, end+4,5, end+4,h+4);
    c.bezierCurveTo(end+4,h-3, end-5.7,h-3.4, end-5.6,h+2.58);
    c.bezierCurveTo(end-5.56,h+6.13, end-.95,h+6.63, end-.75,h+3.5);
    if (!c.singleOutline) paint(c,null,3.86);
    paint(c,null,2.32,'#ee929d');
    arc(c,'#ffd1c2',.76, end+2.77,h+1.09, end,h-2.59, end-3.16,h-.3);
    for (let i=0; i<3; i++) {
      const t = i*.062;
      const u = end+4-(end-5)*3*t*t*(1-t)-(end+4)*t*t*t;
      const y = (h+4)*(1-t)**3+15*t*(1-t)**2+18*t*t*(1-t);
      arc(c,'#cd627c',.48,u-.92,y,u,y+.49,u+.85,y+.12);
    }
    arc(c,dye.shade,4.34,0,0,3,2.12,7.42,2.58);
  } else {
    const lift = 2.4*wave - 5*walk;
    c.beginPath();
    c.moveTo(0,-4.18);
    c.bezierCurveTo(9,-6.16, 10.75,3.1, 21.25,-4.37+lift);
    c.bezierCurveTo(26.45,-7.98+lift, 23.43,3.14+lift, 14,4.76);
    c.quadraticCurveTo(3.3,6.77,0,3);
    c.quadraticCurveTo(-5,-.5,0,-4.18);
    c.closePath();
    paint(c,wash(c,-5,5,dye.light,dye.coat,dye.stripe),1);
    arc(c,dye.light,.76,14,.38,18.17,.12+lift,21.11,-2.38+lift);
  }
  c.restore();
}

function ears(c,v,x,z) {
  const { dye, beat, possum, rest, p } = v;
  for (const s of sides) {
    const depth = -s*x;
    c.save();
    c.translate((possum ? 7.8 : 9.47)*s*(1-.36*x*x)-3.12*x, -5.61-.71*depth);
    c.rotate(s*(.48+.33*rest+.18*beat+.09*sin(5*p.time+s)));
    c.scale(dye.ears*s*(1-.28*max(0,-depth)),dye.ears);
    const r = possum ? 3.93 : 2.91;
    const h = possum ? -1.73 : -.34;
    oval(c,0,h,r,1.09*r,possum ? dye.stripe : dye.shade,.99);
    if (z > -.5) {
      c.globalAlpha = unit((z+.5)*2);
      oval(c,.04,h+.31,r*.63,r*.68,dye.ear);
      arc(c,possum ? '#c36b86' : dye.stripe,.74, -.15*r,h+.35*r,-.51*r,h-.21*r,.2*r,h-.26*r);
    }
    c.restore();
  }
}

function muzzle(c,v,x,z) {
  const { p, possum, talk, beat } = v;
  const sniff = p.action === 'sniff' ? .53*sin(22*p.time) : 0;
  c.save();
  // Once the nose turns away, tuck it behind the cheek before fading it.
  const reach = (possum ? 12.95 : 10.54)-4.51*unit(-z/.36);
  c.translate(x*reach, (possum ? 4.14 : 3.24) + sniff - .34*abs(x));
  if (possum) {
    // Extend the pale blaze into a tapered, upturned snout in profile.
    c.beginPath();
    c.moveTo(-3-4.67*x,-2.25);
    c.quadraticCurveTo(-2.14-3.49*x,2.84,-1.34,2.69);
    c.quadraticCurveTo(.05,3.28,1.34,2.69);
    c.quadraticCurveTo(2.14-3.49*x,2.84,3-4.67*x,-2.25);
    c.quadraticCurveTo(-4*x,-4.94,-3-4.67*x,-2.25);
    paint(c,'#fff3de');
  } else {
    for (const s of sides) oval(c,s*1.84-1.9*x,.96,3.08,2.48,'#fff2d4');
    for (const s of sides) {
      const w = unit(1-1.63*s*x);
      if (w < .08) continue;
      const root = 3.02*s - 2.15*x;
      oval(c,root,1,.31,.32,'#ad694b');
      oval(c,root-.71*s,1.74,.29,.26,'#ad694b');
      for (const j of sides) arc(c,'#583036',.43,root+s,1+j*.55,
        root+s*(1+3.71*w),1+j*1.36,root+s*(1+7.81*w),1+(1+j*(2.24+.49*beat))*w);
    }
  }
  c.scale(1-.35*abs(x),1);
  if (talk > .05) {
    oval(c,0,1.78,1.4,1.73*talk,ink,.42);
    oval(c,0,1.78+.88*talk,.91,.59*talk,'#ff958a');
  }
  for (const s of sides) arc(c,ink,.59,0,1.01,s*.74,2.41,s*1.78,1.24);
  if (possum) {
    oval(c,0,-.1,1.71,1.21,'#ee8292',.56);
  } else {
    c.beginPath();
    c.moveTo(-2,-.19);
    c.bezierCurveTo(-2,-1.65,2,-1.65,2,-.19);
    c.quadraticCurveTo(1.94,.73,0,1.29);
    c.quadraticCurveTo(-1.94,.73,-2,-.19);
    paint(c,ink);
  }
  oval(c,-.47,-.52,.55,.23,possum ? cream : '#ceab93',0,-.29);
  c.restore();
}

function fur(c,v,x,z) {
  const { dye, possum } = v;
  ears(c,v,x,z);
  const w = possum ? 10.52 : 11.65;
  c.beginPath();
  c.moveTo(0,-9.74);
  c.bezierCurveTo(w*.67,-9.74,w,-5.31,w,.42);
  c.bezierCurveTo(w,6.14,6.93,9.16,0,9.16);
  c.bezierCurveTo(-6.93,9.16,-w,6.14,-w,.42);
  c.bezierCurveTo(-w,-5.31,-w*.67,-9.74,0,-9.74);
  c.closePath();
  paint(c,wash(c,-10,9,dye.light,dye.coat,dye.shade),1.04);
  c.save();
  c.clip();
  if (z > -.44) {
    c.globalAlpha = unit((z+.44)/.35);
    c.translate(7.21*x,0);
    if (possum) {
      c.beginPath();
      c.moveTo(0,-3.42);
      c.bezierCurveTo(6.47,-9.47, 11.67,-.56, 6.68,4.65);
      c.quadraticCurveTo(4.38,6.79,0,8.84);
      c.quadraticCurveTo(-4.38,6.79,-6.68,4.65);
      c.bezierCurveTo(-11.67,-.56,-6.47,-9.47,0,-3.42);
      paint(c,'#fff3de');
      oval(c,0,-6.7,.82,1.61,dye.shade,0,.16);
    } else {
      oval(c,0,6.32,10.13,5.27,'#ffe3b6');
      for (const s of sides) oval(c,4.93*s,-3.19,1.67,.64,'#ffe3b6',0,s*.26);
    }
  }
  c.restore();
  if (possum) {
    c.beginPath();
    c.moveTo(-4.13,-8.24);
    c.quadraticCurveTo(-3.66,-10.6,.63,-11.74);
    c.lineTo(-.23,-10.09);
    c.quadraticCurveTo(1.69,-11.47,3.74,-10.68);
    c.lineTo(2.42,-8.45);
    paint(c,dye.light,.83);
  }
  oval(c,-4.28,-7.06,1.63,.57,'#fff8df99',0,-.35);
  oval(c,-1.95,-7.79,.41,.34,'#fff8df99');
}

function bun(c,v,yaw) {
  const { dye, beat } = v;
  // Two lettuce frills wrap the lower edge. The outer leaves lift to
  // music and use the ear controls, just as the other two visitors do.
  c.save();
  c.translate(0,5.54);
  c.scale(1+.22*(dye.ears-1),dye.ears);
  const lift = 1.31*beat;
  c.beginPath();
  c.moveTo(-12.14,-3);
  c.bezierCurveTo(-17.32,-2-lift, -14.1,2.43-lift,-11.54,1.28);
  c.quadraticCurveTo(-10.41,4.59,-7.13,2.09);
  c.quadraticCurveTo(-5.2,5.32,-2.13,2.81);
  c.quadraticCurveTo(.22,5.94,3.29,2.61);
  c.quadraticCurveTo(6.49,5.31,8.19,1.97);
  c.quadraticCurveTo(11.69,4.31,11.95,1.17);
  c.bezierCurveTo(15.81,2.2-lift,16.39,-2.68-lift,11,-3);
  c.closePath();
  paint(c,wash(c,-1,4,'#e5fa86',dye.ear,'#559545'),.87);
  for (const s of sides) {
    arc(c,'#e7fc9f',.61,9.28*s,1.27,10.57*s,1.73,11.01*s,.65);
    arc(c,'#e7fc9f',.57,4.06*s,1.93,5.76*s,2.99,6.46*s,1.65);
  }
  c.restore();

  c.beginPath();
  c.moveTo(0,-9.24);
  c.bezierCurveTo(8.54,-9.24,12.81,-4.05,12.96,2.42);
  c.quadraticCurveTo(13.06,5.98,8.51,6.36);
  c.quadraticCurveTo(0,7.43,-8.51,6.36);
  c.quadraticCurveTo(-13.06,5.98,-12.96,2.42);
  c.bezierCurveTo(-12.81,-4.05,-8.54,-9.24,0,-9.24);
  c.closePath();
  paint(c,wash(c,-9,7,dye.light,dye.coat,dye.shade),1.01);
  c.save();
  c.clip();
  oval(c,0,4.21,12.64,4.97,'#fff0c451');
  // Stagger two rings of sesame. Each seed narrows as it rounds the bun.
  for (let row=0; row<2; row++) {
    const count = row ? 10 : 7;
    for (let i=0; i<count; i++) {
      const a = yaw + 2*PI*i/count + row*.39;
      const depth = sin(a);
      if (depth <= .05) continue;
      const u = cos(a)*(row ? 10.5 : 7.49);
      const w = (row ? -3.71 : -6.43) - .91*(1-depth) + .29*sin(14*i);
      const slant = .77*sin(4.13*i+row);
      oval(c,u,w+.24,.62*depth,1.07,dye.shade,0,slant);
      oval(c,u,w,.62*depth,1.04,'#fff0c4',0,slant);
    }
  }
  c.restore();
}

function face(c,v) {
  const { p, iris, hx, hy, possum, bao, rest, talk } = v;
  const yaw = p.facing + .14*p.turn + .14*(p.gazeY*v.x-p.gazeX*v.z);
  const x = cos(yaw), z = sin(yaw);
  c.save();
  c.translate(hx,hy);
  c.rotate((p.tilt+.18*rest+.11*p.purr-.13*x*v.up)*(bao ? .55 : 1));
  if (iris) c.scale(1.04,1.04);
  c.anchor('head',0,0,bao ? 12.5 : 11);
  if (bao) bun(c,v,yaw);
  else fur(c,v,x,z);
  c.globalAlpha = unit((z+.41)/.26);
  if (z > -.41) {
    for (const s of sides) {
      const visible = unit((z+.37-.96*s*x)*2.31);
      if (visible < .05) continue;
      const w = visible*(1-.22*max(0,s*x));
      const u = (bao ? 8.76 : 7.17)*x + (possum ? 4.09 : 4.81)*s*(.61+.39*abs(z));
      const y = bao ? .76 : possum ? -.14 : -.62;
      oval(c,u+1.38*s*w,y+3.12,1.67*w,.84,'#f88b80');
      eye(c,v,u,y,possum ? 1.68 : 1.82,w);
    }
    if (bao) {
      c.translate(x*10.42,2.23);
      c.scale(1-.47*x*x,1);
      if (talk > .05) {
        oval(c,0,.72,1.71,1.84*talk,ink);
        oval(c,0,.72+talk,.96,.52*talk,'#ff8474');
      } else arc(c,ink,.79,-1.65,-.2,0,2.57,1.65,-.2);
    } else muzzle(c,v,x,z);
  }
  c.restore();
}

// A scallop nestled between Otter's palms. Each rib fans out from the hinge.
function shell(c,v) {
  const { bx, by, x, z, beat, carry } = v;
  c.save();
  c.translate(bx+7.23*x,by+1.67-.68*beat);
  c.scale(carry*(.41+.59*z),carry);
  c.rotate(.13*x+.09*beat);
  c.beginPath();
  c.moveTo(-1.79,2.87);
  c.bezierCurveTo(-2.16,1.24,-6.16,-.38,-4.51,-2.58);
  c.quadraticCurveTo(-4.25,-3.31,-3.27,-3.01);
  c.quadraticCurveTo(-2.86,-4.67,-1.31,-3.79);
  c.quadraticCurveTo(0,-5.66,1.31,-3.79);
  c.quadraticCurveTo(2.86,-4.67,3.27,-3.01);
  c.bezierCurveTo(7.18,-3.43,2.41,1.67,1.79,2.87);
  c.closePath();
  paint(c,wash(c,-4,3,'#ffdeaf','#ff9687','#cd4e69'),.79);
  for (let i=-2; i<=2; i++) {
    arc(c,'#ffedcc',.49,.49*i,2.09,1.03*i,-.68,1.7*i,-3.43+.33*i*i);
  }
  oval(c,0,2.56,1.95,.64,'#ffcd9f');
  c.restore();
}

function torso(c,v) {
  const { p, dye, x, z, bx, by, rx, ry, bao, possum } = v;
  const fur = wash(c,by-ry,by+ry,dye.light,dye.coat,dye.shade);
  if (bao) {
    c.save();
    c.translate(bx,by);
    c.scale(rx/11,ry/7);
    c.beginPath();
    c.roundRect(-11,-6,22,12.84,4.35);
    paint(c,fur,.95);
    c.beginPath();
    c.roundRect(-11.86,-4.65,23.72,8.46,3.61);
    paint(c,wash(c,-4,4,'#b95e35',dye.stripe,'#572933'),.92);
    c.beginPath();
    c.moveTo(-11,-2);
    c.quadraticCurveTo(-8.76,1.88,-5.72,3.89);
    c.quadraticCurveTo(-3.28,.31,11.36,.09);
    c.lineTo(11.36,-3.4);
    c.closePath();
    paint(c,'#ffcb46',.71);
    oval(c,0,-1.88,11.8,2.95,'#de5844',.73);
    c.restore();
  } else {
    oval(c,bx,by,rx,ry,fur,1.02);
    if (z > -.34) {
      c.save();
      c.clip();
      c.globalAlpha = unit((z+.34)/.29);
      oval(c,bx+5.56*x,by-.17,rx*(.36+.33*max(z,0)),ry*.82,possum ? '#fff3de' : '#ffe3b6');
      c.restore();
    }
  }
  garment(c,p,bx,by,rx,ry,0,z);
  if (bao && z > .02) {
    c.save();
    c.translate(bx+10.41*x,by+2.49);
    c.scale(z,1);
    c.rotate(-.26);
    oval(c,0,0,2.79,2.4,'#559545',.58);
    oval(c,0,0,2.16,1.8,'#c6df62');
    for (const s of sides) oval(c,s*.72,0,.42,.59,'#548d39');
    c.restore();
  }
}

function feet(c,v) {
  const { p, dye, x, z, bx, by, rx, ry, rest, walk, wall, bao, pawColor } = v;
  for (const s of sides) {
    const phase = p.stride + (s > 0 ? PI : 0);
    const step = pawStep(phase,p.strideDistance || 24,.5-.14*p.sprint);
    const lift = max(p.jump,p.climb,p.lift,p.curl,step.lift*walk);
    const stride = walk*step.forward, across = s*rx*.49;
    const height = bao ? 1.79 : 1.63;
    let tx = stride*x + across*z + 1.2*s*rest + (1-walk)*s*1.91*x*x;
    let ty = .62*(stride*z-across*x)*walk - height - 5.17*lift + .79*v.settle;
    if (p.climb) {
      const grip = wallHold(v,s,true);
      tx = mix(tx,grip.x,p.climb);
      ty = mix(ty,grip.y,p.climb);
    }
    if (p.plant) [tx,ty] = contactPoint(p,0,s,tx,ty,lift);
    const hipX = bx+mix(across*z,2.61*wall+s,p.climb), hipY = by+.47*ry;
    const kneeX = .54*hipX+.46*tx+2.67*x-3.11*wall*p.climb;
    const width = bao ? 3.57 : 4.81;
    if (!c.singleOutline) arc(c,ink,width+1.36,hipX,hipY,kneeX,ty-1,tx,ty-1);
    arc(c,dye.shade,width,hipX,hipY,kneeX,ty-1,tx,ty-1);
    oval(c,tx,ty,3.21,height,pawColor,.81,walk*step.roll*.18);
    if (!bao) {
      for (const j of sides) arc(c,v.possum ? '#cc677c' : dye.light,.46,
        tx+.73*j,ty+1.29,tx+.54*j,ty+.84,tx+.63*j,ty+.44);
    }
    c.anchor('foot',tx,ty+height,1-lift);
  }
}

// Solve a shared target in shoulder space before spacing the two pads.
// During pickup, let the second hand reach its destination before it
// acquires any of the load from the first.
function hands(v) {
  const { p, x, z, bx, by, hx, hy, rx, up, rest, walk, carry, wall, pad, possum, bao } = v;
  const hit = max(p.attack,p.drag);
  const span = bao ? 16.71 : 17.91;
  const shoulder = rx*(.67-.28*hit);
  const cx = bx+x*1.42;
  const cy = by-(bao ? .52 : 2.31)-2.17*hit-2.47*up;
  const aimed = hasPawTarget(p);
  const ax = aimed ? p.aimX : cx+11*x;
  const ay = aimed ? p.aimY-18 : cy-1.84;
  const roll = atan2(ax-cx,max(4,cy-ay));
  const dx = pad*.82*cos(roll), dy = pad*.82*sin(roll);
  const room = span-hypot(shoulder*z-dx,dy);
  const [gx,gy] = limitReach(cx,cy,ax,ay,room);
  const arms = [];
  for (const s of sides) {
    const [reach,weight] = !p.side || p.side === s ? gripWeights(p,s) : [0,0];
    const strike = hit*reach;
    const sx = mix(cx+s*shoulder*z,bx+wall*4.71+s*.87,p.climb);
    const sy = mix(cy,by-4.2,p.climb);
    const cheer = p.action === 'wave';
    const groom = p.action === 'groom';
    const wind = max(0,p.paw-hit)*reach*(1-p.climb);
    const raised = max(wind,p.stretch,.67*p.jump);
    const sweep = p.sweep || 0;
    // Sweep across the viewer in profile, out from the cheek head-on.
    // A far hand first clears its own shoulder before it comes forward.
    const forward = 1.46+(16.7+1.21*sweep)*x*x*unit(1+4*s*x*z);
    const [u,w] = localHand(p,s,sx,sy,cheer ? 12.45+2.47*sweep : groom ? -.35 : 7.41,
      cheer ? forward : 5.73,groom ? -6.97 : cheer ? -12+.83*sweep : -6.74);
    const swing = s*walk*cos(p.stride);
    const peek = possum ? (1-walk)*(1-rest)*(.5+.5*sin(2.09*p.time)) : 0;
    let tx = sx + (bao ? 2.44 : -2.36)*s*z + x*(3.45+4.53*swing) + s*z*peek;
    let ty = sy + 4.27 + 1.72*s*walk*sin(p.stride) - 3.28*peek + 1.63*rest;
    tx = mix(tx,bx+7.23*x+3.89*s*z,carry);
    ty = mix(ty,by+2.38-.68*v.beat,carry);
    tx = mix(tx,u,raised);
    ty = mix(ty,w,raised);
    if (strike) {
      const join = p.side ? 0 : gripWeights(p,-s)[0];
      tx = mix(tx,mix(aimed ? ax : u,gx+s*dx,join),strike);
      ty = mix(ty,mix(aimed ? ay : w,gy+s*dy,join),strike);
    }
    const clearance = strike ? unit(((p.aimY || 0)+16)/6) : raised && !groom ? 1 : 0;
    const [ex,ey] = limitReach(sx,sy,tx,ty,span);
    if (clearance) {
      const [px,py] = clearFace(sx,sy,tx,ty,span,hx,hy,bao ? 14.76 : 13.67,10.14);
      tx = mix(ex,px,clearance);
      ty = mix(ey,py,clearance);
    } else {
      tx = ex;
      ty = ey;
    }
    let loaded = false;
    if (p.climb) {
      const grip = wallHold(v,s,false);
      tx = mix(tx,grip.x,p.climb);
      ty = mix(ty,grip.y,p.climb);
      loaded = grip.planted;
    }
    // Work uses the seated pose and supplies its own forearms. Fold the
    // resting hands in the lap under the torso instead of drawing two sets.
    const seated = v.folded > .8 && !walk;
    const far = !strike && !p.climb && (seated || s*x > .54 || z < -.32);
    const front = strike || p.climb || groom || peek;
    arms.push({ s,sx,sy,tx,ty,weight,far,front,loaded,open:max(strike,raised,p.climb) });
  }
  return arms;
}

function arm(c,v,a) {
  const { p, dye, pad, bao, z } = v;
  const { s, sx, sy, tx, ty, far, open } = a;
  const length = hypot(tx-sx,ty-sy);
  const width = bao ? 1.79 : 2.22;
  const bend = (1.32+open*1.18) * ((ty-sy)*s*z-(tx-sx))/max(6,length);
  c.save();
  c.translate(sx,sy);
  c.rotate(atan2(sx-tx,ty-sy));
  c.beginPath();
  c.moveTo(-width,0);
  c.quadraticCurveTo(2*bend-width,.46*length,-pad*.69,length);
  c.lineTo(pad*.69,length);
  c.quadraticCurveTo(2*bend+width,.46*length,width,0);
  c.quadraticCurveTo(0,-1.69*width,-width,0);
  paint(c,far ? dye.shade : wash(c,0,max(1,length),dye.coat,dye.coat,dye.shade),.86);
  if (p.outfit) sleeve(c,p,0,0,width,length,bend,far);
  c.restore();
}

function paw(c,v,a) {
  const { p, pad, pawColor, possum, bao } = v;
  const { sx, sy, tx, ty, open } = a;
  c.save();
  c.translate(tx,ty);
  c.rotate(atan2(sx-tx,ty-sy));
  oval(c,0,0,pad,pad,pawColor,.77);
  if (open > .1 && !p.mittens) {
    const detail = possum ? '#d65879' : bao ? '#da7634' : '#ef987c';
    oval(c,0,-.48,1.07,.87,detail);
    for (const s of sides) oval(c,.92*s,.89,.42,.54,detail,0,s*.32);
    oval(c,0,1.23,.37,.46,detail);
  } else oval(c,-.67,.94,.86,.29,'#fff7e454',0,.44);
  if (p.mittens) mitten(c,p,0,0,pad);
  c.restore();
}

function contact(c,arms,pad) {
  const [a,b] = arms[1].loaded || (!arms[0].loaded && arms[1].weight > arms[0].weight)
    ? [arms[1],arms[0]] : arms;
  const gap = hypot(b.tx-a.tx,b.ty-a.ty);
  const share = a.loaded ? 0 : min(b.weight/(a.weight+b.weight),.82*pad/max(.01,gap));
  c.anchor('paw',mix(a.tx,b.tx,share),mix(a.ty,b.ty,share),0);
}

export function drawRiverside(c,p,iris,pet) {
  const possum = pet === 'possum', bao = pet === 'bao';
  const x = cos(p.facing), z = sin(p.facing), beat = p.beat || 0;
  const dye = palette(pet,p.look);
  const rest = max(p.sleep,.8*p.curl);
  const walk = p.travel*(1-rest);
  const wall = p.wallSide || p.side || 1;
  const hit = max(p.attack,p.drag), up = rise(p);
  const lean = hit*(p.aimX || 0)/23;
  const sway = walk*sin(2*p.stride-.63);
  const breath = .43*sin(p.time*2.46);
  const rx = (bao ? 11.21 : possum ? 8.72 : 9.27)+.91*rest-.52*up;
  const ry = (bao ? 7.33 : possum ? 9.02 : 9.84)-1.21*rest+1.39*up;
  // Lean beside the contact path while the wrist crosses eye level.
  // The moving support paw has no influence on the direction of this lean.
  const aim = p.aimX || 0;
  const lane = max(-1,min(1,aim/5+.95));
  const dodge = hasPawTarget(p) ? hit*unit((5-p.aimY)/9)*unit((23-abs(aim))/10)*lane : 0;
  const shift = 4.97*dodge*unit(1-abs(aim)/15);
  const bx = mix(5.61*lean+.67*sway+.92*p.turn+1.31*x*p.push-shift,wall*4.23,p.climb);
  // The fox den has a lower rim. Rest Otter's belly on the bed and let
  // the hind feet spill just over its edge as the legs fold under it.
  const settle = pet === 'otter' ? 2.84*p.sleep : 0;
  const by = mix(-ry-3.29-4.1*up+.81*p.sit+.66*rest+breath+.79*sway-1.37*walk+settle,-15+.81*sway,p.climb);
  const hx = bx+mix((bao ? 1.17 : 2.73)*x*(1-abs(dodge))-7.17*dodge-1.31*lean,-wall*3.58,p.climb)+.56*p.gazeX;
  const hy = by-(bao ? 10.41 : 12.82)+4.55*rest+1.16*p.purr-.91*p.stretch+.43*sway+.59*breath+1.31*up+(p.nod || 0);
  const talk = p.action === 'speak' ? .54+.46*sin(17*p.time) : p.action === 'yawn' ? p.yawn ?? p.blink : p.speech || 0;
  // Let the shell come back with the arms as Otter rises, even after
  // the eyes have already opened.
  const folded = p.action === 'sit' || p.yawn != null ? 1 : p.action === 'wake' ? p.sit || 0 : p.doze || 0;
  const carry = pet === 'otter'
    ? unit(1-max(p.paw,hit,p.stretch,p.jump,p.climb,walk,rest,folded))*unit(1+3*z) : 0;
  const pad = bao ? 2.32 : possum ? 2.21 : 2.49;
  const pawColor = bao ? dye.light : possum ? '#ffb7b0' : dye.stripe;
  const v = { p,iris,pet,possum,bao,x,z,dye,beat,up,rest,walk,wall,rx,ry,bx,by,hx,hy,talk,folded,carry,pad,pawColor,settle };
  const arms = hands(v);
  c.lineCap = c.lineJoin = 'round';
  const nearTail = !bao && z < -.36 && abs(x+.86*z) > .38;
  if (!bao && !nearTail) tail(c,v);
  feet(c,v);
  for (const a of arms) if (a.far) {
    arm(c,v,a);
    paw(c,v,a);
  }
  torso(c,v);
  if (nearTail) tail(c,v);
  if (carry > .02) shell(c,v);
  for (const a of arms) if (!a.far) {
    arm(c,v,a);
    if (!a.front) paw(c,v,a);
  }
  face(c,v);
  for (const a of arms) if (!a.far && a.front) paw(c,v,a);
  contact(c,arms,pad);
}
