"use strict";

// ES5 for the system Chakra engine. The native reader consumes one frame
// from the shared buffer, including the terminating zero returned by finish().
function createRecorder(buffer) {
  var c = {}, stack = [], colors = Object.create(null);
  var cursor, depth, clips, xx, xy, yx, yy, tx, ty;
  var tau = Math.PI * 2;

  // The current path survives save/restore and fillRect. Keep its coordinates
  // in device space and only send new segments when painting the same path.
  var path = [1], size, sent, startX, startY, x, y, closed;

  function reserve(n) {
    if (cursor + n >= buffer.length) throw new RangeError("Moss drawing buffer overflow");
  }

  function flushPath() {
    reserve(size - sent);
    while (sent < size) buffer[cursor++] = path[sent++];
  }

  c.beginPath = function () {
    size = 1;
    sent = 0;
    closed = false;
  };

  c.reset = function () {
    cursor = depth = clips = 0;
    xx = yy = 1;
    xy = yx = tx = ty = 0;
    c.lineCap = "butt";
    c.lineJoin = "miter";
    c.globalAlpha = c.lineWidth = 1;
    c.fillStyle = c.strokeStyle = "#000";
    c.beginPath();
  };

  c.finish = function () {
    if (size > 1) flushPath();
    reserve(0);
    buffer[cursor] = 0;
    return cursor + 1;
  };

  c.save = function () {
    var s = stack[depth] || (stack[depth] = {});
    depth++;
    s.xx = xx; s.xy = xy; s.yx = yx; s.yy = yy; s.tx = tx; s.ty = ty;
    s.clips = clips;
    s.fill = c.fillStyle; s.stroke = c.strokeStyle; s.alpha = c.globalAlpha;
    s.width = c.lineWidth; s.cap = c.lineCap; s.join = c.lineJoin;
  };

  c.restore = function () {
    if (!depth) return;
    var s = stack[--depth];
    reserve(clips - s.clips);
    while (clips > s.clips) {
      buffer[cursor++] = 10;
      clips--;
    }
    xx = s.xx; xy = s.xy; yx = s.yx; yy = s.yy; tx = s.tx; ty = s.ty;
    c.fillStyle = s.fill; c.strokeStyle = s.stroke; c.globalAlpha = s.alpha;
    c.lineWidth = s.width; c.lineCap = s.cap; c.lineJoin = s.join;
  };

  function X(u, v) { return tx + xx * u + xy * v; }
  function Y(u, v) { return ty + yx * u + yy * v; }

  // A scalar pen width approximates nonuniform scaling by its geometric mean.
  function scale() { return Math.sqrt(Math.abs(xx * yy - xy * yx)); }

  c.translate = function (u, v) {
    tx = X(u, v);
    ty = Y(u, v);
  };

  c.scale = function (u, v) {
    xx *= u; yx *= u;
    xy *= v; yy *= v;
  };

  c.rotate = function (angle) {
    var cos = Math.cos(angle), sin = Math.sin(angle), a = xx, b = yx;
    xx = a * cos + xy * sin; xy = xy * cos - a * sin;
    yx = b * cos + yy * sin; yy = yy * cos - b * sin;
  };

  function move(u, v) {
    path[size++] = 2;
    path[size++] = startX = x = u;
    path[size++] = startY = y = v;
    closed = false;
  }

  function line(u, v) {
    if (size === 1) return move(u, v);
    if (closed) move(x, y);
    path[size++] = 3;
    path[size++] = x = u;
    path[size++] = y = v;
  }

  function cubic(a, b, d, e, u, v) {
    if (size === 1) move(a, b);
    if (closed) move(x, y);
    path[size++] = 4;
    path[size++] = a; path[size++] = b;
    path[size++] = d; path[size++] = e;
    path[size++] = x = u; path[size++] = y = v;
  }

  c.moveTo = function (u, v) { move(X(u, v), Y(u, v)); };
  c.lineTo = function (u, v) { line(X(u, v), Y(u, v)); };

  c.bezierCurveTo = function (a, b, d, e, u, v) {
    cubic(X(a, b), Y(a, b), X(d, e), Y(d, e), X(u, v), Y(u, v));
  };

  c.quadraticCurveTo = function (a, b, u, v) {
    var cx = X(a, b), cy = Y(a, b), ex = X(u, v), ey = Y(u, v);
    if (size === 1) move(cx, cy);
    cubic((x + 2 * cx) / 3, (y + 2 * cy) / 3,
      (ex + 2 * cx) / 3, (ey + 2 * cy) / 3, ex, ey);
  };

  c.closePath = function () {
    if (size === 1 || closed) return;
    path[size++] = 5;
    x = startX; y = startY;
    closed = true;
  };

  c.ellipse = function (u, v, rx, ry, rotation, start, end, ccw) {
    if (rx < 0 || ry < 0) throw new RangeError("Negative ellipse radius");
    var sweep = ccw ? start - end : end - start;
    if (sweep < 0) sweep = sweep % tau + tau;
    if (sweep > tau) sweep = tau;
    // Transform the two radius vectors once. Their linear combination gives
    // each endpoint, and its derivative gives the tangent for the controls.
    var co = Math.cos(rotation), si = Math.sin(rotation);
    var ax = rx * (xx * co + xy * si), ay = rx * (yx * co + yy * si);
    var bx = ry * (xy * co - xx * si), by = ry * (yy * co - yx * si);
    var cx = X(u, v), cy = Y(u, v), cs = Math.cos(start), sn = Math.sin(start);
    var sx = cx + ax * cs + bx * sn, sy = cy + ay * cs + by * sn;
    if (size === 1 || x !== sx || y !== sy) line(sx, sy);
    if (!sweep) return;
    var count = Math.ceil(sweep / (Math.PI / 2));
    var step = (ccw ? -sweep : sweep) / count;
    var k = 4 / 3 * Math.tan(step / 4);
    for (var i = 1; i <= count; i++) {
      var a = x + k * (bx * cs - ax * sn), b = y + k * (by * cs - ay * sn);
      var angle = i === count && sweep === tau ? start : start + step * i;
      cs = Math.cos(angle); sn = Math.sin(angle);
      var ex = cx + ax * cs + bx * sn, ey = cy + ay * cs + by * sn;
      cubic(a, b, ex - k * (bx * cs - ax * sn), ey - k * (by * cs - ay * sn), ex, ey);
    }
  };

  c.arc = function (u, v, r, start, end, ccw) {
    c.ellipse(u, v, r, r, 0, start, end, ccw);
  };

  c.rect = function (u, v, w, h) {
    c.moveTo(u, v);
    c.lineTo(u + w, v);
    c.lineTo(u + w, v + h);
    c.lineTo(u, v + h);
    c.closePath();
  };

  c.roundRect = function (u, v, w, h, r) {
    if (r < 0) throw new RangeError("Negative corner radius");
    r = Math.min(r || 0, Math.abs(w) / 2, Math.abs(h) / 2);
    if (!r) return c.rect(u, v, w, h);
    var dx = w < 0 ? -r : r, dy = h < 0 ? -r : r;
    var right = u + w, bottom = v + h;
    var a = dx * .4477152501692066, b = dy * .4477152501692066;
    c.moveTo(u + dx, v);
    c.lineTo(right - dx, v);
    c.bezierCurveTo(right - a, v, right, v + b, right, v + dy);
    c.lineTo(right, bottom - dy);
    c.bezierCurveTo(right, bottom - b, right - a, bottom, right - dx, bottom);
    c.lineTo(u + dx, bottom);
    c.bezierCurveTo(u + a, bottom, u, bottom - b, u, bottom - dy);
    c.lineTo(u, v + dy);
    c.bezierCurveTo(u, v + b, u + a, v, u + dx, v);
    c.closePath();
    c.moveTo(u, v);
  };

  function argb(hex) {
    var color = colors[hex];
    if (color === undefined) {
      var n = parseInt(hex.slice(1), 16);
      if (hex.length === 4 || hex.length === 5) {
        if (hex.length === 4) n = (n << 4) | 15;
        color = ((n & 15) << 24 | (n & 0xf000) << 4 | n & 0xf00 | (n >> 4) & 15) * 17;
      } else {
        color = hex.length === 9 ? (n << 24) | (n >>> 8) : 0xff000000 | n;
      }
      colors[hex] = color;
    }
    return (Math.round((color >>> 24) * c.globalAlpha) << 24) | (color & 0xffffff);
  }

  function addColorStop(offset, color) {
    var stops = this.stops, i = stops.length;
    while (i && stops[i - 2] > offset) i -= 2;
    stops.splice(i, 0, offset, color);
  }

  c.createLinearGradient = function (x0, y0, x1, y1) {
    return { x0: x0, y0: y0, x1: x1, y1: y1, stops: [], addColorStop: addColorStop };
  };

  function paint() {
    var style = c.fillStyle;
    if (typeof style === "string") {
      reserve(2);
      buffer[cursor++] = 6;
      buffer[cursor++] = argb(style);
      return;
    }
    var stops = style.stops;
    reserve(6 + stops.length);
    buffer[cursor++] = 11;
    buffer[cursor++] = X(style.x0, style.y0); buffer[cursor++] = Y(style.x0, style.y0);
    buffer[cursor++] = X(style.x1, style.y1); buffer[cursor++] = Y(style.x1, style.y1);
    buffer[cursor++] = stops.length / 2;
    for (var i = 0; i < stops.length; i += 2) {
      buffer[cursor++] = stops[i];
      buffer[cursor++] = argb(stops[i + 1]);
    }
  }

  c.fill = function () {
    flushPath();
    paint();
  };

  c.fillRect = function (u, v, w, h) {
    if (!w || !h) return;
    reserve(14);
    buffer[cursor++] = 1;
    buffer[cursor++] = 2; buffer[cursor++] = X(u, v); buffer[cursor++] = Y(u, v);
    buffer[cursor++] = 3; buffer[cursor++] = X(u + w, v); buffer[cursor++] = Y(u + w, v);
    buffer[cursor++] = 3; buffer[cursor++] = X(u + w, v + h); buffer[cursor++] = Y(u + w, v + h);
    buffer[cursor++] = 3; buffer[cursor++] = X(u, v + h); buffer[cursor++] = Y(u, v + h);
    buffer[cursor++] = 5;
    paint();
    sent = 0;
  };

  c.stroke = function () {
    flushPath();
    reserve(3);
    buffer[cursor++] = 7;
    buffer[cursor++] = argb(c.strokeStyle);
    buffer[cursor++] = c.lineWidth * scale();
  };

  c.clip = function () {
    flushPath();
    reserve(1);
    buffer[cursor++] = 9;
    clips++;
  };

  function anchor(id, u, v, value) {
    reserve(5);
    buffer[cursor++] = 8;
    buffer[cursor++] = id;
    buffer[cursor++] = X(u, v);
    buffer[cursor++] = Y(u, v);
    buffer[cursor++] = value;
  }

  c.anchor = function (kind, u, v, value, turn) {
    if (kind === "head") {
      anchor(1, u, v, value * scale());
      // A face can turn independently of the body. Keep its signed
      // horizontal direction separate so older readers can skip it.
      if (typeof turn === "number") anchor(4, u, v, turn);
    } else if (kind === "paw") anchor(2, u, v, 0);
    else if (kind === "foot") anchor(3, u, v, value);
  };

  c.reset();
  return c;
}
