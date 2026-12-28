// A review URL contains only drawing coordinates and selections. Parse
// against the current catalog before creating a temporary Studio document.
export function reviewPose(hash, catalog, poses) {
  if (!hash.startsWith('#study=') || hash.length > 600) return null;
  const q = new URLSearchParams(hash.slice(1));
  const pet = catalog.pets.find(p => p.id === q.get('study'));
  const action = q.get('action');
  if (!pet || !Object.hasOwn(poses, action)) return null;
  const number = (name, low, high, initial = 0) => {
    if (!q.has(name)) return initial;
    const n = Number(q.get(name));
    return Number.isFinite(n) ? Math.max(low, Math.min(high, n)) : initial;
  };
  const pick = (key, options, fallback) => options.includes(q.get(key)) ? q.get(key) : fallback;
  return {
    pet, action, angle: Math.round(number('angle', -180, 180)),
    progress: number('time', 0, poses[action]) / poses[action],
    music: action !== 'Type' && q.get('music') === 'true',
    reach: action === 'Stand' ? Math.round(number('reach', -42, 42)) : 0,
    aimY: action === 'Stand' && q.has('aimY') ? number('aimY', -52, 34) : undefined,
    style: {
      outfit: pick('outfit', catalog.outfits, 'None'),
      thread: pick('thread', catalog.threads, 'Pine'),
      mittens: q.get('mittens') === 'true', anime: q.get('anime') === 'true',
      softness: Math.round(number('softness', 0, 100, 55)), preset: ''
    }
  };
}
