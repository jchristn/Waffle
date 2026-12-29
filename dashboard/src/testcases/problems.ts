import { argsOf, cardsOf, isJudged, kindOf, limitField, phraseField, wordsOf, type CheckKind } from './catalog.ts';
import { checkerById } from './checkers.ts';
import { fromDraft, hasSessions, noFileMayChange, sharesTools, talksOf, toolNames, viewOf, type CheckValue, type Draft, type DraftAction, type DraftCheck, type DraftItem, type DraftReview, type DraftTools, type FieldValue, type PairRow, type TextRow } from './draft.ts';
import { CHECK_FIELDS, CHECK_FIELD_NAMES, LIMITS, REVIEW_NUMBERS, REVIEW_WORDS, STANDARD_TOOLS, type CheckFieldInfo, type CheckFieldName, type ReviewNumber } from './fields.ts';
import { isNumberText, readGrid, type ValueNode } from './jsonValue.ts';
import { schemaProblems, type SchemaDraft } from './schema.ts';
import { isValueName, namesIn, textsIn } from './values.ts';
import { parseNumber } from '../utils/validate.ts';

export const SECTIONS = ['basics', 'conversation', 'values', 'tools', 'answer', 'scoring'] as const;
export type SectionName = (typeof SECTIONS)[number];
/** Something to correct, at the place of the test definition that the server would name. */
export interface Problem { path: string; key: string; params?: Record<string, string | number>; /** Does not stop anybody from saving. */ warning?: boolean }

/** The part of the editor that holds a place of the definition. */
export function sectionOf(path: string): SectionName {
  const place = path.replace(/^sessions\[\d+\]\.?/, '');
  if (/^(reference$|turns\[\d+\]\.reference|referenceToolCalls)/.test(place)) return 'answer';
  const head = /^\w*/.exec(place)![0];
  if (path !== '' && head === '') return 'conversation';
  return ({ system: 'conversation', prompt: 'conversation', paraphrases: 'conversation', turns: 'conversation', parameters: 'values', tools: 'tools', toolIterations: 'tools', graders: 'scoring' } as Record<string, SectionName>)[head] ?? 'basics';
}
/** Whether the conversation is stored as a list of turns. */
export const hasTurns = (d: Draft): boolean => d.asTurns || d.turns.length > 1 || hasSessions(d);
export const turnPath = (d: Draft, index: number, field: 'user' | 'reference' | 'tag' | 'referenceToolCalls'): string => (hasTurns(d) ? `turns[${index}].${field}` : field === 'user' ? 'prompt' : field);
/** Where the texts of a conversation stand in the definition. Empty for a test with one. */
export const sessionPath = (d: Draft, session: number): string => (hasSessions(d) ? `sessions[${session}].` : '');

const blank = (text: string) => text.trim() === '';

/** A typed number against its limits. Empty is fine unless it is needed. */
export function numberProblem(text: string, info: Pick<CheckFieldInfo, 'min' | 'max'>, whole: boolean, required = false): Omit<Problem, 'path'> | null {
  if (blank(text)) return required ? { key: 'validation.required' } : null;
  const n = parseNumber(text);
  if (n === null) return { key: 'validation.number' };
  if (whole && !Number.isInteger(n)) return { key: 'validation.integer' };
  if (info.min !== undefined && info.max !== undefined && (n < info.min || n > info.max)) return { key: 'validation.range', params: { min: info.min, max: info.max } };
  return null;
}

/** Fields that a kind of check cannot do without. */
const NEEDED: Readonly<Record<string, readonly CheckFieldName[]>> = { answerIs: ['expected'], numberIs: ['expectedNumber'], wholeText: ['expectedText'], rubric: ['criterion'], custom: ['checker'], wordsRange: ['min', 'max'], startsWith: ['value'], endsWith: ['value'], regexMust: ['pattern'], regexMustNot: ['pattern'], linesMatch: ['pattern'], phrase: ['phrase'], notPhrase: ['mustNotPhrase'] };
/** Rules whose number has a meaning when it is left out. */
const OPTIONAL_NUMBER = ['includesNumber', 'headingsExact', 'noRuleOfThree', 'maxStockPhrases'];

class Finder {
  readonly found: Problem[] = [];
  add(path: string, key: string, params?: Problem['params']) { this.found.push({ path, key, params }); }
  text(path: string, value: string, length: number, required = false) {
    if (required && blank(value)) this.add(path, 'validation.required');
    else if (value.length > length) this.add(path, 'validation.maxLength', { limit: length, count: length });
  }
  number(path: string, value: string, info: Pick<CheckFieldInfo, 'min' | 'max'>, whole: boolean, required = false) {
    const problem = numberProblem(value, info, whole, required);
    if (problem) this.found.push({ path, ...problem });
  }
  rows(path: string, list: readonly TextRow[], length: number = LIMITS.line) {
    list.forEach((x, i) => this.text(`${path}[${i}]`, x.text, length, true));
    this.size(path, list.length);
  }
  size(path: string, count: number) { if (count > LIMITS.entries) this.add(path, 'testProblem.tooMany', { count: LIMITS.entries }); }
  /** Names of a map must be there and differ. */
  names(path: string, list: readonly PairRow[], length: number) {
    list.forEach((x, i) => {
      if (blank(x.name)) this.add(`${path}[${i}].name`, 'validation.required');
      else if (list.findIndex((y) => y.name === x.name) < i) this.add(`${path}[${i}].name`, 'testProblem.twice');
      this.text(`${path}[${i}].text`, x.text, length);
    });
    this.size(path, list.length);
  }
  schema(path: string, schema: SchemaDraft) {
    if (!schema.node || !schema.changed) return;
    for (const p of schemaProblems(schema.node)) this.add(`${path}#${p.path}`, { required: 'validation.required', duplicate: 'testProblem.twice', number: 'validation.number', order: 'testProblem.order', choices: 'testProblem.choices' }[p.code]);
  }
}

/** Problems of data that is still being written: names that stand twice and numbers that are none. */
export function valueNodeProblems(path: string, node: ValueNode): Problem[] { const f = new Finder(); values(f, path, node); return f.found; }

function values(f: Finder, path: string, node: ValueNode) {
  if (node.kind === 'number' && !isNumberText(node.text)) f.add(`${path}#${node.key}`, 'testProblem.numberOrValue');
  if (node.kind === 'group') node.children.forEach((c, i) => {
    if (blank(c.name)) f.add(`${path}#${c.key}.name`, 'validation.required');
    else if (node.children.findIndex((x) => x.name === c.name) < i) f.add(`${path}#${c.key}.name`, 'testProblem.twice');
  });
  node.children.forEach((c) => values(f, path, c));
}

/** A pattern that the browser cannot read is refused too, unless a changing value stands in it. */
function pattern(f: Finder, path: string, text: string) {
  if (blank(text) || namesIn(text).length > 0) return;
  // The server knows inline options that browsers do not, such as `(?i)`.
  try { new RegExp(text.replace(/^\(\?[a-z]+\)/, '')); } catch { f.add(path, 'testProblem.pattern'); }
}

function item(f: Finder, path: string, x: DraftItem, all: readonly DraftItem[], index: number, places: boolean) {
  f.text(`${path}.id`, x.id, LIMITS.name, true);
  if (!blank(x.id) && all.findIndex((y) => y.id === x.id) < index) f.add(`${path}.id`, 'testProblem.twice');
  if (x.keywords.length === 0) f.add(`${path}.keywords`, 'testProblem.oneEntry');
  f.rows(`${path}.keywords`, x.keywords);
  if (!places) return;
  f.rows(`${path}.placeKeywords`, x.placeKeywords);
  x.locations.forEach((l, i) => {
    const at = `${path}.locations[${i}]`, limits = { min: 1, max: LIMITS.lineNumber };
    f.text(`${at}.file`, l.file, LIMITS.line, true);
    f.number(`${at}.startLine`, l.startLine, limits, true, true);
    f.number(`${at}.endLine`, l.endLine, limits, true);
    if (!blank(l.startLine) && !blank(l.endLine) && Number(l.endLine) < Number(l.startLine)) f.add(`${at}.endLine`, 'testProblem.order');
  });
}

function review(f: Finder, path: string, r: DraftReview) {
  if (r.scores?.length === 0) f.add(`${path}.scores`, 'testProblem.oneEntry');
  for (const n of Object.keys(REVIEW_NUMBERS) as ReviewNumber[]) f.number(`${path}.${n}`, r[n], REVIEW_NUMBERS[n], true);
  for (const w of REVIEW_WORDS) { const list = r[w]; if (list) { if (list.length === 0 && w !== 'nonBlockingWords') f.add(`${path}.${w}`, 'testProblem.oneEntry'); f.rows(`${path}.${w}`, list); } }
  f.text(`${path}.verdictTag`, r.verdictTag, LIMITS.name);
}

function field(f: Finder, path: string, name: CheckFieldName, value: CheckValue, places: boolean) {
  const info: CheckFieldInfo = CHECK_FIELDS[name], at = `${path}.${name}`;
  if (info.shape === 'number' || info.shape === 'whole') f.number(at, value as string, info, info.shape === 'whole');
  else if (info.shape === 'texts') f.rows(at, value as TextRow[], info.length);
  else if (info.shape === 'pairs') f.names(at, value as PairRow[], info.length!);
  else if (info.shape === 'items') (value as DraftItem[]).forEach((x, i, all) => item(f, `${at}[${i}]`, x, all, i, places));
  else if (info.shape === 'review') review(f, at, value as DraftReview);
  else if (info.shape !== 'yesNo') f.text(at, value as string, info.length!);
}

function check(f: Finder, d: Draft, path: string, c: DraftCheck, kind: CheckKind, ids: readonly string[]) {
  f.text(`${path}.id`, c.id, LIMITS.name, true);
  if (ids.filter((x) => x === c.id).length > 1 && !blank(c.id)) f.add(`${path}.id`, 'testProblem.twice');
  for (const name of CHECK_FIELD_NAMES) if (c.fields[name] !== undefined) field(f, path, name, c.fields[name], kind.id === 'codeReview');
  const talks = talksOf(d), at = blank(c.session) ? 0 : Number(c.session);
  if (!blank(c.session)) f.number(`${path}.session`, c.session, { min: 0, max: talks.length - 1 }, true);
  if (!blank(c.turn)) f.number(`${path}.turn`, c.turn, { min: 0, max: (talks[at] ?? talks[0]!).turns.length - 1 }, true);
  const missing = (name: CheckFieldName) => { const v = c.fields[name]; return v === undefined || (typeof v === 'string' ? blank(v) : Array.isArray(v) && v.length === 0); };
  for (const name of NEEDED[kind.id] ?? []) { const real = name === 'mustNotPhrase' ? phraseField(c) : name; if (missing(real)) f.add(`${path}.${real}`, Array.isArray(c.fields[real]) ? 'testProblem.oneEntry' : 'validation.required'); }
  if (kind.grader === 'constraints') {
    const limit = limitField(c);
    if (kind.form[0] === 'number' && !OPTIONAL_NUMBER.includes(kind.id) && missing(limit)) f.add(`${path}.${limit}`, 'validation.required');
    if (kind.form.includes('values') && wordsOf(c).length === 0) f.add(`${path}.values`, 'testProblem.oneEntry');
    if (kind.form.includes('pattern')) pattern(f, `${path}.pattern`, String(c.fields.pattern ?? ''));
    if (kind.id === 'wordsRange' && Number(c.fields.max) < Number(c.fields.min)) f.add(`${path}.max`, 'testProblem.order');
  }
  if (kind.id === 'confidence' && c.fields.answerable !== false && missing('expected')) f.add(`${path}.expected`, 'testProblem.oneEntry');
  if (kind.id === 'files' && !noFileMayChange(c) && kind.form.every(missing)) f.add(`${path}.expectedChanged`, 'testProblem.oneCondition');
  if (kind.id === 'findItems' && kind.form.every(missing)) f.add(`${path}.items`, 'testProblem.oneCondition');
  if (kind.id === 'csvRoundTrip') { const grid = readGrid(((c.fields.args as PairRow[] | undefined) ?? []).find((x) => x.name === 'expected')?.text ?? ''); if (!grid?.[0]?.length) f.add(`${path}.args.expected`, 'testProblem.table'); }
  const read = argsOf(c);
  for (const a of kind.id === 'csvRoundTrip' ? [] : checkerById(kind.id)?.args(read) ?? []) {
    const at = `${path}.args.${a.name}`, text = read(a.name);
    if (a.required && blank(text)) f.add(at, ['names', 'keywords', 'patterns', 'files', 'calls', 'functionTests', 'programCases', 'rows', 'lineRules'].includes(a.shape) ? 'testProblem.oneEntry' : a.shape === 'grid' ? 'testProblem.table' : 'validation.required');
    else if (a.shape === 'number') f.number(at, text, a, true);
    else if (a.shape === 'pattern') pattern(f, at, text);
  }
  if (kind.grader === 'transcript') {
    const { toolCalled, minCalls, maxCalls } = c.fields;
    // A condition with an empty value counts as not set, so the check would ask for nothing.
    for (const name of ['toolCalled', 'toolNotCalled', 'maxCalls', 'argumentsNotContain', 'callOrder', 'parallelCalls', 'finalMessageMustClaim', 'finalMessageMustNotClaim', 'finalMessageMustMention', 'finalMessageMustNotMention'] as const) if (c.fields[name] !== undefined && missing(name) && !(name === 'maxCalls' && toolCalled !== undefined)) f.add(`${path}.${name}`, Array.isArray(c.fields[name]) ? 'testProblem.oneEntry' : 'validation.required');
    if (!blank(String(minCalls ?? '')) && !blank(String(maxCalls ?? '')) && Number(maxCalls) < Number(minCalls)) f.add(`${path}.maxCalls`, 'testProblem.order');
  }
}

const SINGLE: readonly string[] = ['read', 'update', 'create'];
/** Rules about a field of a record. The others look at a whole file. */
export const FIELD_RULES: readonly string[] = ['fieldIn', 'fieldNotIn', 'fieldRange', 'fieldUnique'];

function fieldValue(f: Finder, path: string, v: FieldValue) {
  if (v.from === 'argument') { if (blank(v.name)) f.add(path, 'validation.required'); else if (!isValueName(v.name)) f.add(path, 'testProblem.valueName'); } else if (v.changed) values(f, path, v.node);
}

function action(f: Finder, at: string, x: DraftAction) {
  if (blank(x.tool)) f.add(`${at}.tool`, 'validation.required');
  f.text(`${at}.whenArgumentContains`, x.when, LIMITS.line);
  f.text(`${at}.path`, x.path, LIMITS.line, SINGLE.includes(x.kind));
  f.text(`${at}.success`, x.success, LIMITS.text);
  if (x.kind === 'read' && x.fields) f.rows(`${at}.fields`, x.fields);
  if (x.kind === 'update' || x.kind === 'create') {
    for (const part of ['set', 'append'] as const) {
      const list = x[part] ?? [];
      list.forEach((y, i) => {
        if (blank(y.name)) f.add(`${at}.${part}[${i}].name`, 'validation.required');
        else if (list.findIndex((z) => z.name === y.name) < i) f.add(`${at}.${part}[${i}].name`, 'testProblem.twice');
        fieldValue(f, `${at}.${part}[${i}].value`, y.value);
      });
      f.size(`${at}.${part}`, list.length);
    }
    if ((x.set ?? []).length + (x.append ?? []).length === 0) f.add(`${at}.set`, 'testProblem.oneField');
  }
  if (x.kind === 'create') {
    f.text(`${at}.newId`, x.newId, LIMITS.name);
    if (!blank(x.newId) && !x.path.includes('{new}')) f.add(`${at}.path`, 'testProblem.newIdInPath');
    if (blank(x.newId) && x.path.includes('{new}')) f.add(`${at}.newId`, 'validation.required');
  }
  if (x.kind !== 'check') return;
  if ((x.rules ?? []).length === 0) f.add(`${at}.rules`, 'testProblem.oneRule');
  (x.rules ?? []).forEach((y, i) => {
    const rule = `${at}.rules[${i}]`, limits = { min: -LIMITS.number, max: LIMITS.number };
    f.text(`${rule}.path`, y.path, LIMITS.line, true);
    f.text(`${rule}.message`, y.message, LIMITS.text, true);
    if (FIELD_RULES.includes(y.kind)) f.text(`${rule}.field`, y.field, LIMITS.line, true);
    if (y.kind === 'fieldIn' || y.kind === 'fieldNotIn') { if ((y.values ?? []).length === 0) f.add(`${rule}.values`, 'testProblem.oneEntry'); (y.values ?? []).forEach((v, n) => fieldValue(f, `${rule}.values[${n}]`, v.value)); }
    if (y.kind === 'textContains' || y.kind === 'textMissing') f.text(`${rule}.text`, y.text, LIMITS.text, true);
    if (y.kind !== 'fieldRange') return;
    f.number(`${rule}.min`, y.min, limits, false);
    f.number(`${rule}.max`, y.max, limits, false);
    if (blank(y.min) && blank(y.max)) f.add(`${rule}.min`, 'testProblem.oneLimit');
    else if (!blank(y.min) && !blank(y.max) && Number(y.max) < Number(y.min)) f.add(`${rule}.max`, 'testProblem.order');
  });
}

function toolset(f: Finder, at: string, tools: DraftTools) {
  const names = toolNames({ tools });
  tools.custom.forEach((x, i) => {
    const own = `${at}tools.customTools[${i}]`;
    if (blank(x.name)) f.add(`${own}.name`, 'validation.required');
    else if (!isValueName(x.name)) f.add(`${own}.name`, 'testProblem.valueName');
    else if (names.indexOf(x.name) !== names.lastIndexOf(x.name) || STANDARD_TOOLS.some((s) => s.name === x.name)) f.add(`${own}.name`, 'testProblem.twice');
    f.text(`${own}.description`, x.description, LIMITS.line, true);
    f.schema(`${own}.parametersSchemaJson`, x.schema);
  });
  f.names(`${at}tools.files`, tools.files, LIMITS.text);
  tools.scripted.forEach((x, i) => {
    const own = `${at}tools.scripted[${i}]`;
    if (blank(x.tool)) f.add(`${own}.tool`, 'validation.required');
    f.text(`${own}.result`, x.result, LIMITS.text);
    f.text(`${own}.whenArgumentContains`, x.when, LIMITS.line);
    f.number(`${own}.exitCode`, x.exitCode, { min: -LIMITS.whole, max: LIMITS.whole }, true);
  });
  f.rows(`${at}tools.failWrites`, tools.failWrites);
  tools.actions.forEach((x, i) => action(f, `${at}tools.actions[${i}]`, x));
}

/** The messages, answers and tools of one conversation. */
function talk(f: Finder, d: Draft, session: number) {
  const v = viewOf(d, session), at = sessionPath(d, session);
  f.text(`${at}system`, v.system, LIMITS.text);
  v.turns.forEach((x, i) => {
    f.text(at + turnPath(v, i, 'user'), x.user, LIMITS.text, true);
    f.text(at + turnPath(v, i, 'reference'), x.reference, LIMITS.text, x.calls.length === 0);
    f.text(at + turnPath(v, i, 'tag'), x.tag, LIMITS.name);
    x.calls.forEach((c, n) => {
      const own = `${at}${turnPath(v, i, 'referenceToolCalls')}[${n}]`;
      if (blank(c.name)) f.add(`${own}.name`, 'validation.required');
      f.number(`${own}.step`, c.step, { min: 0, max: LIMITS.calls }, true, true);
      if (c.args && c.changed) values(f, `${own}.argumentsJson`, c.args);
    });
  });
  // One set of tools for every conversation is shown with the first one.
  if (v.tools && (session === 0 || !sharesTools(d))) toolset(f, at, v.tools);
}

/** Everything that has to be corrected before the test can be saved, and what only looks wrong. */
export function problemsOf(d: Draft): Problem[] {
  const f = new Finder();
  if (d.case) f.text('name', d.case.name, LIMITS.name);
  else {
    if (blank(d.dimension)) f.add('dimension', 'validation.required');
    if (!/^[a-z]+(\.[A-Za-z0-9_-]+)+$/.test(d.subDimension) || !d.subDimension.startsWith(`${d.dimension}.`)) f.add('subDimension', d.subDimension === '' || d.subDimension === `${d.dimension}.` ? 'validation.required' : 'testProblem.subAbility');
  }
  f.text('description', d.description, LIMITS.line);
  talksOf(d).forEach((_, i) => talk(f, d, i));
  f.number('toolIterations', d.toolIterations, { min: 1, max: LIMITS.rounds }, true);
  f.rows('paraphrases', d.paraphrases, LIMITS.text);

  d.parameters.forEach((p, i) => {
    const at = `parameters[${i}]`;
    if (blank(p.name)) f.add(`${at}.name`, 'validation.required');
    else if (!isValueName(p.name)) f.add(`${at}.name`, 'testProblem.valueName');
    else if (d.parameters.findIndex((x) => x.name === p.name) < i) f.add(`${at}.name`, 'testProblem.twice');
    if (p.kind === 'list') { if (p.picks.length === 0) f.add(`${at}.pick`, 'testProblem.oneEntry'); p.picks.forEach((x, n) => f.text(`${at}.pick[${n}]`, x.text, LIMITS.line, true)); f.size(`${at}.pick`, p.picks.length); return; }
    const limits = { min: -LIMITS.whole, max: LIMITS.whole };
    f.number(`${at}.min`, p.min, limits, true, true);
    f.number(`${at}.max`, p.max, limits, true, true);
    if (!blank(p.min) && !blank(p.max) && Number(p.max) < Number(p.min)) f.add(`${at}.max`, 'testProblem.order');
  });

  if (d.graders.length === 0) f.add('graders', 'testProblem.noChecks');
  const ids = d.graders.flatMap((g) => g.checks.map((c) => c.id));
  for (const card of cardsOf(d.graders)) {
    const at = `graders[${card.graderIndex}]`, kind = kindOf(card.grader.type, card.check);
    if (card.grader.schema) f.schema(`${at}.schemaJson`, card.grader.schema);
    if (kind && card.check) check(f, d, `${at}.checks[${card.checkIndex}]`, card.check, kind, ids);
  }
  // Braces mean nothing in a written case.
  const found = d.case ? f.found : [...f.found, ...valueProblems(d)], place = (x: Problem) => SECTIONS.indexOf(sectionOf(x.path));
  // In the order of the form, so that the first problem is the first one that people see.
  return found.sort((a, b) => place(a) - place(b));
}

/** The field of a setting that the check is known to have. Null for the settings of other checks, which are rows. */
function argPlace(d: Draft, path: string, name: string): string | null {
  const at = /^graders\[(\d+)\]\.checks\[(\d+)\]\.args$/.exec(path), grader = at ? d.graders[Number(at[1])] : undefined, c = grader?.checks[Number(at![2])];
  const spec = grader && c ? checkerById(kindOf(grader.type, c)?.id ?? '') : undefined;
  return spec?.args(argsOf(c!)).some((a) => a.name === name) ? `${path}.${name}` : null;
}

/** Changing values that no text uses, and names in texts that stand for no value. */
export function valueProblems(d: Draft): Problem[] {
  const known = d.parameters.map((p) => p.name), found: Problem[] = [];
  const test = fromDraft(d) as unknown as Record<string, unknown>;
  const { parameters: _own, cases: _cases, without: _without, ...rest } = test;
  const used = new Set(textsIn(rest).flatMap(namesIn));
  d.parameters.forEach((p, i) => { if (p.name !== '' && !used.has(p.name) && known.indexOf(p.name) === i && !talksOf(d).some((s) => s.tools?.fixture)) found.push({ path: `parameters[${i}].name`, key: 'testProblem.unusedValue', params: { name: p.name }, warning: true }); });
  const walk = (value: unknown, path: string) => {
    if (typeof value === 'string') { for (const name of namesIn(value)) if (!known.includes(name)) found.push({ path, key: 'testProblem.unknownValue', params: { name } }); }
    else if (Array.isArray(value)) value.forEach((x, i) => walk(x, `${path}[${i}]`));
    else if (value !== null && typeof value === 'object') Object.entries(value).forEach(([k, x], i) => {
      const map = /(files|args|argumentsContain|argumentsNotContain|hints|\.set|\.append)$/.test(path);
      if (map) walk(k, `${path}[${i}].name`);
      walk(x, map ? argPlace(d, path, k) ?? `${path}[${i}].${/\.(set|append)$/.test(path) ? 'value' : 'text'}` : path === '' ? k : `${path}.${k}`);
    });
  };
  walk(rest, '');
  // One set of tools for every conversation is shown with the first one.
  return sharesTools(d) ? found.filter((p) => !/^sessions\[[1-9]\d*\]\.tools/.test(p.path)) : found;
}

/** Names in texts that stand for no value yet, each once. */
export const unknownValues = (d: Draft): string[] => [...new Set(valueProblems(d).filter((p) => p.key === 'testProblem.unknownValue').map((p) => String(p.params!.name)))];

/** The place of a problem from the server, with entries of maps by their position as the editor numbers them. */
export function placeOf(d: Draft, path: string): string {
  const given = path.replace(/^\$\.?/, '').replace(/^(definition|case)\.?/, ''), inTalk = /^sessions\[(\d+)\]\.?/.exec(given), session = Number(inTalk?.[1] ?? 0);
  // The places inside a conversation are the same as those of a test with one.
  const clean = inTalk ? given.slice(inTalk[0].length) : given, talkTools = viewOf(d, session).tools;
  const prefix = !inTalk ? '' : clean.startsWith('tools') && sharesTools(d) ? sessionPath(d, 0) : inTalk[0].endsWith('.') ? inTalk[0] : `${inTalk[0]}.`;
  const byName = (list: readonly { name: string }[], at: string, rest: (tail: string) => string) => {
    if (!clean.startsWith(`${at}.`)) return null;
    const tail = clean.slice(at.length + 1), index = list.findIndex((x) => tail === x.name || tail.startsWith(`${x.name}.`) || tail.startsWith(`${x.name}[`));
    return index < 0 ? null : `${at}[${index}]${rest(tail.slice(list[index]!.name.length))}`;
  };
  const inChecks = /^(graders\[(\d+)\]\.checks\[(\d+)\]\.(args|argumentsContain|argumentsNotContain))\./.exec(clean);
  const map = inChecks ? (d.graders[Number(inChecks[2])]?.checks[Number(inChecks[3])]?.fields[inChecks[4] as CheckFieldName] as PairRow[] | undefined) : undefined;
  const setting = /^(graders\[\d+\]\.checks\[\d+\]\.args)\.(\w+)/.exec(clean), own = setting ? argPlace(d, setting[1]!, setting[2]!) : null;
  if (own) return own;
  const inAction = /^(tools\.actions\[(\d+)\]\.(set|append))\./.exec(clean), named = inAction ? talkTools?.actions[Number(inAction[2])]?.[inAction[3] as 'set' | 'append'] : undefined;
  return prefix + (byName(d.parameters, 'parameters', (t) => t || '.name') ?? byName(talkTools?.files ?? [], 'tools.files', () => '.text') ?? (named && inAction ? byName(named, inAction[1]!, () => '.value') : null) ?? (map && inChecks ? byName(map, inChecks[1]!, () => '.text') : null) ?? clean);
}
/** Whether only a judge can score the test. */
export const onlyJudged = (d: Draft): boolean => d.graders.length > 0 && d.graders.every((g) => isJudged(g.type));
