// The artist's head anchor is already in backing pixels, including rolls,
// crouches and sprite scale. Fit the same 48-unit headset as the desktop.
const ink = '#202038', brass = '#ffc466';
const rad = Math.PI / 180;

function stroke(c, color, width) {
  c.strokeStyle = color;
  c.lineWidth = width;
  c.stroke();
}

function cushion(c, x, width, side, beat) {
  c.beginPath();
  c.moveTo(x - side * 1.5, -8.5);
  c.lineTo(x, -4);
  stroke(c, ink, 4.3);
  stroke(c, brass, 2.2);
  c.save();
  c.translate(x, 1.8);
  c.rotate(7 * rad * side);
  c.scale(side * width, 1);

  function oval(color, x, y, rx, ry) {
    c.beginPath();
    c.ellipse(x, y, rx, ry, 0, 0, Math.PI * 2);
    c.fillStyle = color;
    c.fill();
  }
  oval(ink, -1, 0, 10.7, 10.8);
  oval('#494463', -2, -.3, 8.3, 9);
  oval(ink, 1, 0, 9.5, 10.4);
  oval('#197571', 1, 0, 8.1, 9);
  oval('#46c8b4', 1, -1, 8, 7.9);
  oval(brass, 1.8, 0, 6.35, 7.05);
  oval('#163642', 1.8, 0, 5.15, 5.85);
  oval('#caffef', -2.1, -6.4, 1.65, .8);
  c.beginPath();
  for (let i = -1; i <= 1; i++) {
    const h = i === 0 ? 2.35 + 1.6 * beat : .7 + (i < 0 ? 1.65 : 1.1) * beat;
    const u = 1.8 + 2.85 * i;
    c.moveTo(u, -h);
    c.lineTo(u, h);
  }
  stroke(c, `rgb(${129 + 126 * beat},${231 + 13 * beat},${199 - 23 * beat})`, 1.65);
  c.restore();
}

export function drawHeadphones(c, head, pose, pet) {
  if (!(head?.radius > 0) || !Number.isFinite(head.x + head.y + head.radius)) return;
  const facing = Math.cos(pose.facing);
  const turn = Math.abs(facing);
  const raisedEyes = pet === 'hermit' || pet === 'frog';
  const beat = Number.isFinite(pose.beat) ? Math.min(1, Math.max(0, pose.beat)) : 0;
  const near = 26 - 17 * turn * turn;
  const far = 1 - 1.85 * turn;
  const crown = -4 * turn;
  const sweep = 68 * rad * Math.min(1, (1 - turn) * 2.25);
  c.save();
  c.translate(head.x, head.y);
  // Midnight reports its head point just before applying local tilt.
  c.rotate((head.angle || 0) + (pet === 'midnight' ? pose.tilt || 0 : 0));
  c.scale(head.radius / (facing < 0 ? -24 : 24), head.radius / 21);
  c.lineCap = 'round';

  // The band is a continuous path. Let its far half disappear around the
  // crown at profile, skipping segments shorter than a quarter pixel.
  function band(color, width, y) {
    c.beginPath();
    c.ellipse(crown, y, near + crown, 22, 0, 202 * rad, 270 * rad);
    if (sweep * head.radius >= .25) c.ellipse(crown, y, 26 - crown, 22, 0, 270 * rad, 270 * rad + sweep);
    stroke(c, color, width);
  }
  if (raisedEyes) {
    // The stalks sit in front of the band. Paint it behind them, highlight
    // first, so the strap never crosses a pupil as the head turns.
    c.translate(0, 3);
    c.save();
    c.globalCompositeOperation = 'destination-over';
    c.scale(1, 1.29);
    band('#8cebd6', 1.15, -1);
    band('#218e88', 3.2, -.25);
    band(ink, 5.8, 0);
    c.restore();
  } else {
    band(ink, 5.8, 0);
    band('#218e88', 3.2, -.25);
    band('#8cebd6', 1.15, -1);
  }
  if (far > .03) cushion(c, 26, .62 * far, 1, beat);
  cushion(c, -near, .62 + .38 * turn, -1, beat);
  c.restore();
}
