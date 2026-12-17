import fs from 'node:fs';
import path from 'node:path';
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';

const run = promisify(execFile);
const [rawDir = 'raw', dataDir = 'data'] = process.argv.slice(2);
fs.mkdirSync(path.join(dataDir, 'audio'), { recursive: true });
fs.copyFileSync(path.join(rawDir, 'sounds.json'), path.join(dataDir, 'sounds.json'));

const files = fs.readdirSync(path.join(rawDir, 'audio'))
  .filter((f) => f.endsWith('.wav'))
  .filter((f) => !fs.existsSync(path.join(dataDir, 'audio', f.replace(/\.wav$/, '.m4a'))));
const failed = [];
let done = 0;

async function one(file) {
  const out = path.join(dataDir, 'audio', file.replace(/\.wav$/, '.m4a'));
  try {
    await run('ffmpeg', ['-v', 'error', '-y', '-i', path.join(rawDir, 'audio', file), '-ac', '2', '-c:a', 'aac', '-b:a', '64k', '-movflags', '+faststart', out]);
  } catch {
    failed.push(file);
  }
  if (++done % 500 === 0) console.log(`${done}/${files.length}`);
}

const queue = [...files];
await Promise.all(Array.from({ length: 8 }, async () => {
  while (queue.length) await one(queue.shift());
}));
console.log(`encoded ${done - failed.length}, failed ${failed.length}${failed.length ? `: ${failed.slice(0, 10).join(' ')}` : ''}`);
