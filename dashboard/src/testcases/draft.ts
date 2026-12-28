import { CHECK_FIELD_NAMES, CHECK_FIELDS, REVIEW_NUMBERS, REVIEW_WORDS, type CheckFieldName, type ReviewNumber } from './fields.ts';
import { readValue, writeValue, type ValueNode } from './jsonValue.ts';
import { newKey, numberText, type Keyed } from './keys.ts';
import { isValueName, renameValue } from './values.ts';
import { readSchema, writeSchema, type SchemaDraft } from './schema.ts';
import type { TestCheck, TestDefinition, TestGrader, TestItem, TestReview } from '../api/types.ts';

/** One entry of a list of texts. */
export interface TextRow extends Keyed { text: string }
/** A name with a text, such as a file with its content. */
export interface PairRow extends Keyed { name: string; text: string }

export interface DraftTurn extends Keyed { user: string; reference: string; tag: string; hints: PairRow[] | null }
export interface DraftParameter extends Keyed { name: string; /** The name that the texts use while another one is typed. */ used?: string; kind: 'list' | 'range'; picks: TextRow[]; min: string; max: string }
export interface DraftTool extends Keyed { name: string; description: string; destructive: boolean; schema: SchemaDraft }
export interface DraftResult extends Keyed { tool: string; when: string; result: string; isError: boolean; exitCode: string }
export interface DraftCall extends Keyed { name: string; step: string; args: ValueNode | null; source: string; changed: boolean }
export interface DraftTools { standard: string[]; custom: DraftTool[]; fixture: string; files: PairRow[]; scripted: DraftResult[]; failWrites: TextRow[] }
export interface DraftLocation extends Keyed { file: string; startLine: string; endLine: string }
export interface DraftItem extends Keyed { id: string; /** What it is, in words for people. */ description: string; keywords: TextRow[]; placeKeywords: TextRow[]; locations: DraftLocation[] }
export type DraftReview = { format: string; scores: string[] | null; verdictTag: string } & Record<ReviewNumber, string> & Record<(typeof REVIEW_WORDS)[number], TextRow[] | null>;
export type CheckValue = string | boolean | TextRow[] | PairRow[] | DraftItem[] | DraftReview;
export interface DraftCheck extends Keyed { id: string; required: boolean; session: string; /** Empty means the last turn. */ turn: string; group: string; fields: Partial<Record<CheckFieldName, CheckValue>> }
export interface DraftGrader extends Keyed { type: string; schema: SchemaDraft | null; allowFence: boolean; checks: DraftCheck[] }

/** A test as the editor holds it. Numbers are texts while they are typed, and every row has a key that stays. */
export interface Draft {
  id: string; dimension: string; subDimension: string; kind: string; requires: string[]; description: string;
  system: string; paraphrases: TextRow[]; turns: DraftTurn[];
  /** The conversation was written as a list of turns, although it has only one. */
  asTurns: boolean;
  parameters: DraftParameter[]; tools: DraftTools | null; calls: DraftCall[]; graders: DraftGrader[]; hints: PairRow[];
}

export const row = (text = ''): TextRow => ({ key: newKey(), text });
export const pair = (name = '', text = ''): PairRow => ({ key: newKey(), name, text });
const rows = (list: readonly string[] | null | undefined): TextRow[] => (list ?? []).map(row);
const pairs = (map: Readonly<Record<string, string>> | null | undefined): PairRow[] => Object.entries(map ?? {}).map(([k, v]) => pair(k, v));
const texts = (list: readonly TextRow[]): string[] => list.map((x) => x.text);
const mapOf = (list: readonly PairRow[]): Record<string, string> => Object.fromEntries(list.filter((x) => x.name !== '').map((x) => [x.name, x.text]));
const some = <T>(list: T[]): T[] | null => (list.length > 0 ? list : null);
const someMap = (list: readonly PairRow[]): Record<string, string> | null => (list.length > 0 ? mapOf(list) : null);
const textOr = (text: string): string | null => (text === '' ? null : text);
const numberOr = (text: string): number | null => (text.trim() !== '' && Number.isFinite(Number(text)) ? Number(text) : null);

export const newTurn = (): DraftTurn => ({ key: newKey(), user: '', reference: '', tag: '', hints: null });
export const newItem = (): DraftItem => ({ key: newKey(), id: '', description: '', keywords: [row()], placeKeywords: [], locations: [] });
export const newLocation = (): DraftLocation => ({ key: newKey(), file: '', startLine: '', endLine: '' });
export const newTools = (): DraftTools => ({ standard: [], custom: [], fixture: '', files: [], scripted: [], failWrites: [] });
export const newParameter = (): DraftParameter => ({ key: newKey(), name: '', kind: 'list', picks: [row(), row()], min: '', max: '' });
export const newCall = (name = '', step = '0'): DraftCall => ({ key: newKey(), name, step, args: { key: newKey(), name: '', kind: 'group', text: '', children: [] }, source: '{}', changed: true });
export const newReview = (): DraftReview => ({ format: '', scores: null, verdictTag: '', lineTolerance: '', maxLineSpan: '', maxFalsePositives: '', maxUnrelated: '', approveWords: null, rejectWords: null, nonBlockingWords: null });
export function newDraft(): Draft {
  return { id: '', dimension: '', subDimension: '', kind: 'standard', requires: [], description: '', system: '', paraphrases: [], turns: [newTurn()], asTurns: false, parameters: [], tools: null, calls: [], graders: [], hints: [] };
}

function toItem(item: TestItem): DraftItem {
  return { key: newKey(), id: item.id, description: item.description ?? '', keywords: rows(item.keywords), placeKeywords: rows(item.placeKeywords), locations: (item.locations ?? []).map((l) => ({ key: newKey(), file: l.file, startLine: numberText(l.startLine), endLine: numberText(l.endLine) })) };
}
function fromItem(item: DraftItem): TestItem {
  return { id: item.id, keywords: texts(item.keywords), placeKeywords: some(texts(item.placeKeywords)), locations: some(item.locations.map((l) => ({ file: l.file, startLine: numberOr(l.startLine) ?? 0, endLine: numberOr(l.endLine) }))), description: textOr(item.description) };
}
function toReview(review: TestReview): DraftReview {
  const words = (list: readonly string[] | null | undefined) => (list ? rows(list) : null);
  return {
    format: review.format ?? '', scores: review.scores ? [...review.scores] : null, verdictTag: review.verdictTag ?? '', approveWords: words(review.approveWords), rejectWords: words(review.rejectWords), nonBlockingWords: words(review.nonBlockingWords),
    lineTolerance: numberText(review.lineTolerance), maxLineSpan: numberText(review.maxLineSpan), maxFalsePositives: numberText(review.maxFalsePositives), maxUnrelated: numberText(review.maxUnrelated),
  };
}
function fromReview(review: DraftReview): TestReview {
  return {
    format: textOr(review.format), scores: review.scores, verdictTag: textOr(review.verdictTag),
    ...Object.fromEntries(REVIEW_WORDS.map((w) => [w, review[w] ? texts(review[w]) : null])), ...Object.fromEntries(Object.keys(REVIEW_NUMBERS).map((n) => [n, numberOr(review[n as ReviewNumber])])),
  } as unknown as TestReview;
}

function toValue(name: CheckFieldName, value: unknown): CheckValue {
  switch (CHECK_FIELDS[name].shape) {
    case 'number': case 'whole': return numberText(value as number);
    case 'texts': return rows(value as string[]);
    case 'pairs': return pairs(value as Record<string, string>);
    case 'items': return (value as TestItem[]).map(toItem);
    case 'review': return toReview(value as TestReview);
    default: return value as string | boolean;
  }
}
/** The stored form of a field. Null leaves it out. */
function fromValue(name: CheckFieldName, value: CheckValue): unknown {
  switch (CHECK_FIELDS[name].shape) {
    case 'number': case 'whole': return numberOr(value as string);
    case 'texts': return texts(value as TextRow[]);
    case 'pairs': return mapOf(value as PairRow[]);
    case 'items': return (value as DraftItem[]).map(fromItem);
    case 'review': return fromReview(value as DraftReview);
    case 'yesNo': return value;
    default: return textOr(value as string);
  }
}

export function toCheck(check: TestCheck): DraftCheck {
  const source = check as unknown as Record<string, unknown>;
  const fields: DraftCheck['fields'] = {};
  for (const name of CHECK_FIELD_NAMES) if (source[name] !== null && source[name] !== undefined) fields[name] = toValue(name, source[name]);
  return { key: newKey(), id: check.id, required: check.required ?? true, session: check.session ? numberText(check.session) : '', turn: numberText(check.turn), group: check.group ?? '', fields };
}
export function fromCheck(check: DraftCheck): TestCheck {
  const fields = Object.fromEntries(CHECK_FIELD_NAMES.map((name) => [name, check.fields[name] === undefined ? null : fromValue(name, check.fields[name])]));
  return { ...fields, id: check.id, required: check.required, session: numberOr(check.session) ?? 0, turn: numberOr(check.turn), group: textOr(check.group) } as unknown as TestCheck;
}
const toGrader = (g: TestGrader): DraftGrader => ({ key: newKey(), type: g.type, schema: g.type === 'jsonSchema' || g.schemaJson ? readSchema(g.schemaJson) : null, allowFence: g.allowFence ?? false, checks: (g.checks ?? []).map(toCheck) });
const fromGrader = (g: DraftGrader): TestGrader => ({ type: g.type, schemaJson: g.schema ? textOr(writeSchema(g.schema)) : null, allowFence: g.allowFence, checks: g.checks.map(fromCheck) });

export function toDraft(test: TestDefinition): Draft {
  const asTurns = (test.turns?.length ?? 0) > 0;
  const range = (p: { min?: number | null; max?: number | null }) => p.min !== null && p.min !== undefined || p.max !== null && p.max !== undefined;
  return {
    id: test.id ?? '', dimension: test.dimension, subDimension: test.subDimension, kind: test.kind, requires: [...(test.requires ?? [])], description: test.description ?? '', system: test.system ?? '', paraphrases: rows(test.paraphrases), asTurns,
    turns: asTurns ? test.turns!.map((x) => ({ key: newKey(), user: x.user, reference: x.reference ?? '', tag: x.tag ?? '', hints: x.hints ? pairs(x.hints) : null })) : [{ ...newTurn(), user: test.prompt ?? '', reference: test.reference ?? '' }],
    parameters: Object.entries(test.parameters ?? {}).map(([name, p]) => ({ key: newKey(), name, kind: !p.pick && range(p) ? 'range' : 'list', picks: rows(p.pick), min: numberText(p.min), max: numberText(p.max) })),
    tools: test.tools && {
      standard: [...(test.tools.tools ?? [])], fixture: test.tools.fixture ?? '', files: pairs(test.tools.files), failWrites: rows(test.tools.failWrites),
      custom: (test.tools.customTools ?? []).map((c) => ({ key: newKey(), name: c.name, description: c.description ?? '', destructive: c.destructive ?? false, schema: readSchema(c.parametersSchemaJson) })),
      scripted: (test.tools.scripted ?? []).map((s) => ({ key: newKey(), tool: s.tool, when: s.whenArgumentContains ?? '', result: s.result, isError: s.isError ?? false, exitCode: numberText(s.exitCode) })),
    },
    calls: (test.referenceToolCalls ?? []).map((c) => ({ key: newKey(), name: c.name, step: numberText(c.step ?? 0), args: readValue(c.argumentsJson ?? '{}'), source: c.argumentsJson ?? '{}', changed: false })),
    graders: (test.graders ?? []).map(toGrader), hints: pairs(test.hints),
  };
}

/** The test as the server takes it. Rows without a name are left out: a problem stands at them until then. */
export function fromDraft(d: Draft): TestDefinition {
  const many = d.asTurns || d.turns.length > 1, first = d.turns[0] ?? newTurn(), tools = d.tools;
  return {
    id: textOr(d.id), dimension: d.dimension, subDimension: d.subDimension, kind: d.kind, requires: d.requires, description: textOr(d.description), system: textOr(d.system),
    prompt: many ? null : first.user, reference: many ? null : textOr(first.reference), paraphrases: some(texts(d.paraphrases)),
    turns: many ? d.turns.map((x) => ({ user: x.user, tag: textOr(x.tag), reference: textOr(x.reference), hints: x.hints ? mapOf(x.hints) : null })) : null,
    parameters: d.parameters.length === 0 ? null : Object.fromEntries(d.parameters.filter((p) => p.name !== '').map((p) => [p.name, p.kind === 'list' ? { pick: texts(p.picks), min: null, max: null } : { pick: null, min: numberOr(p.min), max: numberOr(p.max) }])),
    tools: tools && {
      tools: some([...tools.standard]), fixture: textOr(tools.fixture), files: someMap(tools.files), failWrites: some(texts(tools.failWrites)),
      customTools: some(tools.custom.map((c) => ({ name: c.name, description: c.description, parametersSchemaJson: textOr(writeSchema(c.schema)), destructive: c.destructive }))),
      scripted: some(tools.scripted.map((s) => ({ tool: s.tool, whenArgumentContains: textOr(s.when), result: s.result, isError: s.isError, exitCode: numberOr(s.exitCode) }))),
    },
    referenceToolCalls: some(d.calls.map((c) => ({ name: c.name, argumentsJson: c.changed && c.args ? writeValue(c.args) : c.source, step: numberOr(c.step) ?? 0 }))),
    graders: some(d.graders.map(fromGrader)), hints: someMap(d.hints),
  };
}

/** Names of every tool that the test offers. */
export const toolNames = (d: Draft): string[] => (d.tools ? [...d.tools.standard, ...d.tools.custom.map((c) => c.name).filter((n) => n !== '')] : []);

/** The checks after turns changed their places. `to` gives the new place of a turn, or null for one that is gone. */
function followTurns(graders: readonly DraftGrader[], to: (turn: number) => number | null): DraftGrader[] {
  return graders.map((g) => ({ ...g, checks: g.checks.map((c) => { const now = numberOr(c.turn); return now === null ? c : { ...c, turn: numberText(to(now)) }; }) }));
}
/** Removes a turn. A check that read it reads the last one. */
export function removeTurn(d: Draft, index: number): Draft {
  if (d.turns.length < 2) return d;
  return { ...d, turns: d.turns.filter((_, i) => i !== index), graders: followTurns(d.graders, (n) => (n === index ? null : n > index ? n - 1 : n)) };
}
export function moveTurn(d: Draft, from: number, to: number): Draft {
  const order = d.turns.map((_, i) => i);
  if (!(from in order) || !(to in order)) return d;
  order.splice(to, 0, ...order.splice(from, 1));
  return { ...d, turns: order.map((i) => d.turns[i]!), graders: followTurns(d.graders, (n) => { const at = order.indexOf(n); return at < 0 ? n : at; }) };
}

/** Another name for a changing value, also in every text that uses it. Texts follow only a name that can be used. */
export function nameParameter(d: Draft, key: string, name: string): Draft {
  const p = d.parameters.find((x) => x.key === key);
  if (!p) return d;
  const old = p.used ?? p.name, ready = isValueName(name) && !d.parameters.some((x) => x.key !== key && x.name === name);
  const next = ready && isValueName(old) && old !== name ? renameValue(d, old, name) : d;
  return { ...next, parameters: next.parameters.map((x) => (x.key === key ? { ...x, name, used: ready ? undefined : old } : x)) };
}
/** Adds a changing value. Without a name it gets a free one. */
export function addParameter(d: Draft, name?: string): { draft: Draft; name: string } {
  let free = name ?? 'value';
  for (let n = 2; name === undefined && d.parameters.some((x) => x.name === free); n += 1) free = `value${n}`;
  return { draft: { ...d, parameters: [...d.parameters, { ...newParameter(), name: free }] }, name: free };
}
