// Native event counters survive a skipped WebView frame. Only their edges
// start gestures, and the service's monotonic clock also ends them.
const duration = { pat: 1.2, wave: 1.45, jump: .58, dizzy: 2.5 };

export function nextReaction(current, frame, last, reduced) {
  if (!last || frame.dragging) return null;
  const waved = frame.wave !== last.wave;
  if (waved || frame.tap !== last.tap) {
    return { action: waved && !reduced ? 'wave' : 'pat', start: frame.time };
  }
  const shake = !reduced && frame.reactToShake !== false;
  if (shake && frame.shake && frame.shake !== last.shake) {
    return { action: frame.shake < 0 ? 'dizzy' : 'jump', start: frame.time };
  }
  if (!current || frame.time - current.start >= duration[current.action]) return null;
  if (!shake && (current.action === 'jump' || current.action === 'dizzy')) return null;
  return current;
}
