// Builds catalogs from the numbered or sectioned text files in i18n-work/ (not in git).
//   node scripts/i18n-merge.mjs en            sectioned files en*.txt -> locales/en.json
//   node scripts/i18n-merge.mjs list          numbered English source, one text per line, to translate from
//   node scripts/i18n-merge.mjs <language>    <language>*.txt with lines `N|text` or `key|text` -> locales/<language>.json
// Only texts given are replaced, and only their source hashes move, so an old translation stays marked as stale.
import fs from 'node:fs';
import path from 'node:path';
import { baseKey, sourceHash } from './i18n-check.mjs';

const root = path.resolve(import.meta.dirname, '..');
const work = path.join(root, 'i18n-work');
const locales = path.join(root, 'src/i18n/locales');
const read = (file) => (fs.existsSync(file) ? JSON.parse(fs.readFileSync(file, 'utf8')) : {});
const write = (file, value) => fs.writeFileSync(file, `${JSON.stringify(value, null, 2)}\n`);
const lines = (prefix) => fs.readdirSync(work).filter((f) => new RegExp(`^${prefix}\\d*\\.txt$`).test(f)).sort().flatMap((f) => fs.readFileSync(path.join(work, f), 'utf8').split('\n')).filter((l) => l.trim() !== '');
const command = process.argv[2];

/** Every key a language needs, with the English text it is translated from. */
export function wanted(english, code) {
  const forms = new Intl.PluralRules(code).resolvedOptions().pluralCategories;
  const result = new Map();
  for (const key of Object.keys(english)) {
    const base = baseKey(key);
    if (base !== key && english[`${base}_other`] !== undefined) forms.forEach((f) => result.set(`${base}_${f}`, english[`${base}_${f}`] ?? english[`${base}_other`]));
    else result.set(key, english[key]);
  }
  return result;
}

if (command === 'en') {
  const catalog = {};
  let group = '';
  for (const line of lines('en')) {
    if (line.startsWith('#')) { group = line.slice(1).trim(); continue; }
    const at = line.indexOf('|');
    if (at < 1) throw new Error(`Not a text line: ${line}`);
    const key = `${group}.${line.slice(0, at)}`;
    if (catalog[key] !== undefined && catalog[key] !== line.slice(at + 1)) throw new Error(`Twice: ${key}`);
    catalog[key] = line.slice(at + 1);
  }
  write(path.join(locales, 'en.json'), Object.fromEntries(Object.entries(catalog).sort(([a], [b]) => (a < b ? -1 : 1))));
  console.log(`${Object.keys(catalog).length} English texts.`);
} else if (command) {
  const english = read(path.join(locales, 'en.json'));
  // Plural forms are asked for by key, everything else by number.
  const single = Object.keys(english).filter((k) => baseKey(k) === k || english[`${baseKey(k)}_other`] === undefined);
  if (command === 'list') {
    single.forEach((k, i) => console.log(`${i + 1}|${k}|${english[k]}`));
    Object.keys(english).filter((k) => !single.includes(k)).forEach((k) => console.log(`${k}|${english[k]}`));
  } else {
    const file = path.join(locales, `${command}.json`);
    const catalog = read(file);
    const status = read(path.join(root, 'src/i18n/status.json'));
    const entry = status[command] ?? { reviewed: false, reviewer: null, reviewedUtc: null, sources: {} };
    const need = wanted(english, command);
    for (const line of lines(command)) {
      const at = line.indexOf('|');
      const name = line.slice(0, at);
      const key = /^\d+$/.test(name) ? single[Number(name) - 1] : name;
      if (at < 1 || !key || !need.has(key)) throw new Error(`Unknown key: ${line.slice(0, 80)}`);
      const text = line.slice(at + 1);
      if (catalog[key] !== text) { entry.reviewed = false; entry.reviewer = null; entry.reviewedUtc = null; }
      catalog[key] = text;
      for (const source of Object.keys(english)) if (source === key || (baseKey(source) === baseKey(key) && baseKey(key) !== key)) entry.sources[source] = sourceHash(english[source]);
    }
    for (const key of Object.keys(entry.sources)) if (english[key] === undefined) delete entry.sources[key];
    entry.sources = Object.fromEntries(Object.entries(entry.sources).sort(([a], [b]) => (a < b ? -1 : 1)));
    status[command] = entry;
    write(file, Object.fromEntries([...need.keys()].filter((k) => catalog[k] !== undefined).sort().map((k) => [k, catalog[k]])));
    write(path.join(root, 'src/i18n/status.json'), Object.fromEntries(Object.entries(status).sort(([a], [b]) => (a < b ? -1 : 1))));
    console.log(`${command}: ${[...need.keys()].filter((k) => catalog[k] === undefined).length} of ${need.size} missing.`);
  }
}
