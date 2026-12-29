import { reviewPose } from './review.mjs';
const $ = id => document.getElementById(id);
const catalog = await fetch('/roster').then(r => r.json());
const newcomers = new Set(['possum','otter','bao']);
const toys = [
  ['Butterfly','Flutter','Compare the gliding wings with the folded, resting pose.'],
  ['Bubble','Bubbles','Play through the drift, then switch to a slow close-up of the film breaking.'],
  ['Football','Football','Pause the roll to inspect the curved seams. Hold the ball to stop the spin.'],
  ['Yarn','Yarn','Watch the slack in the thread as the ball rolls.']
];
const backdrops = { Sage:'#dfeadb', Peach:'#f8e3d4', Cloud:'#dcebf4', Lilac:'#eae1f0', Butter:'#f8edc9', Ink:'#2e3f46' };
const defaults = {coat:'Natural',outfit:'None',thread:'Pine',mittens:false,outline:true,anime:false,
  eyeSize:100,earSize:100,softness:55,backdrop:'Sage',preset:'Original',earColor:'',eyeColor:'',coatColor:''};
const designs = {
  Original:{},
  'Rose knit':{outfit:'Sweater',thread:'Berry',eyeSize:108,earColor:'#ec9497',backdrop:'Peach'},
  Bluebell:{outfit:'Scarf',thread:'Sky',coat:'Snow',eyeColor:'#4667ba',earSize:110,backdrop:'Cloud'},
  'Plum jam':{outfit:'Tee',thread:'Plum',coat:'Midnight',eyeColor:'#e3aa45',anime:true,backdrop:'Lilac'},
  'Honey pot':{coat:'Cocoa',outfit:'Sweater',thread:'Honey',mittens:true,anime:true,earSize:93,backdrop:'Butter'},
  'Mint jelly':{coatColor:'#68bc9b',eyeColor:'#245147',earColor:'#edb5a4',softness:91,
    eyeSize:110,outline:false,backdrop:'Cloud'}
};
const yarn = {Pine:'#278772',Berry:'#de4a68',Honey:'#ee912a',Sky:'#488eda',Plum:'#9861bf'};
function load(key) {
  try { return JSON.parse(localStorage.getItem(key)) ?? {}; } catch { return {}; }
}
const poses = { ...catalog.poses, Stand:3, Type:4 };
const review = reviewPose(location.hash,catalog,poses);
const saved = review ? {} : load('moss-studies-v1');
const looks = saved.looks || {}, votes = saved.votes || {}, pins = saved.pins || {};
const group = [...new Set(catalog.pets.map(p=>p.group))];
let pet = catalog.pets.find(p=>p.id === saved.pet) || catalog.pets.find(p=>p.id==='moss');
let mode = saved.mode || '2D', action = saved.action in poses ? saved.action : 'Wave';
let toy = null, detail = false, angle = saved.angle ?? 15, music = false, reach = 0, aimY;
let play = !matchMedia('(prefers-reduced-motion: reduce)').matches, progress = .36;
let generation = 0, changed = true, version, instance, ui, serverError = '';
const look = () => looks[pet.id] ||= { ...defaults };
const press = (e,on) => e.setAttribute('aria-pressed',String(on));
function invalidate() { changed = true; generation++; }
function save() {
  if(review)return;
  try { localStorage.setItem('moss-studies-v1',JSON.stringify({looks,votes,pins,mode,pet:pet.id,angle,action})); }
  catch { notice('Browser storage is unavailable. Save designs to keep a copy.'); }
}
function notice(message) {
  $('error').hidden = !message;
  $('error').textContent = message || '';
}
function button(parent,label,click) {
  const b = document.createElement('button');
  b.textContent = label;
  b.onclick = click;
  parent.append(b);
  return b;
}
function frame(params) {
  return '/frame?' + new URLSearchParams(params);
}
function thumbnail(params) {
  const img = new Image();
  img.alt = '';
  img.loading = 'lazy';
  img.width = img.height = 144;
  img.src = frame({action:'Sit',angle:12,time:.7,size:144,...params});
  return img;
}
function list() {
  const list = $('list');
  list.replaceChildren();
  function item(label,kind,params,active,click,score) {
    const b = button(list,'',click);
    press(b,active);
    const text = document.createElement('span'), sub = document.createElement('small');
    text.textContent = label;
    sub.textContent = kind;
    text.append(sub);
    b.append(thumbnail(params),text);
    if(score) {
      const mark = document.createElement('em');
      mark.textContent = score === 'Keep' ? '♥' : '–';
      b.append(mark);
    }
  }
  if(toy) {
    for(const [id,name] of toys) item(name,'',{toy:id},toy===id,()=>chooseToy(id));
    return;
  }
  const q = $('search').value.toLowerCase().trim(), f = $('family').value;
  for(const p of catalog.pets) {
    if(f==='New' ? !newcomers.has(p.id) : f && f!==p.group && votes[p.id]!==f) continue;
    if(![p.name,p.kind,p.trait].join(' ').toLowerCase().includes(q)) continue;
    item(p.name,p.kind,{pet:p.id},p===pet,()=>{
      pet = p;
      for(const el of list.children) press(el,el.querySelector('span').firstChild.textContent===pet.name);
      update(true);
    },votes[p.id]);
  }
  if(!list.childElementCount) {
    const empty = document.createElement('p');
    empty.textContent = f === 'Keep' ? 'Shortlist a pet to see it here.' : 'No matches yet.';
    list.append(empty);
  }
}
function revealSelection() {
  const list=$('list'), item=list.querySelector('[aria-pressed=true]');
  if(!item)return;
  const r=item.getBoundingClientRect(), shelf=list.getBoundingClientRect();
  if(r.left<shelf.left || r.right>shelf.right)list.scrollLeft+=r.left-shelf.left-6;
  if(r.top<shelf.top || r.bottom>shelf.bottom)list.scrollTop+=r.top-shelf.top-5;
}
matchMedia('(max-width:820px)').addEventListener('change',()=>requestAnimationFrame(revealSelection));
function presetCards() {
  $('presets').replaceChildren();
  for(const [name,fields] of Object.entries(designs)) {
    const design = {...defaults,...fields,preset:name};
    const jelly = name==='Mint jelly';
    const b = button($('presets'),name,()=>{
      looks[pet.id]={...design};
      const switchMode=jelly && mode==='2D';
      if(switchMode) mode='3D';
      update(switchMode);
    });
    b.dataset.preset=name;
    b.style.setProperty('--bg',backdrops[design.backdrop]);
    b.prepend(thumbnail({...design,pet:pet.id,sculpted:jelly || mode==='3D',size:174}));
  }
}
function dots(id,palette,fn) {
  for(const [key,color] of Object.entries(palette)) {
    const b=button($(id),'',()=>fn(key));
    b.title=key;
    b.setAttribute('aria-label',key);
    b.style.setProperty('--bg',color);
  }
}
function shelf() {
  const library=$('savedLooks');
  library.replaceChildren();
  for(const [i,study] of (pins[pet.id] || []).entries()) {
    const row=document.createElement('div');
    row.className='row';
    const label=study.look.preset || (study.look.outfit==='None' ? 'Custom' : study.look.outfit);
    const pick=button(row,label+' · '+study.mode,()=>{
      looks[pet.id]={...study.look};
      mode=study.mode;
      update(true);
    });
    pick.prepend(thumbnail({...study.look,pet:pet.id,sculpted:study.mode==='3D'}));
    const remove=button(row,'×',()=>{
      pins[pet.id].splice(i,1);
      shelf();save();
    });
    remove.className='remove';
    remove.setAttribute('aria-label','Remove saved '+label+' look');
    library.append(row);
  }
}
$('pin').onclick=()=>{
  const items=pins[pet.id] ||= [];
  const study={look:{...look()},mode};
  const existing=items.findIndex(item=>JSON.stringify(item)===JSON.stringify(study));
  if(existing>=0)items.splice(existing,1);
  items.unshift(study);
  shelf();save();
  $('savedLooks').firstElementChild.scrollIntoView({block:'nearest'});
};
function setLook(k,value) {
  look()[k]=value;
  if(k!=='backdrop') look().preset='';
  update();
}
dots('thread',yarn,k=>setLook('thread',k));
dots('backdrop',backdrops,k=>setLook('backdrop',k));
let toyBg='Cloud';
dots('toyBg',backdrops,k=>{toyBg=k; update();});
for(const [id,values] of [['coat',catalog.coats],['outfit',catalog.outfits],['family',group]]) {
  for(const name of values) $(id).add(new Option(name,name));
}
for(const [key,name] of [['coatColor','Coat'],['eyeColor','Eyes'],['earColor','Ears']]) {
  const row = document.createElement('div'), input=document.createElement('input'), label=document.createElement('label');
  row.className='row';
  input.type='color'; input.id=key;
  label.htmlFor=key;
  label.textContent=name;
  row.append(label,input);
  button(row,'Default',()=>setLook(key,''));
  $('colors').append(row);
}
const accents={
  moss:['Leaves','Leaf','#b5dc4c'], bao:['Lettuce','Lettuce','#95c84b'],
  possum:['Ears','Ear','#f5a5ab'], otter:['Ears','Ear','#ef987c'],
  inky:['Arms','Arm','#9465ba'], axolotl:['Gills','Gill','#ff7798'],
  lark:['Crest','Crest'], ayush:['Crest','Crest'], ducky:['Crest','Crest'],
  waffle:['Crest','Crest'], puck:['Mask','Mask','#fff4dc'], skipper:['Goggles','Goggle','#834425'],
  vesper:['Antennae','Antenna','#ffdf83'], quire:['Crest','Crest','#ff7566'],
  frog:['Brow','Brow'], hermit:['Stalks','Stalk']
};
function colorDefaults(style) {
  // Start the picker on the underlying pigment. Highlights and markings
  // remain part of the artwork until the user actually chooses a dye.
  const base=pet.id!=='ayush' && catalog.tints?.[style.coat] || (style.anime ? pet.anime : pet.natural);
  const [part,size,accent]=accents[pet.id] || ['Ears','Ear','#f4ada8'];
  $('earColor').previousSibling.textContent=part;
  $('earLabel').textContent=size+' size';
  return {...base,earColor:accent || style.coatColor || base?.coatColor};
}
const fields = ['coat','outfit','mittens','eyeSize','earSize','anime','outline','softness','coatColor','eyeColor','earColor'];
for(const k of fields) {
  const input=$(k);
  input.oninput=()=>{
    if(k==='coat') look().coatColor='';
    if(k==='coatColor') look().coat='Natural';
    setLook(k,input.type==='checkbox'?input.checked:input.type==='range'?input.valueAsNumber:input.value);
  };
}
function chooseToy(id) {
  toy=id;
  $('held').checked=false;
  progress=.12;
  list();
  update(!toy);
}
function setAction(name) {
  aimY=undefined;
  action=name;
  progress=play ? 0 : .4;
  update();
}
// Keys act like instrument pads only while the dedicated control has focus.
// Each paw retains a single live contact, never a stream of keystrokes.
const keyboard=$('keyboard');
const padIndex=new Map();
for(const [side,rows] of [
  ['54321 -','TREWQ -','GFDSA CapsLock','BVCXZ ShiftLeft'],
  ['67890 Backspace','YUIOP BracketLeft','HJKL; Enter','NM,./ ShiftRight']
].entries()) {
  for(const [i,row] of rows.entries()) {
    const [keys,edge]=row.split(' ');
    const marks={';':'Semicolon',',':'Comma','.':'Period','/':'Slash'};
    for(const [col,k] of [...keys].entries()) {
      const code=marks[k] || (/\d/.test(k)?'Digit':'Key')+k;
      padIndex.set(code,[side,1+i*6+col]);
    }
    if(edge!=='-') padIndex.set(edge,[side,6+i*6]);
  }
}
let listening=false;
const pads=[null,null];
function listen(on) {
  if(listening===on)return;
  listening=on;
  pads.fill(null);
  press(keyboard,on);
  keyboard.querySelector('span').textContent=on?'Press keys · Esc to stop':'Try keyboard';
  if(on)keyboard.focus({preventScroll:true});
  invalidate();
}
keyboard.onclick=()=>listen(!listening);
keyboard.onblur=()=>listen(false);
window.addEventListener('blur',()=>listen(false));
document.addEventListener('visibilitychange',()=>{if(document.hidden)listen(false);});
keyboard.onkeydown=e=>{
  if(!listening || e.metaKey || e.ctrlKey || e.altKey || e.isComposing)return;
  if(e.code==='Escape') { e.stopPropagation();listen(false);return; }
  const pad=padIndex.get(e.code), space=e.code==='Space';
  if(!pad && !space)return;
  e.preventDefault();
  const at=performance.now();
  if(space)pads[0]=pads[1]={cap:25,at};
  else pads[pad[0]]={cap:pad[1],at};
  invalidate();
};
function pawPose(now) {
  return pads.map((p,i)=>{
    if(!p)return '0,0';
    const ms=Math.round(now-p.at);
    if(ms>=170) { pads[i]=null;return '0,0'; }
    return p.cap+','+Math.max(20,ms);
  }).join(',');
}
// Keep Stand as the saved action so old studies and review links still open.
function poseName(name) {
  return name==='Stand' && pet.feline ? 'Reach' : name;
}
function moves() {
  const choices = ['Idle','Wave','Stand','Walk','Run','Jump','Type'];
  const label = k => k==='Run' && pet.flies ? 'Fly' : poseName(k);
  $('moves').replaceChildren();
  if(toy) {
    const state=toy==='Bubble'?'Burst':'Held';
    for(const name of ['Free',state]) {
      const b=button($('moves'),name,()=>{$('held').checked=name===state;update();});
      press(b,$('held').checked===(name===state));
    }
    return;
  }
  for(const name of choices) press(button($('moves'),label(name),()=>setAction(name)),action===name);
  const more=document.createElement('select');
  more.setAttribute('aria-label','More actions');
  more.add(new Option('More…',''));
  for(const name of Object.keys(poses).filter(n=>!choices.includes(n))) more.add(new Option(name,name));
  more.value = choices.includes(action)?'':action;
  more.onchange=()=>{if(more.value)setAction(more.value);};
  $('moves').append(more);
}
function update(rebuild=false) {
  const style=look(), compare=!toy && mode==='Both';
  const bg=toy?toyBg:style.backdrop;
  document.documentElement.style.setProperty('--field',backdrops[bg]);
  $('stage').style.setProperty('--stageink', bg==='Ink'?'#fffcf0':'#283d35');
  $('title').textContent=toy?toys.find(t=>t[0]===toy)[1]:pet.name;
  $('trait').textContent=toy?'Toy study':pet.trait;
  if(spin && (toy || pet!==spin.pet || action!==spin.action)) setSpin(false);
  $('rotation').hidden=!!toy || action==='Type';
  keyboard.hidden=!!toy || action!=='Type';
  if(keyboard.hidden)listen(false);
  $('screen').classList.toggle('typing',!keyboard.hidden);
  $('aim').hidden=!!toy || action!=='Stand';
  $('center').disabled=reach===0 && aimY===undefined;
  $('screen').classList.toggle('aiming',!$('aim').hidden);
  $('two').hidden=$('splitlabels').hidden=!compare;
  $('petOptions').hidden=$('modes').hidden=$('filters').hidden=!!toy;
  $('toyOptions').hidden=!toy;
  $('heldText').textContent=toy==='Bubble'?'Burst':'Held';
  $('toyTip').textContent=toy?toys.find(t=>t[0]===toy)[2]:'';
  $('palette').hidden=detail; $('features').hidden=!detail;
  $('soft').hidden=mode==='2D';
  $('music').disabled=action==='Type';
  $('music').checked=music && action!=='Type';
  if(!spin) showAngle(angle);
  for(const id of ['pets','toys','looks','details','keep','later']) {
    press($(id),{pets:!toy,toys:!!toy,looks:!detail,details:detail,keep:votes[pet.id]==='Keep',later:votes[pet.id]==='Later'}[id]);
  }
  $('keep').textContent=votes[pet.id]==='Keep'?'♥ Shortlisted':'♡ Shortlist';
  $('coat').disabled=pet.id==='ayush';
  if(rebuild) { presetCards();shelf(); }
  for(const b of $('modes').children) press(b,b.dataset.mode===mode);
  for(const b of $('presets').children) press(b,b.dataset.preset===style.preset);
  for(const b of $('thread').children) press(b,b.title===style.thread);
  for(const b of $(toy?'toyBg':'backdrop').children) press(b,b.title===bg);
  const tones=colorDefaults(style);
  for(const k of fields) {
    const field=$(k);
    if(field.type==='checkbox') field.checked=style[k];
    else if(field.type==='color') {
      field.value=style[k] || tones[k] || '#808080';
      field.nextSibling.disabled=!style[k];
      field.nextSibling.textContent=style[k]?'Reset':'Auto';
      field.nextSibling.setAttribute('aria-label','Reset '+field.previousSibling.textContent.toLowerCase()+' color');
    } else field.value=style[k] || 0;
    if(field.type==='range') field.title=field.value+'%';
  }
  moves();
  invalidate();
  save();
}
$('search').oninput=$('family').onchange=list;
$('pets').onclick=()=>chooseToy(null);
$('toys').onclick=()=>chooseToy('Butterfly');
$('looks').onclick=()=>{detail=false;update();};
$('details').onclick=()=>{detail=true;update();};
$('held').onchange=()=>update();
$('music').onchange=()=>{music=$('music').checked;invalidate();};
$('reset').onclick=()=>{delete looks[pet.id];update();};
for(const [id,value] of [['keep','Keep'],['later','Later']]) $(id).onclick=()=>{
  if(votes[pet.id]===value) delete votes[pet.id]; else votes[pet.id]=value;
  list();update();
};
for(const b of $('modes').children) b.onclick=()=>{mode=b.dataset.mode;update(true);};
// A turn is a temporary camera move. Keep the saved angle and the pose
// clock independent so a paused paw can be inspected from every side.
let spin=null;
const wrap=n=>Math.round(Math.abs(n)<=180 ? n : ((n+540)%360+360)%360-180);
function showAngle(view) {
  $('angle').value=view;
  $('front').textContent=view+'°';
}
function setSpin(on) {
  spin=on?{pet,action,degrees:0}:null;
  const b=$('spin');
  press(b,on);
  b.title=on?'Stop here or press Esc to return':'Turn once at playback speed';
  b.setAttribute('aria-label',on?'Stop at this angle':'Turn 360°');
  b.querySelector('span').textContent=on?'Stop':'360°';
  if(!on) showAngle(angle);
  invalidate();
}
$('spin').onclick=()=>{
  if(!spin) return setSpin(true);
  turn($('angle').valueAsNumber);
  save();
};
function turn(n) {
  if(spin) setSpin(false);
  angle=wrap(n);
  showAngle(angle);
  invalidate();
}
$('angle').oninput=()=>turn($('angle').valueAsNumber);
$('angle').onchange=save;
$('front').onclick=()=>{turn(0);save();};
$('reach').oninput=()=>{
  reach=$('reach').valueAsNumber;
  $('center').disabled=reach===0 && aimY===undefined;
  invalidate();
};
$('center').onclick=()=>{
  aimY=undefined;
  $('reach').value=reach=0;
  $('center').disabled=true;
  invalidate();
};
function expandStage(expand) {
  document.body.classList.toggle('expanded',expand);
  press($('expand'),expand);
  const title=expand?'Restore panels (Esc)':'Expand stage';
  $('expand').title=title;
  $('expand').setAttribute('aria-label',title);
  $('expand').querySelector('path').setAttribute('d',expand
    ?'M4 9h5V4m5 0v5h5M9 20v-5H4m16 0h-5v5'
    :'M9 4H4v5m11-5h5v5M4 15v5h5m11-5v5h-5');
  if(!expand)revealSelection();
  invalidate();
}
$('expand').onclick=()=>expandStage(!document.body.classList.contains('expanded'));
$('screen').onpointerdown=e=>{
  if(toy || action==='Type')return;
  if(spin)turn($('angle').valueAsNumber);
  $('screen').setPointerCapture(e.pointerId);
  if(action==='Stand') {
    playback(false);
    const rect=(mode==='Both' && e.clientX>$('two').getBoundingClientRect().left ? $('two') : $('one')).getBoundingClientRect();
    const scale=Math.min(rect.width,rect.height)/220;
    const guide=ev=>{
      const dx=(ev.clientX-rect.left-rect.width/2)/scale;
      const dy=(ev.clientY-rect.top-rect.height/2)/scale;
      reach=Math.max(-42,Math.min(42,Math.round(dx/2.36)));
      aimY=Math.max(-52,Math.min(34,Math.round((dy+5)/2.36)));
      $('reach').value=reach;
      $('center').disabled=false;
      invalidate();
    };
    $('screen').onpointermove=guide;
    guide(e);
    return;
  }
  const x=e.clientX, start=angle;
  $('screen').onpointermove=p=>turn(start+(p.clientX-x)*.72);
};
$('screen').onlostpointercapture=()=>{$('screen').onpointermove=null;save();};
const duration=()=>toy?4:poses[action];
function playback(value) {
  play=value;
  if(play) aimY=undefined;
  $('center').disabled=reach===0 && aimY===undefined;
  invalidate();
  $('play').innerHTML=play?'<svg viewBox="0 0 24 24"><path d="M8 5v14M16 5v14" stroke-width="4"/></svg>':'<svg viewBox="0 0 24 24"><path fill="currentColor" d="M7 4v16l13-8Z"/></svg>';
  $('play').setAttribute('aria-label',play?'Pause':'Play');
}
$('play').onclick=()=>playback(!play);
$('timeline').oninput=()=>{playback(false);aimY=undefined;progress=Math.min(.9999,$('timeline').valueAsNumber/1000);invalidate();};
document.onkeydown=e=>{
  if(e.code==='Escape' && spin) return setSpin(false);
  if(e.target===document.body && e.code==='Space'){e.preventDefault();playback(!play);}
  if(e.code==='Escape' && document.body.classList.contains('expanded')) {
    expandStage(false);
    $('expand').focus({preventScroll:true});
  }
};
function urls(t,size,view) {
  if(toy)return [frame({toy,time:t,size,held:$('held').checked,popped:toy==='Bubble' && $('held').checked})];
  const common={...look(),pet:pet.id,time:t,size,action,angle:view,reach,music};
  if(aimY!==undefined)common.aimY=aimY;
  return (mode==='Both'?[false,true]:[mode==='3D']).map(sculpted=>frame({...common,sculpted}));
}
function download(blob,name) {
  const a=document.createElement('a');
  a.href=URL.createObjectURL(blob);a.download=name;a.click();
  setTimeout(()=>URL.revokeObjectURL(a.href),1500);
}
$('sheet').onclick=()=>download(new Blob([JSON.stringify({looks,votes,pins,pet:pet.id,action,mode,angle},null,2)],{type:'application/json'}),'Moss designs.json');
$('export').onclick=()=>{
  const c=document.createElement('canvas');
  c.width=$('one').width*($('two').hidden?1:2);c.height=$('one').height;
  const ctx=c.getContext('2d');
  ctx.drawImage($('one'),0,0);
  if(!$('two').hidden)ctx.drawImage($('two'),$('one').width,0);
  c.toBlob(blob=>download(blob,(toy||pet.name+' '+poseName(action))+'.png'));
};
// Never queue obsolete poses. Both images are presented together so a slow
// frame cannot show the illustrated paws ahead of the sculpted ones.
let busy=false, last=0;
async function tick(now) {
  requestAnimationFrame(tick);
  const moving=listening ? pads.some(Boolean) : play;
  if(busy || (!changed && !moving && !spin) || (!changed && now-last<32)) return;
  const elapsed=changed ? 0 : Math.min(.12,(now-last)/1000)*Number($('speed').value);
  if(play && !listening) progress=(progress+elapsed/duration())%1;
  if(spin) {
    spin.degrees+=elapsed*45;
    if(spin.degrees>=360) setSpin(false);
  }
  const view=spin ? wrap(angle+spin.degrees) : angle;
  const animate=moving || !!spin;
  last=now;busy=true;changed=false;
  const request=generation, t=progress*duration();
  const images=[];
  try {
    const large=document.body.classList.contains('expanded');
    const compare=mode==='Both' && !toy;
    const size=animate ? (large||!compare||listening?520:388) : (large?1000:compare?640:880);
    const headers=listening ? {'X-Moss-Paws':pawPose(now)} : {};
    for(const url of urls(t.toFixed(4),size,view)) {
      const r=await fetch(url,{headers});
      if(!r.ok)throw new Error('Frame unavailable');
      images.push(await createImageBitmap(await r.blob()));
    }
    if(request!==generation && !document.querySelector('#screen:active, input[type=range]:active'))return;
    images.forEach((image,i)=>{
      const c=$(i?'two':'one');
      if(c.width!==size)c.width=c.height=size;
      const ctx=c.getContext('2d');
      ctx.clearRect(0,0,size,size);ctx.drawImage(image,0,0);
    });
    if(request===generation) {
      if(spin) showAngle(view);
      $('timeline').value=Math.round(t/duration()*1000);
    }
    $('time').textContent=t.toFixed(2)+' s';
    notice(serverError);
  } catch {
    notice(serverError || 'Preview paused. Waiting for the local renderer…');
    await new Promise(resolve=>setTimeout(resolve,750)); changed=true;
  } finally { images.forEach(i=>i.close());busy=false; }
}
async function poll() {
  try {
    const r=await fetch('/revision');
    const next=await r.json();
    if(ui && (next.ui!==ui || next.instance!==instance)) {
      // C# changes can replace the roster and animation durations as well as the pictures.
      try {
        if(!review)sessionStorage.setItem('moss-reload',JSON.stringify({progress,play,detail,toy,reach,aimY,music,
          family:$('family').value,search:$('search').value,expanded:document.body.classList.contains('expanded')}));
      } catch { /* A renderer restart can still refresh a private tab. */ }
      return location.reload();
    }
    ui=next.ui;
    instance=next.instance;
    const stamp=next.instance+'/'+next.version;
    if(version!==undefined && version!==stamp) {
      list();update(true);
    }
    version=stamp;
    serverError=next.error;
    notice(serverError);
  } catch { notice('Waiting for the local renderer…'); }
  setTimeout(poll,document.hidden?5000:1200);
}
if(review) {
  // A comparison link should never replace the user's saved pet or edits.
  ({pet,action,angle,reach,aimY,music,progress}=review);
  play=false;
  mode='Both';
  looks[pet.id]={...defaults,...review.style};
  $('reach').value=reach;
  $('exitReview').hidden=false;
  document.querySelector('.brand span').textContent='Temporary copy';
  document.title='Moss · Pose preview';
}
window.addEventListener('hashchange',()=>{
  if(review || location.hash.startsWith('#study=')) location.reload();
});
try {
  const state=sessionStorage.getItem('moss-reload');
  if(state) {
    sessionStorage.removeItem('moss-reload');
    const resume=JSON.parse(state);
    ({progress,play,detail,toy,reach,aimY,music}=resume);
    $('family').value=resume.family||'';
    $('search').value=resume.search||'';
    if(resume.expanded)expandStage(true);
    $('reach').value=reach;
  }
} catch { /* Previews also work with storage disabled. */ }
list();update(true);playback(play);revealSelection();
requestAnimationFrame(tick);
poll();
