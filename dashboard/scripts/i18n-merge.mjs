// Moves texts between the catalogs and plain files in i18n-work/ (not in git), one `key|text` per line.
//   node scripts/i18n-merge.mjs list <language>   texts that are missing or stale in a language, with their English source
//   node scripts/i18n-merge.mjs <language>        i18n-work/<language>*.txt -> locales/<language>.json and status.json
//   node scripts/i18n-merge.mjs reviewed <language> <reviewer>   marks a language as reviewed by a person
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

if (command === 'reviewed') {
  const [language, reviewer] = process.argv.slice(3);
  const file = path.join(root, 'src/i18n/status.json');
  const status = read(file);
  if (!status[language] || !reviewer?.trim()) throw new Error('Give a language that has a catalog and the reviewer.');
  Object.assign(status[language], { reviewed: true, reviewer: reviewer.trim(), reviewedUtc: new Date().toISOString() });
  write(file, status);
} else if (command) {
  const english = read(path.join(locales, 'en.json'));
  if (command === 'list') {
    const language = process.argv[3] ?? '';
    const catalog = read(path.join(locales, `${language}.json`));
    const sources = read(path.join(root, 'src/i18n/status.json'))[language]?.sources ?? {};
    const stale = (key) => Object.keys(english).some((k) => (k === key || (baseKey(k) === baseKey(key) && baseKey(k) !== k)) && sources[k] !== sourceHash(english[k]));
    for (const [key, text] of wanted(english, language)) if (catalog[key] === undefined || stale(key)) console.log(`${key}|${text}`);
  } else {
    const file = path.join(locales, `${command}.json`);
    const catalog = read(file);
    const status = read(path.join(root, 'src/i18n/status.json'));
    const entry = status[command] ?? { reviewed: false, reviewer: null, reviewedUtc: null, sources: {} };
    const need = wanted(english, command);
    for (const line of lines(command)) {
      const at = line.indexOf('|');
      const key = line.slice(0, at);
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
