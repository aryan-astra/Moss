import {petNames, petLabels, petGroups, normalizeLook} from '../pet/moss-pet.js';
import {createPainter} from '../pet/art/paint.js';
import {createMotion} from '../pet/art/motion.js';
import {setupSupport} from './support.js';

const one = selector => document.querySelector(selector);
const all = selector => [...document.querySelectorAll(selector)];
const pet = one('moss-pet');
const quick = one('#quick');
const roster = one('#roster');
const media = matchMedia('(prefers-reduced-motion: reduce)');
const bridge = window.MossAndroid;
const support = setupSupport(bridge);
const outfits = ['none', 'sweater', 'tee', 'scarf'];
const threads = [
  ['Pine','#278772'], ['Berry','#de4a68'], ['Honey','#ee912a'], ['Sky','#488eda'], ['Plum','#9861bf'],
];
const bare = {outfit:0, thread:0, mittens:false};
const preferences = {
  pet:'moss', variant:'original', size:80, sound:false, reducedMotion:false, roam:true,
  reactToTurns:true, reactToShake:true, reactToMusic:true, ...bare,
};
const visitors = {
  quire:'Paper crane', vesper:'Garden moth', nib:'Harvest mouse', tamar:'Coati',
  possum:'Opossum', otter:'River otter', bao:'Sesame bun',
};
const office = {clippy:'Paper clip', dot:'Red ball', merlin:'Wizard', rocky:'Puppy', f1:'Robot'};
const groups = {...petGroups, visitors:Object.keys(visitors), office:petGroups.office || Object.keys(office)};
one('[data-group=office]').hidden = !groups.office.some(id => petNames.includes(id));
const species = {
  moss:'Woodland bean', midnight:'Black cat', soot:'Black cat', inky:'Octopus', clover:'Rabbit bunny',
  puck:'Penguin', ducky:'Duck', waffle:'Duck', skipper:'Pilot duck', maple:'Bear', ember:'Fox',
  boba:'Panda', ayush:'Canary', pipkin:'Field mouse', bramble:'Hedgehog', capybara:'Cavy',
  tiger:'Big cat', lion:'Big cat', wolf:'Wild dog', hermit:'Crustacean', frog:'Amphibian',
  axolotl:'Salamander', hamster:'Rodent', ...visitors, ...office,
};
const featured = ['moss','midnight','ducky','snorlax','pip','tiger','axolotl','puck'];
// The stored ear controls also drive the corresponding secondary feature
// on pets without ears. Use its visible name in the editor.
const detailNames = {
  moss:['Leaves','Leaf'], bao:['Lettuce','Lettuce'], inky:['Arms','Arm'],
  lark:['Crest','Crest'], ayush:['Crest','Crest'], ducky:['Crest','Crest'],
  waffle:['Crest','Crest'], quire:['Crest','Crest'], puck:['Mask','Mask'],
  vesper:['Antennae','Antenna'], skipper:['Goggles','Goggle'], frog:['Brow','Brow'],
  hermit:['Stalks','Stalk'], axolotl:['Gills','Gill'],
};
const pets = [...new Set([...featured.filter(id => petNames.includes(id)), ...petNames])];
let canOverlay = false, running = false, paused = false, busy, group = 'all', music = false;
const reduced = () => preferences.reducedMotion || media.matches;
const dialog = () => one('dialog[open]');
const icon = (button, id) => button.querySelector('use').setAttribute('href', '#' + id);
const notice = message => { one('#notice').textContent = message; };

// The native app opens two fixed destinations. Studio stays offline.
for (const [id, method] of [['github', 'openGitHub'], ['donate', 'donate']]) {
  if (bridge?.[method]) {
    one('[data-panel=about]').hidden = false;
    one('#support').hidden = false;
    const button = one('#' + id);
    button.hidden = false;
    button.onclick = () => bridge[method]();
  }
}

function readState(value) {
  if (Number.isFinite(value.statusTop)) {
    document.documentElement.style.setProperty('--status-top', Math.max(0, value.statusTop) + 'px');
  }
  if (value.update) showUpdate(value.update);
  if (typeof value.notificationsEnabled === 'boolean') {
    one('#enable-notifications').hidden = value.notificationsEnabled || !bridge?.enableNotifications;
  }
  if (petNames.includes(value.pet)) preferences.pet = value.pet;
  if (['original','anime'].includes(value.variant)) preferences.variant = value.variant;
  if (Number.isFinite(value.size)) preferences.size = Math.max(48, Math.min(120, Math.round(value.size)));
  for (const key of ['sound','reducedMotion','roam','reactToTurns','reactToShake','reactToMusic','mittens']) {
    if (typeof value[key] === 'boolean') preferences[key] = value[key];
  }
  if (Number.isInteger(value.outfit) && outfits[value.outfit]) preferences.outfit = value.outfit;
  if (Number.isInteger(value.thread) && threads[value.thread]) preferences.thread = value.thread;
  if (typeof value.music === 'boolean') music = value.music;
  if (Object.keys(normalizeLook()).some(key => key in value)) Object.assign(preferences, savedLook(value));
  if (typeof value.canOverlay === 'boolean') canOverlay = value.canOverlay;
  if (typeof value.running === 'boolean') running = value.running;
}

// Native code owns the release check, download and Android installer.
function showUpdate(update) {
  if (!bridge?.checkUpdate || !bridge?.downloadUpdate) return;
  const {status, currentVersion, versionName, sizeBytes, progress, message} = update;
  const checking = status === 'checking';
  const downloading = status === 'downloading';
  const installing = status === 'installing';
  const ready = status === 'ready';
  const available = ready || status === 'available' || update.available === true;
  const working = checking || downloading || installing;
  const section = one('#updates');
  section.hidden = false;
  section.classList.toggle('available', available);
  section.classList.toggle('error', status === 'error');
  const settings = one('[data-open=settings]');
  settings.classList.toggle('available', available);
  settings.setAttribute('aria-label', available ? 'Settings, update available' : 'Settings');
  const app = one('[data-panel=about]');
  app.hidden = false;
  app.classList.toggle('available', available);
  app.setAttribute('aria-label', available ? 'App, update available' : 'App');
  one('#installed').textContent = currentVersion ? 'v' + String(currentVersion).replace(/^v/i, '') : '';
  const release = versionName ? 'Moss ' + versionName : 'New version';
  const size = sizeBytes > 0 ? ' · ' + (sizeBytes / 1000000).toFixed(1) + ' MB' : '';
  one('#update-release').textContent = available || downloading || installing ? release + size : '';
  // The native transfer message can repeat the version or the button label.
  const detail = message === release + ' is available.' || message === 'Downloading…' ? '' : message;
  one('#update-info').textContent = detail || (status === 'current' ? 'Moss is up to date.' : '');
  one('#download-progress').hidden = !downloading;
  const measured = Number.isFinite(progress) && progress >= 0;
  const bar = one('#progress');
  if (measured) bar.value = Math.min(100, progress);
  else bar.removeAttribute('value');
  one('#percent').textContent = measured ? Math.round(bar.value) + '%' : '';
  const button = one('#update-action');
  button.disabled = working;
  icon(button, ready ? 'check' : available || downloading ? 'download' : 'reset');
  button.querySelector('span').textContent = checking ? 'Checking…' : downloading ? 'Downloading…' :
    installing ? 'Installing…' : ready ? 'Install update' : available ? 'Download update' : 'Check for updates';
  button.onclick = () => requestUpdate(available);
  one('#check-again').hidden = status !== 'error' || !available;
}

function requestUpdate(download) {
  try {
    if (download) bridge.downloadUpdate();
    else bridge.checkUpdate();
  } catch {
    one('#update-info').textContent = 'Couldn’t start the update. Please try again.';
  }
}
one('#check-again').onclick = () => requestUpdate(false);
one('#enable-notifications').onclick = () => bridge.enableNotifications();

function change(update) {
  Object.assign(preferences, update);
  render();
  if (!bridge) return;
  try {
    bridge.save(JSON.stringify(preferences));
    notice('');
  } catch {
    notice('Your changes are active here but couldn’t be saved.');
  }
}

// Native storage needs explicit nulls when restoring the artist's palette.
function savedLook(value) {
  const look = normalizeLook(value);
  for (const key of ['coatColor', 'eyeColor', 'earColor']) look[key] ??= null;
  return look;
}

function renderFloating() {
  if (!bridge) return;
  const section = one('#overlay');
  section.hidden = false;
  section.classList.toggle('running', running);
  one('#status').textContent = running ? 'Running' : 'Off';
  one('#overlay-info').textContent = running
    ? 'Leave Moss to see your pet. Tap to pat, drag to move or hold to come back.'
    : 'Keep your pet over other apps. It only responds when you touch it directly.';
  const toggle = one('#toggle-overlay');
  toggle.querySelector('span').textContent = running ? 'Stop floating pet' : 'Start floating pet';
  icon(toggle, running ? 'stop' : 'north-east');
}

function start() {
  try {
    notice('');
    bridge.start();
  } catch {
    notice('Couldn’t start your floating pet. Please try again.');
  }
}

one('#toggle-overlay').onclick = () => {
  if (!bridge) return;
  if (running) {
    try {
      notice('');
      bridge.stop();
    } catch {
      notice('Couldn’t stop your floating pet. Please try again.');
    }
  } else if (canOverlay) start();
  else openSheet('permission');
};
one('#grant').onclick = () => {
  one('#permission').close();
  if (bridge) start();
};

// Share a single scratch canvas. Only visible thumbnails get a backing store.
const studio = document.createElement('canvas');
studio.width = studio.height = 248;
const paint = createPainter(studio);
const still = createMotion().pose;
function portrait(button, action, look = normalizeLook(preferences)) {
  const id = button.dataset.pet ?? preferences.pet;
  const style = preferences.variant;
  const {thread, mittens} = preferences;
  const outfit = Number(button.dataset.outfit ?? preferences.outfit);
  const key = JSON.stringify([id, style, look, outfit, thread, mittens, action]);
  if (button.dataset.drawn === key) return;
  let pose = still;
  if (action) {
    const model = createMotion();
    model.step(.05, {
      action, age:action === 'roll' ? .23 : .55, speed:1, size:80,
      vx:0, vy:0, dx:0, dy:0, side:1, pressed:false, dragging:false,
    });
    pose = model.pose;
  }
  paint(id, {...pose, look, outfit, thread, mittens}, style);
  let canvas = button.querySelector('canvas');
  if (!canvas) {
    canvas = document.createElement('canvas');
    canvas.width = canvas.height = button.parentElement === quick ? 156 : 232;
    canvas.setAttribute('aria-hidden','true');
    button.prepend(canvas);
  }
  const c = canvas.getContext('2d');
  c.clearRect(0, 0, canvas.width, canvas.height);
  c.drawImage(studio, 0, 0, canvas.width, canvas.height);
  button.dataset.drawn = key;
}
const visiblePortraits = new Set();
const observer = new IntersectionObserver(entries => {
  const look = normalizeLook(preferences);
  for (const {target, isIntersecting} of entries) {
    if (!isIntersecting) {
      visiblePortraits.delete(target);
      // A gallery can contain dozens of 232 px canvases. Drop the backing
      // stores as tiles leave the viewport, including when the sheet closes.
      const canvas = target.querySelector('canvas');
      if (canvas) {
        canvas.width = 0;
        canvas.remove();
        delete target.dataset.drawn;
      }
      continue;
    }
    visiblePortraits.add(target);
    portrait(target, null, look);
  }
});
// Each picker takes one Tab stop, regardless of how many pets are visible.
function browse(event) {
  const area = event.currentTarget;
  const items = [...area.children].filter(button => !button.hidden);
  const index = items.indexOf(event.target);
  if (index < 0 || event.altKey || event.ctrlKey || event.metaKey) return;
  const moves = {ArrowLeft:index - 1, ArrowRight:index + 1, Home:0, End:items.length - 1};
  if (area === roster) {
    const columns = getComputedStyle(roster).gridTemplateColumns.split(' ').length;
    moves.ArrowUp = index - columns;
    moves.ArrowDown = index + columns;
  }
  if (!Object.hasOwn(moves, event.key)) return;
  event.preventDefault();
  const next = items[Math.max(0, Math.min(items.length - 1, moves[event.key]))];
  event.target.tabIndex = -1;
  next.tabIndex = 0;
  next.focus();
}
for (const area of [quick, roster]) {
  area.onkeydown = browse;
  for (const id of pets) {
    const button = document.createElement('button');
    button.dataset.pet = id;
    const kind = visitors[id] || office[id];
    button.setAttribute('aria-label', kind && kind !== petLabels[id] ? petLabels[id] + ', ' + kind : petLabels[id]);
    if (area === roster) {
      button.textContent = petLabels[id];
      const category = Object.keys(petGroups).find(key => petGroups[key].includes(id));
      button.dataset.search = [id,petLabels[id],species[id],category,id === 'bao' ? 'burger' : ''].join(' ').toLowerCase();
      if (kind && kind !== petLabels[id]) {
        const description = document.createElement('small');
        description.textContent = kind;
        button.append(description);
      }
    }
    button.onclick = () => {
      dialog()?.close();
      if (id === preferences.pet) home();
      else change({pet:id});
    };
    area.append(button);
    observer.observe(button);
  }
}

function filter() {
  const query = one('#query').value.trim().toLowerCase();
  let count = 0;
  for (const button of roster.children) {
    const id = button.dataset.pet;
    button.hidden = (group !== 'all' && !groups[group].includes(id)) ||
      !button.dataset.search.includes(query);
    button.tabIndex = -1;
    if (!button.hidden) count++;
  }
  const first = roster.querySelector('[aria-pressed=true]:not([hidden])') ?? roster.querySelector('button:not([hidden])');
  if (first) first.tabIndex = 0;
  for (const button of all('[data-group]')) {
    button.setAttribute('aria-pressed', String(group === button.dataset.group));
  }
  one('#count').textContent = count;
  one('#empty').hidden = count > 0;
  roster.scrollTop = 0;
}
function clearFilter() {
  group = 'all';
  one('#query').value = '';
  one('.filters').scrollLeft = 0;
  filter();
}
one('#query').oninput = filter;
one('#query').onkeydown = event => {
  if (event.key === 'ArrowDown' || event.key === 'Enter') {
    event.preventDefault();
    roster.querySelector('[tabindex="0"]')?.focus();
  }
};
one('#clear').onclick = clearFilter;
for (const button of all('[data-group]')) button.onclick = () => {
  group = button.dataset.group;
  filter();
};

let leanTimer;
function resetLean() {
  clearTimeout(leanTimer);
  pet.removeAttribute('lean');
}
window.mossGesture = (turn, shake) => {
  if (reduced() || paused || dialog() || pet.sleeping || document.hidden) return;
  if (turn && preferences.reactToTurns) {
    resetLean();
    pet.setAttribute('lean', Math.sign(turn));
    leanTimer = setTimeout(resetLean, 700);
  }
  if (shake && preferences.reactToShake) pet.play(shake > 0 ? 'shake' : 'dizzy');
};
window.mossMusic = active => {
  music = active;
  pet.toggleAttribute('music', music && preferences.reactToMusic);
};

function syncMotion() {
  const stopped = paused || !!dialog();
  if (stopped || reduced() || !preferences.reactToTurns) resetLean();
  if (pet.hasAttribute('paused') !== stopped) {
    pet.toggleAttribute('paused', stopped);
    bridge?.setPlaying?.(!stopped);
  }
  const toggle = one('#motion');
  icon(toggle, paused ? 'play' : 'pause');
  toggle.setAttribute('aria-label', paused ? 'Resume playground' : 'Pause playground');
  one('#toss').disabled = reduced();
  one('#ball-note').hidden = paused || reduced();
  one('#hint').textContent = paused ? 'Playground paused. Press play to resume.' :
    reduced() ? 'Use the buttons to try different poses.' :
    'Tap the grass to lead. Tap your pet for a pat.';
  one('#yarn-tip').textContent = reduced() ? 'Yarn play is off with reduced motion.' :
    'You can also flick the ball across the meadow.';
}

function previewSize() {
  const size = Number(one('#size').value);
  one('output').value = size + ' dp';
  one('#portrait').style.transform = one('#behavior').hidden ? '' : 'scale(' + (.4 + size / 150) + ')';
}

let feature = 'coat';
const palette = [
  ['Cream','#ffe8bd'], ['Honey','#efb248'], ['Ginger','#ec8148'], ['Rose','#ef8296'],
  ['Lilac','#b29af1'], ['Sky','#74c7e9'], ['Cocoa','#83523c'], ['Chestnut','#ad4c37'],
  ['Plum','#773f80'], ['Ocean','#287496'], ['Fern','#489063'], ['Midnight','#212134'],
];
const swatches = one('#swatches');
function swatch(name, color, tick) {
  const button = document.createElement('button');
  button.setAttribute('aria-label', name);
  button.style.setProperty('--color', color);
  button.style.setProperty('--tick', tick);
  return button;
}
for (const [name, color] of palette) {
  const button = swatch(name, color, swatches.childElementCount < 6 ? '#17382c' : '#fff');
  button.dataset.color = color;
  button.onclick = () => edit({[feature + 'Color']:color});
  swatches.append(button);
}
for (const [thread, [name, color]] of threads.entries()) {
  const button = swatch(name, color, thread === 2 ? '#17382c' : '#fff');
  button.onclick = () => change({thread});
  one('#threads').append(button);
}
for (const button of all('[data-outfit]')) button.onclick = () => change({outfit:Number(button.dataset.outfit)});
one('#mittens').onchange = event => change({mittens:event.target.checked});
one('#reset-outfit').onclick = () => change(bare);

function renderOutfit() {
  const {outfit, thread, mittens} = preferences;
  one('#mittens').checked = mittens;
  one('#dyes').hidden = !outfit && !mittens;
  one('#thread-name').textContent = threads[thread][0];
  for (const button of all('[data-outfit]')) {
    button.setAttribute('aria-pressed', String(Number(button.dataset.outfit) === outfit));
    portrait(button);
  }
  all('#threads button').forEach((button, i) => button.setAttribute('aria-pressed', String(i === thread)));
}

function edit(update) {
  change(savedLook({...preferences,...update}));
}

function renderLook() {
  const look = normalizeLook(preferences);
  pet.look = look;
  one('#preview-name').textContent = petLabels[preferences.pet];
  const [detail, sizeName] = detailNames[preferences.pet] || ['Ears','Ear'];
  one('[data-feature=ear]').textContent = detail;
  const color = look[feature + 'Color'];
  for (const button of all('[data-feature]')) {
    button.setAttribute('aria-pressed', String(button.dataset.feature === feature));
  }
  for (const button of swatches.children) {
    button.setAttribute('aria-pressed', String(button.dataset.color === color));
  }
  one('#natural').setAttribute('aria-pressed', String(!color));
  if (document.activeElement !== one('#hex')) one('#hex').value = color ?? '';
  one('#hex-error').hidden = true;
  one('#scale').hidden = feature === 'coat';
  if (feature !== 'coat') {
    const size = look[feature + 'Size'];
    one('#scale-name').textContent = feature === 'eye' ? 'Eye size' : sizeName + ' size';
    one('#feature-size').value = size;
    one('#scale-value').textContent = Math.round(size * 100) + '%';
  }
}
for (const button of all('[data-feature]')) button.onclick = () => {
  feature = button.dataset.feature;
  renderLook();
};
one('#natural').onclick = () => edit({[feature + 'Color']:null});
one('#reset-look').onclick = () => change(savedLook());
one('#hex').oninput = event => {
  const text = event.target.value.trim().replace(/^#/, '');
  const color = normalizeLook({coatColor:'#' + text}).coatColor;
  if (color) edit({[feature + 'Color']:color});
  one('#hex-error').hidden = !text || !!color || text.length < 6;
};
one('#hex').onblur = event => {
  event.target.value = preferences[feature + 'Color'] ?? '';
  one('#hex-error').hidden = true;
};
one('#hex').onkeydown = event => {
  if (event.key === 'Enter') event.target.blur();
};
// Redraw only the preview as the thumb moves. Commit one native save and
// refresh cached picker portraits when the user releases it.
one('#feature-size').oninput = event => {
  const size = event.target.valueAsNumber;
  one('#scale-value').textContent = Math.round(size * 100) + '%';
  portrait(one('.sample'), null, normalizeLook({...preferences,[feature + 'Size']:size}));
};
one('#feature-size').onchange = event => edit({[feature + 'Size']:event.target.valueAsNumber});

function render() {
  const {pet:id, variant, sound, size, reducedMotion, roam} = preferences;
  const changed = pet.getAttribute('pet') !== id || pet.getAttribute('variant') !== variant;
  pet.setAttribute('pet', id);
  pet.setAttribute('variant', variant);
  pet.toggleAttribute('sound', sound);
  pet.toggleAttribute('reduced-motion', reducedMotion);
  pet.setAttribute('outfit', outfits[preferences.outfit]);
  pet.setAttribute('thread', threads[preferences.thread][0].toLowerCase());
  pet.toggleAttribute('mittens', preferences.mittens);
  window.mossMusic(music);
  renderLook();
  document.body.classList.toggle('reduced', reduced());
  if (changed) home();
  one('#name').textContent = petLabels[id];
  one('#sound').setAttribute('aria-pressed', String(sound));
  icon(one('#sound'), sound ? 'volume' : 'mute');
  one('#size').value = size;
  previewSize();
  one('#reduced').checked = reducedMotion;
  one('#motion-note').textContent = media.matches ? 'Android is already reducing motion.' :
    'Use still poses and pause roaming.';
  one('#roam').checked = roam;
  one('#roam').disabled = reduced();
  one('#turns').checked = preferences.reactToTurns;
  one('#turns').disabled = reduced();
  one('#shake').checked = preferences.reactToShake;
  one('#shake').disabled = reduced();
  one('#music').checked = preferences.reactToMusic;
  one('#roam-note').textContent = reduced() ? 'Paused while motion is reduced.' :
    'Walk around while floating over apps.';
  for (const button of all('[data-style]')) {
    button.setAttribute('aria-pressed', String(button.dataset.style === variant));
  }
  for (const button of all('[data-pet]')) {
    button.setAttribute('aria-pressed', String(button.dataset.pet === id));
    if (button.parentElement === quick) button.tabIndex = button.dataset.pet === id ? 0 : -1;
  }
  // Only refresh visible pets. The observer paints the rest on demand.
  const look = normalizeLook(preferences);
  for (const button of visiblePortraits) portrait(button, null, look);
  if (dialog()?.id === 'settings') {
    if (!one('.sample').hidden) portrait(one('.sample'));
    if (!one('#wardrobe').hidden) renderOutfit();
  }
  if (changed) reveal();
  syncMotion();
  renderFloating();
}

function reveal() {
  const button = quick.querySelector('[aria-pressed=true]');
  const rail = quick.getBoundingClientRect();
  const offset = button.getBoundingClientRect().left - rail.left;
  quick.scrollLeft += offset - (quick.clientWidth - button.offsetWidth) / 2;
  // Don't wait for the first intersection callback to fill an empty strip
  // on a cold WebView. Read geometry before modifying any of the buttons.
  const visible = [...quick.children].filter(item => {
    const bounds = item.getBoundingClientRect();
    return bounds.right > rail.left && bounds.left < rail.right;
  });
  const look = normalizeLook(preferences);
  for (const item of visible) portrait(item, null, look);
}

function home() {
  clearTimeout(busy);
  pet.home();
  one('#ball-note').classList.remove('played');
}
function play(action) {
  dialog()?.close();
  paused = false;
  syncMotion();
  clearTimeout(busy);
  if (action === 'sleep' && pet.sleeping) pet.follow();
  else if (action === 'toss') pet.toss();
  else {
    pet.play(action);
    if (action === 'busy') busy = setTimeout(() => pet.follow(), 2000);
  }
}
pet.addEventListener('moss-sleep', event => {
  const nap = one('[data-action=sleep]');
  const sleeping = event.detail.sleeping;
  nap.querySelector('span').textContent = sleeping ? 'Wake' : 'Nap';
  icon(nap, sleeping ? 'sun' : 'moon');
});
pet.addEventListener('moss-action', () => clearTimeout(busy));
one('#meadow').addEventListener('pointerdown', () => one('#ball-note').classList.add('played'), {passive:true});
pet.addEventListener('moss-yarn', event => {
  if (event.detail.event === 'throw') support?.yarn();
  one('#ball-note').classList.add('played');
  if (['grab','throw'].includes(event.detail.event)) clearTimeout(busy);
});
for (const button of all('[data-action]')) button.onclick = () => play(button.dataset.action);
one('#home').onclick = home;
one('#toss').onclick = () => play('toss');
one('#motion').onclick = () => { paused = !paused; syncMotion(); };
one('#sound').onclick = () => {
  change({sound:!preferences.sound});
  if (preferences.sound && !paused) pet.play('speak');
};
for (const button of all('[data-style]')) button.onclick = () => change({variant:button.dataset.style});
one('#size').oninput = previewSize;
one('#size').onchange = event => change({size:Number(event.target.value)});
one('#reduced').onchange = event => change({reducedMotion:event.target.checked});
one('#roam').onchange = event => change({roam:event.target.checked});
one('#turns').onchange = event => change({reactToTurns:event.target.checked});
one('#shake').onchange = event => change({reactToShake:event.target.checked});
one('#music').onchange = event => change({reactToMusic:event.target.checked});

function showPanel(id) {
  const settings = one('#settings');
  for (const button of all('[data-panel]')) {
    const active = button.dataset.panel === id;
    button.setAttribute('aria-pressed', String(active));
    one('#' + button.dataset.panel).hidden = !active;
  }
  settings.classList.toggle('app-panel', id === 'about');
  settings.classList.toggle('play-panel', id === 'behavior');
  one('.sample').hidden = id === 'about';
  if (id !== 'about') {
    portrait(one('.sample'));
    previewSize();
  }
  if (id === 'wardrobe') renderOutfit();
  one('#settings-body').scrollTop = one('.options').scrollTop = 0;
}
for (const button of all('[data-panel]')) button.onclick = () => showPanel(button.dataset.panel);
function openSheet(id, panel = 'appearance') {
  const sheet = one('#' + id);
  if (id === 'settings') showPanel(panel);
  if (id === 'trick-sheet') {
    for (const button of sheet.querySelectorAll('.poses button')) portrait(button, button.dataset.action);
  }
  sheet.showModal();
  sheet.scrollTop = 0;
  if (id === 'gallery') {
    clearFilter();
    roster.querySelector('[aria-pressed=true]').scrollIntoView({block:'nearest'});
  }
  syncMotion();
}
for (const button of all('[data-open]')) button.onclick = () => openSheet(button.dataset.open);
for (const button of all('[data-close]')) button.onclick = () => dialog()?.close();
for (const sheet of all('dialog')) {
  sheet.addEventListener('close', syncMotion);
  sheet.onclick = event => {
    const bounds = sheet.getBoundingClientRect();
    if (event.target === sheet && (event.clientY < bounds.top || event.clientY > bounds.bottom ||
        event.clientX < bounds.left || event.clientX > bounds.right)) sheet.close();
  };
}
window.mossBack = () => {
  const sheet = dialog();
  sheet?.close();
  return !!sheet;
};
window.mossOpenUpdates = () => {
  const section = one('#updates');
  if (section.hidden) return;
  if (dialog()?.id !== 'settings') {
    dialog()?.close();
    openSheet('settings', 'about');
  } else showPanel('about');
  section.focus();
};
window.mossStateChanged = state => {
  const previous = JSON.stringify(preferences);
  readState(state);
  if (canOverlay || running) one('#permission').close();
  // Download progress can arrive during an in-progress appearance edit.
  if (previous !== JSON.stringify(preferences)) render();
  else {
    window.mossMusic(music);
    renderFloating();
  }
};
if (bridge) {
  try { readState(JSON.parse(bridge.getState())); }
  catch { notice('Couldn’t load your previous settings.'); }
}
render();
media.addEventListener('change', render);
new ResizeObserver(reveal).observe(quick);
// Apply saved styles and native insets before exposing any controls.
requestAnimationFrame(() => requestAnimationFrame(() => {
  one('#arrival').remove();
  support?.opened();
}));
