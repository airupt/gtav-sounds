import './style.css';
import { loadSets } from './data.js';

const input = document.querySelector('#q');
const count = document.querySelector('#count');
const setsEl = document.querySelector('#sets');
const detail = document.querySelector('#detail');
const toast = document.querySelector('#toast');
const params = new URLSearchParams(location.search);
input.value = params.get('q') ?? '';

const audio = new Audio();
let playing = null;

let toastTimer;
function copy(text) {
  navigator.clipboard?.writeText(text);
  toast.textContent = `Copied ${text}`;
  toast.classList.add('on');
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => toast.classList.remove('on'), 1400);
}

function el(tag, cls, text) {
  const e = document.createElement(tag);
  if (cls) e.className = cls;
  if (text !== undefined) e.textContent = text;
  return e;
}

function stop() {
  audio.pause();
  playing?.classList.remove('on');
  playing = null;
}

audio.addEventListener('ended', stop);

function play(button, url) {
  if (playing === button) { stop(); return; }
  stop();
  playing = button;
  button.classList.add('on');
  audio.src = url;
  audio.play().catch(stop);
}

const lua = (sound, set) => `PlaySoundFrontend(-1, "${sound}", "${set}", true)`;

function main(sets) {
  let selected = null;
  let rows = sets;
  const total = sets.reduce((a, s) => a + s.sounds.length, 0);

  function sync() {
    const p = new URLSearchParams();
    if (input.value) p.set('q', input.value);
    if (selected) p.set('set', selected.name);
    history.replaceState(null, '', p.size ? `?${p}` : location.pathname);
  }

  function renderDetail() {
    if (!selected) { detail.replaceChildren(el('p', 'empty', 'Pick a soundset.')); return; }
    const q = input.value.trim().toLowerCase();
    const head = el('div', 'head');
    const title = el('button', 'title', selected.name);
    title.type = 'button';
    title.title = 'Copy soundset name';
    title.onclick = () => copy(selected.name);
    head.append(title, el('span', 'n', `${selected.sounds.length} sounds`));
    const list = el('div', 'sounds');
    const sounds = q && !selected.lower.includes(q) ? [...selected.sounds].sort((a, b) => b.lower.includes(q) - a.lower.includes(q)) : selected.sounds;
    for (const s of sounds) {
      const row = el('div', 'sound');
      if (q && s.lower.includes(q)) row.classList.add('hit');
      const btn = el('button', 'play');
      btn.type = 'button';
      btn.title = s.url ? 'Play' : s.synth ? 'Synthesized by the game at runtime' : 'No audio file';
      btn.disabled = !s.url;
      btn.onclick = () => play(btn, s.url);
      const name = el('button', 'name', s.name);
      name.type = 'button';
      name.title = 'Copy sound name';
      name.onclick = () => copy(s.name);
      const len = el('span', 'len', s.url ? `${s.length.toFixed(1)} s` : s.synth ? 'synth' : '–');
      if (!s.url) len.title = s.synth ? 'Synthesized by the game at runtime, no audio file' : 'No audio file';
      const code = el('button', 'code', 'Lua');
      code.type = 'button';
      code.title = s.named && selected.named ? lua(s.name, selected.name) : 'Needs a readable name';
      code.disabled = !(s.named && selected.named);
      code.onclick = () => copy(lua(s.name, selected.name));
      row.append(btn, name, len, code);
      list.append(row);
    }
    detail.replaceChildren(head, list);
    detail.scrollTop = 0;
  }

  function select(set) {
    selected = set;
    stop();
    for (const b of setsEl.children) b.classList.toggle('on', b.set === set);
    document.body.classList.add('viewing');
    renderDetail();
    sync();
  }

  function filter() {
    const q = input.value.trim().toLowerCase();
    rows = !q ? sets : sets.filter((s) => s.lower.includes(q) || s.sounds.some((x) => x.lower.includes(q)));
    setsEl.replaceChildren(...rows.map((s) => {
      const b = el('button', 'set');
      b.type = 'button';
      b.set = s;
      const hits = q && !s.lower.includes(q) ? s.sounds.filter((x) => x.lower.includes(q)).length : s.sounds.length;
      b.append(el('span', 'name', s.name), el('span', 'n', String(hits)));
      b.classList.toggle('on', s === selected);
      b.onclick = () => select(s);
      return b;
    }));
    count.textContent = q
      ? `${rows.length.toLocaleString('en')} soundsets match`
      : `${sets.length.toLocaleString('en')} soundsets, ${total.toLocaleString('en')} sounds`;
    if (selected) renderDetail();
    sync();
  }

  let timer;
  input.addEventListener('input', () => { clearTimeout(timer); timer = setTimeout(filter, 100); });
  document.querySelector('#back').addEventListener('click', () => { stop(); document.body.classList.remove('viewing'); });
  filter();
  const start = sets.find((s) => s.name === params.get('set')) ?? sets.find((s) => s.name === 'HUD_FRONTEND_DEFAULT_SOUNDSET') ?? sets[0];
  select(start);
  setsEl.querySelector('.on')?.scrollIntoView({ block: 'center' });
  if (!params.get('set')) document.body.classList.remove('viewing');
  input.focus();
}

loadSets().then(main).catch((err) => {
  count.textContent = `Failed to load data: ${err.message}`;
});
