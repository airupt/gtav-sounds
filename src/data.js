const DATA_URL = import.meta.env.VITE_DATA_URL ?? 'https://cdn.airupt.dev/gtav/sounds/v1/';

async function fetchJson(url) {
  const res = await fetch(url);
  if (!res.ok) throw new Error(`${res.status} ${url}`);
  return res.json();
}

const isHash = (name) => /^0x[0-9A-F]{8}$/.test(name);
const byName = (a, b) => isHash(a.name) - isHash(b.name) || a.name.localeCompare(b.name, 'en', { sensitivity: 'base' });

export async function loadSets() {
  const index = await fetchJson(`${DATA_URL}index.json?t=${Date.now()}`);
  const data = await fetchJson(DATA_URL + index.sounds);
  return data.sets
    .map(([name, items]) => {
      const sounds = items
        .map(([sound, key, length, synth]) => ({
          name: sound,
          named: !isHash(sound),
          url: key && index[`audio/${key}`] ? DATA_URL + index[`audio/${key}`] : null,
          length,
          synth: synth === 1,
          lower: sound.toLowerCase(),
        }))
        .sort(byName);
      return { name, named: !isHash(name), sounds, lower: name.toLowerCase() };
    })
    .sort(byName);
}
