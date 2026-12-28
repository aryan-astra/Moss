const rgb = /^#[0-9a-f]{6}$/i;

function color(value) {
  if (typeof value !== 'string') return;
  const hex = value.trim();
  if (rgb.test(hex)) return hex.toLowerCase();
}

function size(value) {
  if (typeof value === 'string' && value.trim()) value = +value;
  return typeof value === 'number' && isFinite(value) ? Math.max(.75, Math.min(1.25, value)) : 1;
}

// Attribute values arrive as strings, while native clients supply numbers.
// Missing colours let the artist use each pet's own palette.
export function normalizeLook(input) {
  const look = input || {};
  return {
    coatColor: color(look.coatColor),
    eyeColor: color(look.eyeColor),
    earColor: color(look.earColor),
    eyeSize: size(look.eyeSize),
    earSize: size(look.earSize),
  };
}

function expand(hex) {
  if (typeof hex !== 'string' || !/^#(?:[a-f\d]{3,4}|[a-f\d]{6}|[a-f\d]{8})$/i.test(hex)) return;
  return hex.length <= 5 ? '#' + hex.slice(1).replace(/./g, '$&$&') : hex;
}

// Encoded sRGB brightness on the same 0–255 scale as an ink channel.
export function luma(hex) {
  const n = parseInt(hex.slice(1, 7), 16);
  return (54 * (n >> 16) + 183 * ((n >> 8) & 255) + 19 * (n & 255)) / 256;
}

// Only the border of a filled shape goes through here. The artists use
// hairlines through .63 for small details (eye rims, noses and pins).
// Work in brush units so a blink, a turn or a DPI change never switches a
// line on or off. Freehand strokes and the colored cores of limbs stay intact.
export function border(c, width, ink) {
  if (!width) return;
  if (ink) c.strokeStyle = ink;
  c.lineWidth = width;
  if (!c.singleOutline || width < .64) c.stroke();
}

// Move the reference swatch to the chosen colour. Retain the relative depth
// of neighbouring shadows and highlights, including the original opacity.
export function tint(originalHex, targetHex, referenceHex) {
  if (typeof targetHex !== 'string' || !rgb.test(targetHex)) return originalHex;
  const source = expand(originalHex);
  const base = referenceHex == null ? source : expand(referenceHex);
  if (!source || !base) return originalHex;
  const light = luma(base);
  const delta = luma(source) - light;
  const alpha = source.slice(7);
  if (!delta) return targetHex + alpha;
  const end = delta < 0 ? 0 : 255;
  const amount = Math.abs(delta) / Math.max(1, Math.abs(end - light));
  const target = parseInt(targetHex.slice(1), 16);
  function channel(shift) {
    const n = (target >> shift) & 255;
    return Math.round(n + (end - n) * amount);
  }
  const result = (1 << 24) + (channel(16) << 16) + (channel(8) << 8) + channel(0);
  return '#' + result.toString(16).slice(1) + alpha;
}
