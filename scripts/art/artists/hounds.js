// Length is relative to Pip's back. Height adds drawing units to the legs.
// Chest radius, full reaching span and paw width give each build its own silhouette.
// Build both styles once so choosing a coat doesn't allocate per frame.
export const hounds = {};

function breed(name, shape, natural, anime) {
  function coat([coat, shade, dark, eye]) {
    return { name, ...shape, coat, shade, dark, eye };
  }
  hounds[name] = { original: coat(natural), anime: coat(anime) };
}

breed('pip', {
  chest: 6.6, span: 18.6, paw: 1.02,
  length: 1, height: 0, head: 1, ears: 'drop', tail: 'flag', wag: 8.1,
}, ['#df9b58', '#bf7541', '#82432f', '#b66934'], ['#f7b263', '#de8246', '#9a503e', '#f7973b']);
breed('rocky', {
  chest: 5.86, span: 18.6, paw: .91,
  length: .92, height: 1.12, head: .98, ears: 'flop', tail: 'whip', wag: 9.3,
}, ['#ffeb91', '#e4b753', '#b3783a', '#382538'], ['#ffef85', '#efb74e', '#c27531', '#774133']);
breed('ember', {
  chest: 6.25, span: 18.9, paw: 0.92,
  length: 1, height: 0, head: 1, ears: 'point', tail: 'brush', wag: 3.3,
}, ['#ed7937', '#c95129', '#54312d', '#cb7036'], ['#ff8538', '#dc502e', '#523139', '#ffb225']);
breed('spitz', {
  chest: 7.15, span: 17.8, paw: 1.02,
  length: .86, height: -.9, head: 1.09, ears: 'point', tail: 'curl', wag: 6.3,
}, ['#fffaf2', '#ddd8dc', '#f5e6dc', '#699fc6'], ['#fffdf9', '#dad6ef', '#f5e5e2', '#54c7f7']);
breed('collie', {
  chest: 6.9, span: 19.6, paw: 1,
  length: 1.11, height: 1.32, head: 1.02, ears: 'tip', tail: 'brush', wag: 5.7,
}, ['#404356', '#2c2e40', '#242535', '#d09247'], ['#464565', '#312c4f', '#242039', '#65d5fa']);
breed('terrier', {
  chest: 6.25, span: 17.9, paw: 0.96,
  length: .94, height: -.32, head: .98, ears: 'fold', tail: 'short', wag: 10,
}, ['#fffcf1', '#e9d6c6', '#aa532a', '#bc672a'], ['#fffdf4', '#efd3c3', '#d66a32', '#f69e44']);
breed('pug', {
  chest: 7.24, span: 17.2, paw: 1.12,
  length: .76, height: -1.6, head: 1.12, ears: 'fold', tail: 'curl', wag: 5.4,
}, ['#e7bc85', '#c08b62', '#594046', '#c38850'], ['#ffd59b', '#da9467', '#694252', '#efa946']);
breed('dachshund', {
  chest: 5.94, span: 16.9, paw: 0.98,
  length: 1.54, height: -3.15, head: .91, ears: 'drop', tail: 'whip', wag: 7.2,
}, ['#603930', '#43272c', '#38212b', '#daa34d'], ['#75403c', '#55283b', '#412237', '#ffbe51']);
breed('retriever', {
  chest: 7.04, span: 19.3, paw: 1.13,
  length: 1.09, height: .77, head: 1.06, ears: 'drop', tail: 'feather', wag: 7.5,
}, ['#efb448', '#d78d30', '#bf6726', '#8e582e'], ['#ffcb5e', '#ef9737', '#db712e', '#8c7439']);
breed('wolf', {
  chest: 6.7, span: 20.2, paw: 1.07,
  length: 1.15, height: 1.74, head: 1, ears: 'point', tail: 'brush', wag: 2.45,
}, ['#78859e', '#4f5978', '#38435d', '#ddb354'], ['#8e9fc4', '#566689', '#353b60', '#f8d65f']);
