// Checks the catalogs and the code against each other. Fails on:
//   keys used in code that English does not have, English keys no code uses, text written into components,
//   missing or extra keys, wrong plural forms, lost placeholders or words between backticks, empty text or em dashes in a language,
//   and a translation whose English source changed since it was written.
// `--used` prints the keys the code names. `--groups` prints the groups that are read with values from the server.
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import ts from 'typescript';

const root = path.resolve(import.meta.dirname, '..');
const src = path.join(root, 'src');
export const LANGUAGES = ['es', 'pt-BR', 'fr', 'it', 'de', 'zh-Hans', 'ar', 'ru', 'ms', 'hi', 'ja'];
const PLURAL = /_(zero|one|two|few|many|other)$/;
/** Proper names, code and formats that read the same in every language. */
const LITERALS = new Set(['Waffle', 'NVIDIA GB10', 'JSON', 'openapi.json', 'mcp.json', '+', '/', '#', '-', '*', ';', ',', '. ', ':', '(', ')', '%', '/ ', ' /']);
const ATTRIBUTES = new Set(['title', 'label', 'aria-label', 'placeholder', 'alt', 'help', 'hint', 'data-hint', 'data-hint-title', 'note', 'summary', 'subtitle', 'description']);

export const sourceHash = (text) => crypto.createHash('sha256').update(text).digest('hex').slice(0, 12);
export const baseKey = (key) => key.replace(PLURAL, '');
/** Technical words between backticks. They are the same in every language. */
export const codeWords = (text) => [...text.matchAll(/`([^`]*)`/g)].map((m) => m[1]).sort();
export const placeholders = (text) => [...text.matchAll(/\{\{\s*(\w+)\s*\}\}/g)].map((m) => m[1]).sort();

function files(dir) {
  return fs.readdirSync(dir, { withFileTypes: true }).flatMap((e) => (e.isDirectory() ? files(path.join(dir, e.name)) : /\.tsx?$/.test(e.name) ? [path.join(dir, e.name)] : []));
}

/** Keys and key prefixes named by one file, and text written directly into its markup. */
export function scan(name, text) {
  const used = new Set();
  const groups = new Set();
  const hard = [];
  const tree = ts.createSourceFile(name, text, ts.ScriptTarget.Latest, true, name.endsWith('x') ? ts.ScriptKind.TSX : ts.ScriptKind.TS);
  const where = (node) => `${name}:${tree.getLineAndCharacterOfPosition(node.getStart()).line + 1}`;
  const words = (s) => /\p{L}{2,}/u.test(s) && !LITERALS.has(s.trim());
  const keyOf = (node) => {
    if (ts.isStringLiteralLike(node)) used.add(node.text);
    else if (ts.isTemplateExpression(node)) groups.add(node.head.text.replace(/\.$/, ''));
    else if (ts.isConditionalExpression(node)) { keyOf(node.whenTrue); keyOf(node.whenFalse); }
  };
  const visit = (node) => {
    if (ts.isCallExpression(node)) {
      const callee = node.expression.getText();
      const first = node.arguments[0];
      if (first && /^(t|i18next\.(t|exists))$/.test(callee)) keyOf(first);
      if (first && callee === 'say' && ts.isStringLiteralLike(first)) used.add(`validation.${first.text}`);
      if (first && /^(label|labelFor)$/.test(callee)) {
        if (!ts.isStringLiteralLike(first)) { /* The group is a variable: listed in DYNAMIC. */ }
        else if (node.arguments[1] && ts.isStringLiteralLike(node.arguments[1])) used.add(`${first.text}.${node.arguments[1].text}`);
        else groups.add(first.text);
      }
      if (/^(textFilter|numberFilter|yesNoFilter|choiceFilter)$/.test(callee) && first && ts.isStringLiteralLike(first)) used.add(`field.${first.text}`);
      if (callee === 'columnsFor') {
        groups.add('field');
        for (const a of node.arguments) if (ts.isStringLiteralLike(a)) used.add(`field.${a.text.replace(/^[!-]/, '').replace(/=.*$/, '')}`);
      }
    }
    if (ts.isStringLiteralLike(node) && /^(validation|error|missing)\.\w+$/.test(node.text)) used.add(node.text);
    if (ts.isJsxText(node) && words(node.text)) hard.push(`${where(node)} ${node.text.trim().slice(0, 60)}`);
    if (ts.isJsxAttribute(node) && ATTRIBUTES.has(node.name.getText()) && node.initializer && ts.isStringLiteral(node.initializer) && words(node.initializer.text)) hard.push(`${where(node)} ${node.name.getText()}="${node.initializer.text}"`);
    if (ts.isJsxExpression(node) && node.expression && ts.isStringLiteralLike(node.expression) && node.parent && ts.isJsxElement(node.parent) && words(node.expression.text)) hard.push(`${where(node)} ${node.expression.text}`);
    if (ts.isPropertyAssignment(node) && /^(title|label|help|hint|placeholder|note)$/.test(node.name.getText()) && ts.isStringLiteralLike(node.initializer) && / /.test(node.initializer.text) && words(node.initializer.text)) hard.push(`${where(node)} ${node.initializer.text}`);
    ts.forEachChild(node, visit);
  };
  visit(tree);
  return { used, groups, hard };
}

/** Groups whose name is itself a variable in the code: FieldValue and the option helpers. */
const DYNAMIC = ['dimension', 'role', 'step', 'source', 'access', 'kind', 'purpose', 'tokensSource', 'operation', 'sensitivity', 'status', 'provider', 'auth', 'confidence', 'record', 'probe', 'errorClass', 'template', 'eventType', 'retryDecision', 'choice', 'executor', 'stopReason', 'refusedBy', 'stepReason', 'origin', 'keyState', 'serverSetting', 'serverSettingHelp', 'serverSettingValue', 'fieldHelp', 'statusHelp', 'roleHelp', 'confidenceHelp', 'testFlag', 'testFlagHelp', 'testCode', 'testProblem', 'packCode'];

export function check() {
  const problems = [];
  const english = JSON.parse(fs.readFileSync(path.join(src, 'i18n/locales/en.json'), 'utf8'));
  const used = new Set();
  const groups = new Set(DYNAMIC);
  for (const file of files(src)) {
    const found = scan(path.relative(root, file), fs.readFileSync(file, 'utf8'));
    found.used.forEach((k) => used.add(k));
    found.groups.forEach((g) => groups.add(g));
    found.hard.forEach((h) => problems.push(`text in code: ${h}`));
  }
  const bases = new Set(Object.keys(english).flatMap((k) => [k, baseKey(k)]));
  for (const key of used) if (!bases.has(key)) problems.push(`missing in en: ${key}`);
  for (const key of Object.keys(english)) {
    const base = baseKey(key);
    if (!used.has(key) && !used.has(base) && ![...groups].some((g) => key.startsWith(`${g}.`))) problems.push(`unused: ${key}`);
    if (english[key].trim() === '') problems.push(`empty: en ${key}`);
    if (english[key].includes('\u2014')) problems.push(`em dash: en ${key}`);
  }
  // Translations
  const status = JSON.parse(fs.readFileSync(path.join(src, 'i18n/status.json'), 'utf8'));
  const plurals = new Set(Object.keys(english).filter((k) => k.endsWith('_other')).map(baseKey));
  for (const code of LANGUAGES) {
    const file = path.join(src, `i18n/locales/${code}.json`);
    if (!fs.existsSync(file)) { problems.push(`${code}: no catalog`); continue; }
    const catalog = JSON.parse(fs.readFileSync(file, 'utf8'));
    const forms = new Intl.PluralRules(code).resolvedOptions().pluralCategories;
    const wanted = new Map();
    for (const key of Object.keys(english)) {
      const base = baseKey(key);
      if (plurals.has(base) && PLURAL.test(key)) forms.forEach((f) => wanted.set(`${base}_${f}`, english[`${base}_${f}`] ?? english[`${base}_other`]));
      else wanted.set(key, english[key]);
    }
    for (const [key, source] of wanted) {
      const value = catalog[key];
      if (typeof value !== 'string' || value.trim() === '') { problems.push(`${code}: missing ${key}`); continue; }
      const mine = placeholders(value).join();
      // A plural form may leave the number out: "one run" needs no digit.
      const full = placeholders(source).join();
      // The form for one may name the thing instead of counting it: "Shop order is off" beside "3 tests are off".
      const known = placeholders(`${english[`${baseKey(key)}_other`] ?? source} ${english[`${baseKey(key)}_one`] ?? ''}`);
      if (PLURAL.test(key) && plurals.has(baseKey(key)) ? placeholders(value).some((p) => !known.includes(p) && p !== 'count') : mine !== full) problems.push(`${code}: placeholders of ${key} are [${mine}], English has [${full}]`);
      if (codeWords(value).join('|') !== codeWords(source).join('|') || value.split('`').length % 2 === 0) problems.push(`${code}: words between backticks of ${key} are [${codeWords(value).join('|')}], English has [${codeWords(source).join('|')}]`);
      if (value.includes('\u2014')) problems.push(`${code}: em dash in ${key}`);
    }
    for (const key of Object.keys(catalog)) if (!wanted.has(key)) problems.push(`${code}: extra ${key}`);
    const entry = status[code];
    if (!entry || typeof entry.reviewed !== 'boolean') problems.push(`${code}: no review status`);
    else {
      for (const key of Object.keys(english)) if (entry.sources[key] !== sourceHash(english[key])) problems.push(`${code}: English changed after translation: ${key}`);
      if (entry.reviewed && !entry.reviewer) problems.push(`${code}: reviewed without a reviewer`);
    }
  }
  return { problems, used, groups, english };
}

if (process.argv[1] === import.meta.filename) {
  const { problems, used, groups, english } = check();
  if (process.argv.includes('--used')) { console.log([...used].sort().join('\n')); process.exit(0); }
  if (process.argv.includes('--groups')) { console.log([...groups].sort().join('\n')); process.exit(0); }
  if (problems.length > 0) {
    console.error(problems.slice(0, 200).join('\n'));
    console.error(`${problems.length} problems.`);
    process.exit(1);
  }
  console.log(`${Object.keys(english).length} English texts, ${LANGUAGES.length} translations, no problems.`);
}
