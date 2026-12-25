// Fails the build when anything from the mock API reached the production bundle.
import fs from 'node:fs';
import path from 'node:path';

const MARKER = 'waffle-mock-api';
const dist = path.resolve(import.meta.dirname, '..', 'dist');

function walk(dir) {
  return fs.readdirSync(dir, { withFileTypes: true }).flatMap((e) => (e.isDirectory() ? walk(path.join(dir, e.name)) : [path.join(dir, e.name)]));
}

const files = walk(dist).filter((f) => /\.(js|css|html)$/.test(f));
if (files.length === 0) throw new Error('dist is empty');
const bad = files.filter((f) => fs.readFileSync(f, 'utf8').includes(MARKER));
if (bad.length > 0) {
  console.error(`Mock API code found in: ${bad.join(', ')}`);
  process.exit(1);
}
console.log(`Checked ${files.length} built files: no mock API code.`);
