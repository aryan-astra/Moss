import { clips, contactOffset, createMotion, pursue, strokeReaction } from './art/motion.js';
import { createPainter } from './art/paint.js';
import { createYarn } from './art/yarn.js';
import { createSounds } from './art/sound.js';
import { createFooting, normalizeLook, petNames } from './art/companions.js';

export { normalizeLook, petNames, petLabels } from './art/companions.js';
// The gallery order can change independently of the stable artist registry.
export const petGroups = Object.freeze({
  cats: Object.freeze(['midnight', 'snorlax', 'soot', 'persian', 'sphynx', 'bengal', 'ragdoll', 'munchkin', 'shorthair', 'bobtail', 'fold']),
  dogs: Object.freeze(['pip', 'spitz', 'collie', 'terrier', 'pug', 'dachshund', 'retriever']),
  birds: Object.freeze(['ducky', 'ayush', 'puck', 'waffle', 'skipper', 'lark', 'quire']),
  wild: Object.freeze(['tiger', 'lion', 'wolf', 'capybara', 'maple', 'ember', 'boba', 'tamar', 'possum', 'otter']),
  small: Object.freeze(['moss', 'clover', 'inky', 'pipkin', 'bramble', 'hermit', 'frog', 'axolotl', 'hamster', 'vesper', 'nib', 'bao']),
  office: Object.freeze(['clippy', 'dot', 'merlin', 'rocky', 'f1']),
});

// These indices match the desktop renderer's Outfit and ThreadColor.
const outfits = ['none', 'sweater', 'tee', 'scarf'];
const threads = ['pine', 'berry', 'honey', 'sky', 'plum'];
const controls = 'a[href],button,input,textarea,select,label,summary,[contenteditable],[role=button],[role=link]';
const onControl = event => event.composedPath().some(el => el.nodeType === 1 && el.matches(controls));
const clamp = (n, min, max) => Math.max(min, Math.min(n, max));
const lookFields = {
  'coat-color': 'coatColor', 'eye-color': 'eyeColor', 'ear-color': 'earColor',
  'eye-size': 'eyeSize', 'ear-size': 'earSize',
};

export class MossPet extends (globalThis.HTMLElement ?? class {}) {
  static observedAttributes = [
    'pet', 'variant', 'size', 'mode', 'speed', 'hue', 'paused', 'reduced-motion',
    'yarn', 'sound', 'home-y', ...Object.keys(lookFields),
    'outfit', 'thread', 'mittens', 'music', 'beat', 'lean',
  ];

  #canvas;
  #live;
  #painter;
  #look;
  #outfit = 0;
  #thread = 0;
  #beat;
  #lean = 0;
  #model = createMotion();
  #footing = createFooting();
  #toy;
  #press;
  #skipClick = false;
  #side = 1;
  #audio = createSounds();
  #listeners;
  #resize;
  #intersection;
  #motion;
  #visible = true;
  #frame;
  #timer;
  #last;
  #width = 0;
  #height = 0;
  #size = 80;
  #speed = 1;
  #body = { x: 0, y: 0, vx: 0, vy: 0 };
  #head = { x: 0, y: 0, radius: 0 };
  #direction = 1;
  #target;
  #rub;
  #wheelDelta = 0;
  #wheelTime = 0;
  #rollSpeed = 1;
  #action;
  #age = 0;
  #sleeping = false;

  constructor() {
    super();
    const root = this.attachShadow({ mode: 'open' });
    const style = this.ownerDocument.createElement('style');
    style.textContent = `
      :host {
        position: fixed; inset: 0; display: block; z-index: 2147483646;
        contain: strict; overflow: hidden; pointer-events: none;
      }
      :host([mode="local"]) { position: absolute; z-index: auto; }
      :host([hidden]) { display: none; }
      canvas { position: absolute; top: 0; left: 0; pointer-events: none; }
      ::slotted(*) { pointer-events: auto; }
    `;
    this.#canvas = this.ownerDocument.createElement('canvas');
    this.#canvas.setAttribute('aria-hidden', 'true');
    root.append(style, this.#canvas, this.ownerDocument.createElement('slot'));
  }

  connectedCallback() {
    // A host may assign the property before the module upgrades this element.
    for (const key of ['look', 'music']) {
      if (!Object.hasOwn(this, key)) continue;
      const pending = this[key];
      delete this[key];
      this[key] = pending;
    }
    this.#listen();
    this.#resize = new ResizeObserver(this.#layout);
    this.#resize.observe(this);
    this.#intersection = new IntersectionObserver(([entry]) => {
      this.#visible = entry.isIntersecting;
      this.#restart();
    });
    this.#intersection.observe(this);
    this.#load();
  }

  disconnectedCallback() {
    this.#listeners?.abort();
    this.#toy?.destroy();
    this.#toy = this.#press = null;
    this.#audio.pause();
    this.#listeners = this.#live = null;
    this.#resize?.disconnect();
    this.#intersection?.disconnect();
    this.#stop();
  }

  attributeChangedCallback(name, before, after) {
    if (before === after) return;
    if (['outfit', 'thread', 'mittens', 'music', 'beat', 'lean'].includes(name)) {
      if (name === 'outfit') this.#outfit = Math.max(0, outfits.indexOf(after));
      if (name === 'thread') this.#thread = Math.max(0, threads.indexOf(after));
      if (name === 'beat') this.#beat = this.#number(name, undefined, 0, 1);
      if (name === 'lean') this.#lean = this.#number(name, 0, -1, 1);
      if (this.#size) this.#request();
      return;
    }
    if (Object.hasOwn(lookFields, name)) {
      this.#look = normalizeLook({ ...this.#look, [lookFields[name]]: after });
      // Coalesce slider updates into the next frame, retaining gesture age,
      // planted paws, toy momentum and any audio in progress.
      if (this.#size) this.#request();
      return;
    }
    if (!this.#listeners) return;
    if (['pet', 'variant'].includes(name)) {
      this.#load();
    } else {
      if (name === 'mode') {
        this.#listen();
        this.#model.reset();
        this.#toy?.park();
        if (!this.#action) this.#age = 0;
      }
      if (name === 'sound' && !this.hasAttribute('sound')) this.#audio.pause();
      this.#layout();
    }
  }

  toss() { this.#toy?.toss(); }

  get sleeping() { return this.#sleeping; }

  get music() { return this.hasAttribute('music'); }
  set music(enabled) { this.toggleAttribute('music', !!enabled); }

  get look() { return normalizeLook(this.#look); }

  set look(input) {
    const look = normalizeLook(input);
    for (const [name, key] of Object.entries(lookFields)) {
      const value = look[key];
      if (value === undefined || value === 1) this.removeAttribute(name);
      else this.setAttribute(name, String(value));
    }
  }

  home() {
    this.#toy?.park();
    this.#target = null;
    this.#press = null;
    this.#body.vx = this.#body.vy = 0;
    this.#direction = this.#side = 1;
    this.#rub = null;
    this.#wheelDelta = 0;
    this.#model.reset();
    this.follow();
    this.#layout();
  }

  pause() { this.setAttribute('paused', ''); }
  resume() { this.removeAttribute('paused'); }

  play(action) {
    if (typeof action !== 'string' || !Object.hasOwn(clips, action)) {
      throw new RangeError(`Unknown Moss action: ${String(action)}`);
    }
    this.#action = action;
    this.#rollSpeed = 1;
    if (action === 'roll' && !this.#side) this.#side = this.#direction;
    this.#sound(action);
    this.#age = this.#body.vx = this.#body.vy = 0;
    this.#rub = this.#press = null;
    this.#restart();
    this.#emit('moss-action', { action });
  }

  follow() {
    this.#action = null;
    this.#age = 0;
    this.#restart();
  }

  #sound(cue) {
    if (cue && this.#live && this.#visible && this.hasAttribute('sound') &&
        !this.ownerDocument.hidden && !this.hasAttribute('paused')) {
      this.#audio.play(this.#live.pet, cue);
    }
  }

  #emit(type, detail) {
    this.dispatchEvent(new CustomEvent(type, { detail, bubbles: true, composed: true }));
  }

  #load() {
    this.#audio.pause();
    this.#live = null;
    this.#model.reset();
    this.#stop();
    this.#canvas.hidden = true;
    this.#toy?.setPaused(true);
    const pet = this.getAttribute('pet') ?? 'moss';
    const variant = this.getAttribute('variant') ?? 'original';
    const detail = { pet, variant, src: '' };
    const fail = message => this.#emit('moss-error', { ...detail, message });
    if (!petNames.includes(pet) || !['original', 'anime'].includes(variant)) {
      return fail('Unknown Moss pet or variant');
    }
    this.#live = { pet, variant };
    this.#painter ??= createPainter(this.#canvas, this.#head);
    this.#canvas.hidden = false;
    this.#layout();
    this.#emit('moss-ready', detail);
  }

  #listen() {
    this.#listeners?.abort();
    this.#listeners = new AbortController();
    const options = { passive: true, capture: true, signal: this.#listeners.signal };
    const view = this.ownerDocument.defaultView;
    const scope = this.getAttribute('mode') === 'local' ? this.parentNode : view;
    scope.addEventListener('pointermove', this.#point, options);
    scope.addEventListener('pointerdown', this.#point, options);
    view.addEventListener('pointerup', this.#release, options);
    view.addEventListener('pointercancel', this.#release, options);
    view.addEventListener('blur', this.#release, options);
    scope.addEventListener('wheel', this.#wheel, options);
    // Click includes a completed tap. Never capture a touch or follow a scroll gesture.
    // Mobile WebKit only synthesizes taps on plain content with a listener in the body tree.
    const tapScope = scope === view ? this.ownerDocument.body ?? scope : scope;
    tapScope.addEventListener('click', this.#point, options);
    view.addEventListener('resize', this.#layout, options);
    this.ownerDocument.addEventListener('visibilitychange', this.#restart, options);
    this.#motion = view.matchMedia('(prefers-reduced-motion: reduce)');
    this.#motion.addEventListener('change', this.#restart, options);
    this.#target = this.#press = this.#rub = null;
    this.#skipClick = false;
    this.#body.vx = this.#body.vy = 0;
  }

  get #reduced() {
    return this.hasAttribute('reduced-motion') || this.#motion.matches;
  }

  #release = event => {
    if (event.type === 'blur' || event.pointerId === this.#press?.id) this.#press = null;
  };

  #wheel = event => {
    const rolling = this.#action === 'roll';
    if (!this.#live || !this.#visible || this.#reduced || this.hasAttribute('paused') ||
        event.ctrlKey || this.#press || (this.#action && !rolling) || this.#toy?.active ||
        onControl(event)) return;
    const delta = Math.abs(event.deltaX) > Math.abs(event.deltaY) ? event.deltaX : event.deltaY;
    const scale = event.deltaMode === 1 ? 16 : event.deltaMode === 2 ? this.#height : 1;
    if (event.timeStamp - this.#wheelTime > 160 || delta * this.#wheelDelta < 0) this.#wheelDelta = 0;
    this.#wheelTime = event.timeStamp;
    this.#wheelDelta += delta * scale;
    // Ignore the subpixel tail of a trackpad fling. Retain small deliberate
    // ticks until they add up to a movement the pet should answer.
    if (Math.abs(this.#wheelDelta) < 8) return;
    const side = Math.sign(this.#wheelDelta);
    if (rolling && side !== this.#side) {
      // Mirror time as well as direction to keep the painted angle continuous.
      this.#age = clips.roll - this.#age;
    }
    this.#side = side;
    if (!rolling) this.play('roll');
    this.#rollSpeed = Math.min(2.2, this.#rollSpeed + Math.abs(this.#wheelDelta) / 300);
    this.#wheelDelta = 0;
  };

  #point = event => {
    const click = event.type === 'click';
    const down = event.type === 'pointerdown';
    if (!this.#live || !this.#size || !this.#visible || this.hasAttribute('paused')) return;
    if (down) this.#skipClick = false;
    if (click && this.#skipClick) {
      this.#skipClick = false;
      if (event.pointerType !== 'touch') return;
    }
    if (click && (event.button !== 0 || (!event.detail && !event.clientX && !event.clientY))) return;
    if (!click && (event.pointerType === 'touch' || !event.isPrimary)) return;
    if (down && ![0, 1, 2].includes(event.button)) return;
    // A native context menu or drag can consume pointerup.
    if (!click && !down && !event.buttons) this.#release(event);
    if (onControl(event)) return;
    const bounds = this.getBoundingClientRect();
    if (!bounds.width || !bounds.height) return;
    const x = (event.clientX - bounds.left) * this.#width / bounds.width;
    const y = (event.clientY - bounds.top) * this.#height / bounds.height;
    if (x < 0 || y < 0 || x > this.#width || y > this.#height) return;

    // The resting cursor is half a body length away. Only a direct click
    // on the head or torso pets it, so a normal click can still reach out.
    const head = this.#head;
    const near = Math.hypot((x - this.#body.x) / .32, (y - this.#body.y) / .4) < this.#size ||
      (Math.hypot(x - head.x, y - head.y) < head.radius &&
        Math.hypot(x - this.#body.x, y - this.#body.y) < .48 * this.#size);
    if (click && near) return this.play('pat');
    if (this.#reduced || this.#toy?.active) return;
    if (down) {
      this.#press = {
        id: event.pointerId, x, y, dragging: false, primary: event.button === 0,
        pat: near && event.button === 0,
      };
      if (this.#press.pat) return;
      this.#skipClick = event.button === 0;
      this.#swat(event.button === 1 ? 0 : event.button === 2 ? 1 : -1);
    } else if (click) {
      // A completed touch tap. Scrolling never produces this event.
      this.#swat(-1);
    } else if (this.#press && (event.buttons & 3) === 3 && this.#side !== 0) {
      // A second button on an active pointer arrives as pointermove.
      // Preserve the first stroke and let the other hand join it.
      this.#skipClick = true;
      if (this.#press.pat) {
        this.#press.pat = false;
        this.#swat(0);
      } else {
        this.#side = 0;
        this.#sound('both');
      }
    } else if (this.#press?.primary && !this.#press.dragging &&
               Math.hypot(x - this.#press.x, y - this.#press.y) > 6) {
      this.#press.dragging = true;
      this.#skipClick = true;
      if (this.#press.pat) this.#swat(0);
    }
    this.#chase(x, y);
    if (click || this.#press || this.#action) {
      this.#rub = null;
      return;
    }
    const action = strokeReaction(this.#rub ??= {}, x, event.timeStamp, this.#size, near);
    if (action) this.play(action);
  };

  #swat(side) {
    if (this.#action && !Number.isFinite(clips[this.#action])) return;
    this.#action = null;
    this.#side = side;
    this.#model.swat(side);
    this.#sound(side === 0 ? 'both' : side > 0 ? 'right' : 'left');
  }

  #number(name, fallback, min, max) {
    const raw = this.getAttribute(name)?.trim();
    return raw && Number.isFinite(+raw) ? clamp(+raw, min, max) : fallback;
  }

  #layout = () => {
    const width = this.clientWidth, height = this.clientHeight;
    this.#width = width;
    this.#height = height;
    this.#speed = this.#number('speed', 1, 0.4, 2);
    const extent = 1.65;
    const size = this.#size = Math.min(this.#number('size', 80, 32, 220), width / extent, height / extent);
    const homeY = height * this.#number('home-y', .5, 0, 1);
    if (this.hasAttribute('yarn')) {
      this.#toy ??= createYarn(this.shadowRoot, this.#chase, this.#toyEvent, () => {
        this.#side = this.#direction;
        this.#model.swat(this.#side);
      });
      this.#toy.resize(width, height, size, homeY);
    } else if (this.#toy) {
      this.#toy.destroy();
      this.#toy = null;
    }
    if (size > 0) {
      const parked = !this.#target;
      this.#body.x = clamp(parked ? width / 2 : this.#body.x, size * .74, width - size * .74);
      this.#body.y = clamp(parked ? homeY : this.#body.y, size * .68, height - size * .65);
      const side = size * extent;
      const ratio = clamp(this.ownerDocument.defaultView.devicePixelRatio, 2, 3);
      const pixels = Math.max(1, Math.round(side * ratio));
      const canvas = this.#canvas;
      if (pixels !== canvas.width || pixels !== canvas.height) {
        canvas.width = canvas.height = pixels;
      }
      canvas.style.width = canvas.style.height = `${side}px`;
      const hue = this.#number('hue', 0, -180, 180);
      canvas.style.filter = hue ? `hue-rotate(${hue}deg)` : '';
    }
    this.#restart();
  };

  #chase = (x, y) => {
    // Anchor the stopping point on input, not on each animation frame.
    // Approaching the face must never shove the pet backwards.
    const dx = x - this.#body.x, dy = y - this.#body.y;
    const gap = this.#size * (this.#toy?.active ? .56 : .5);
    const offset = Math.min(1, gap / Math.max(1, Math.hypot(dx, dy)));
    this.#target = { x, y, stopX: x - dx * offset, stopY: y - dy * offset };
    if (!this.#action) this.#age = 0;
    this.#request();
  };

  #toyEvent = event => {
    if (event === 'grab' || event === 'throw') {
      this.#press = null;
      this.#action = null;
      this.#age = 0;
    }
    if (event === 'bat' || event === 'throw') this.#sound(event);
    this.#emit('moss-yarn', { event });
  };

  #pose(dt, distance = 0) {
    const { x, y, vx, vy } = this.#body;
    const dx = (this.#target?.x ?? x) - x;
    const dy = (this.#target?.y ?? y) - y;
    const dragging = !!this.#press?.dragging;
    const pressed = dragging || (!!this.#press && !this.#press.pat);
    this.#model.step(dt, {
      vx: vx * this.#speed, vy: vy * this.#speed, dx, dy, distance, size: this.#size, speed: this.#speed,
      action: this.#action, age: this.#age, pressed, dragging, side: this.#side,
      pet: this.#live.pet, music: this.music, beat: this.#beat, lean: this.#lean, reduced: this.#reduced,
    });
  }

  #stop() {
    if (this.#frame != null) cancelAnimationFrame(this.#frame);
    clearTimeout(this.#timer);
    this.#frame = this.#timer = this.#last = null;
  }

  #restart = () => {
    this.#stop();
    if (!this.#listeners) return;
    const hidden = !this.#visible || this.ownerDocument.hidden;
    const suspended = hidden || this.hasAttribute('paused');
    if (suspended) this.#audio.pause();
    if (suspended || this.#reduced) this.#press = null;
    this.#toy?.setPaused(suspended || this.#reduced || !this.#live);
    if (!this.#live || !this.#size || hidden) return;
    this.#tick(performance.now());
  };

  #request = () => {
    if (!this.#live || this.#frame != null || !this.#listeners || !this.#visible || this.ownerDocument.hidden) return;
    clearTimeout(this.#timer);
    this.#frame = requestAnimationFrame(this.#tick);
  };

  #advance(dt) {
    this.#age += this.#action === 'roll' ? dt * this.#rollSpeed : dt;
    this.#rollSpeed = 1 + (this.#rollSpeed - 1) * Math.exp(-5 * dt);
    if (this.#action && this.#age >= clips[this.#action]) {
      this.#age -= clips[this.#action];
      this.#action = null;
    }
    const follows = !this.#action || this.#action === 'roll' || this.#action === 'jump';
    const distance = dt && follows && this.#target
      ? pursue(this.#body, this.#target, this.#size, this.#width, this.#height,
        dt * this.#speed, this.#model.attacking)
      : 0;
    if (distance && !this.#action) {
      this.#age = 0;
      if (Math.abs(this.#body.vx) > 12) this.#direction = Math.sign(this.#body.vx);
    }
    this.#pose(dt, this.#action ? 0 : distance);
  }

  #tick = now => {
    this.#frame = null;
    const paused = this.hasAttribute('paused');
    const reduced = this.#reduced;
    const elapsed = paused ? 0 : Math.max(0, (now - (this.#last ?? now)) / 1000);
    this.#last = now;
    // Keep gesture clocks in real time, but don't simulate an entire stalled
    // frame. Use short steps to sample braking and contact even at 30 Hz.
    const dt = reduced ? 0 : Math.min(elapsed, .1);
    this.#age += elapsed - dt;
    if (this.#toy?.active) this.#toy.step(dt, this.#body.x, this.#body.y, !this.#action);
    const steps = Math.max(1, Math.ceil(dt * 120));
    for (let i = 0; i < steps; i++) this.#advance(dt / steps);
    const duration = clips[this.#action ?? 'idle'];
    if (reduced) {
      this.#model.reset();
      const age = this.#age;
      this.#age = Number.isFinite(duration) ? duration / 2 : 0;
      this.#pose(0);
      this.#age = age;
      if (this.#action === 'sleep') this.#model.pose.sleep = 1;
    }

    const inset = this.#size * .825;
    const pose = this.#model.pose;
    pose.look = this.#look;
    pose.outfit = this.#outfit;
    pose.thread = this.#thread;
    pose.mittens = this.hasAttribute('mittens');
    let { x, y } = this.#body;
    const units = 69 / (2 * inset);
    pose.plant = this.#footing(this.#live.pet, pose, x * units, y * units);
    const rise = reduced ? 0 : pose.jump * Math.min(.4 * this.#size, y - .68 * this.#size);
    y -= rise;
    // During flight only, leave room below the jumping pet for its shadow.
    const canvasHeight = Math.ceil(this.#canvas.width * (rise ? 1.2 : 1));
    if (this.#canvas.height !== canvasHeight) {
      this.#canvas.height = canvasHeight;
      this.#canvas.style.height = (2 * inset * canvasHeight / this.#canvas.width) + 'px';
    }
    const hit = this.#painter(this.#live.pet, pose, this.#live.variant, rise * units);
    if (hit && this.#target && !reduced) {
      const offset = contactOffset((this.#target.x - x) * units, (this.#target.y - y) * units, hit, pose.attack);
      x = clamp(x + offset.x / units, this.#size * .74, this.#width - this.#size * .74);
      y = clamp(y + offset.y / units, this.#size * .68, this.#height - this.#size * .65);
    }
    const scale = 2 * inset / this.#canvas.width;
    this.#head.x = x - inset + this.#head.x * scale;
    this.#head.y = y - inset + this.#head.y * scale;
    this.#head.radius *= scale;
    this.#canvas.style.transform = `translate3d(${x - inset}px,${y - inset}px,0)`;

    const sleeping = pose.action === 'sleep';
    if (sleeping !== this.#sleeping) {
      this.#sleeping = sleeping;
      this.#emit('moss-sleep', { sleeping });
    }
    if (paused || (reduced && !Number.isFinite(duration))) return;
    if (!reduced && (this.#toy?.active || this.#press || this.#model.attacking ||
        this.#age < 1 || Number.isFinite(duration))) this.#request();
    else {
      const delay = reduced ? duration - this.#age : 1 / 30;
      this.#timer = setTimeout(this.#request, delay * 1000);
    }
  };
}

if (globalThis.customElements && !customElements.get('moss-pet')) {
  customElements.define('moss-pet', MossPet);
}
