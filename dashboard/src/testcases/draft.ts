import { CHECK_FIELD_NAMES, CHECK_FIELDS, REVIEW_NUMBERS, REVIEW_WORDS, type CheckFieldName, type ReviewNumber } from './fields.ts';
import { readValue, toNode, writeValue, type ValueNode } from './jsonValue.ts';
import { newKey, numberText, type Keyed } from './keys.ts';
import { isValueName, renameValue } from './values.ts';
import { readSchema, writeSchema, type SchemaDraft } from './schema.ts';
import type { TestBranch, TestCaseDefinition, TestCheck, TestDefinition, TestGrader, TestItem, TestReview, TestSession, TestToolAction, TestToolCall, TestToolRule, TestTools, TestTurn } from '../api/types.ts';

/** One entry of a list of texts. */
export interface TextRow extends Keyed { text: string }
/** A name with a text, such as a file with its content. */
export interface PairRow extends Keyed { name: string; text: string }

export interface DraftTurn extends Keyed { user: string; reference: string; tag: string; hints: PairRow[] | null; /** Tool calls before the answer. */ calls: DraftCall[]; /** A fixed reply, so that the model is not asked. Null asks it. */ given: string | null; /** Other messages, which depend on what the model did before. */ branches: DraftBranch[] | null }
/** A message in place of the usual one. Null conditions are not set. */
export interface DraftBranch extends Keyed { id: string; called: TextRow[] | null; rules: DraftRule[] | null; said: TextRow[] | null; user: string; tag: string; reference: string; hints: PairRow[] | null; calls: DraftCall[] }
export interface DraftParameter extends Keyed { name: string; /** The name that the texts use while another one is typed. */ used?: string; kind: 'list' | 'range'; picks: TextRow[]; min: string; max: string }
export interface DraftTool extends Keyed { name: string; description: string; destructive: boolean; schema: SchemaDraft }
export interface DraftResult extends Keyed { tool: string; when: string; result: string; isError: boolean; exitCode: string; /** How many calls get it. Empty for one, or for all when it is the last. */ times: string; /** The tool also does its work. */ acts: boolean }
export interface DraftCall extends Keyed { name: string; step: string; args: ValueNode | null; source: string; changed: boolean }
/** A field of a record with the value that it gets. */
export interface DraftField extends Keyed { name: string; value: FieldValue }
/** A value of a field: what the model handed over, or a fixed one. */
export type FieldValue = { from: 'argument'; name: string } | { from: 'fixed'; node: ValueNode; source: string; changed: boolean };
export interface DraftRule extends Keyed { kind: string; path: string; field: string; values: { key: string; value: FieldValue }[] | null; min: string; max: string; text: string; message: string }
/** What a tool does with the simulated files. */
export interface DraftAction extends Keyed { tool: string; kind: string; when: string; /** Name of a value that the call must lack. */ missing: string; path: string; /** What a search compares. Null reads one record. */ where: DraftField[] | null; fields: TextRow[] | null; set: DraftField[] | null; append: DraftField[] | null; newId: string; rules: DraftRule[] | null; success: string }
export interface DraftTools { standard: string[]; custom: DraftTool[]; fixture: string; files: PairRow[]; scripted: DraftResult[]; failWrites: TextRow[]; actions: DraftAction[] }
/** One conversation. A test with several has a list of them, and they do not see each other. */
export interface DraftTalk { system: string; turns: DraftTurn[]; /** The conversation was written as a list of turns, although it has only one. */ asTurns: boolean; tools: DraftTools | null; /** Files that it takes over from the conversation before. */ carried: TextRow[] | null }
export interface DraftSession extends Keyed, DraftTalk {}
/** What only a written case has. */
export interface DraftCase { id: string | null; name: string; enabled: boolean; replaces: string | null; /** Kind and needs of the test, which count when the case has none of its own. */ testKind: string; testRequires: string[]; ownRequires: boolean; kept: Pick<TestCaseDefinition, 'testsAnswerLine' | 'parameters' | 'curveParameter' | 'gridParameters'> }
export interface DraftLocation extends Keyed { file: string; startLine: string; endLine: string }
export interface DraftItem extends Keyed { id: string; /** What it is, in words for people. */ description: string; keywords: TextRow[]; placeKeywords: TextRow[]; locations: DraftLocation[] }
export type DraftReview = { format: string; scores: string[] | null; verdictTag: string } & Record<ReviewNumber, string> & Record<(typeof REVIEW_WORDS)[number], TextRow[] | null>;
export type CheckValue = string | boolean | TextRow[] | PairRow[] | DraftItem[] | DraftReview;
export interface DraftCheck extends Keyed { id: string; required: boolean; session: string; /** Empty means the last turn. */ turn: string; group: string; fields: Partial<Record<CheckFieldName, CheckValue>> }
export interface DraftGrader extends Keyed { type: string; schema: SchemaDraft | null; allowFence: boolean; checks: DraftCheck[] }

/** A test as the editor holds it. Numbers are texts while they are typed, and every row has a key that stays. */
export interface Draft extends DraftTalk {
  id: string; dimension: string; subDimension: string; kind: string; requires: string[]; description: string;
  paraphrases: TextRow[];
  /** The conversations after the first one, which is the one of the test itself. */
  others: DraftSession[];
  /** The conversations were written as a list, although there is only one. */
  asSessions: boolean;
  /** Calls beside a list of messages. Nothing uses them, and they stay in the file. */
  unusedCalls: DraftCall[];
  parameters: DraftParameter[]; graders: DraftGrader[]; hints: PairRow[];
  /** Most rounds of tool calls. Empty for the setting of the run. */
  toolIterations: string;
  /** What the form of a test does not show, because other places change it. */
  kept: Pick<TestDefinition, 'enabled' | 'casesOnly' | 'cases' | 'without'>;
  /** Set for a written case. Its texts are what they are, so that braces mean nothing. */
  case: DraftCase | null;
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

export const newTurn = (): DraftTurn => ({ key: newKey(), user: '', reference: '', tag: '', hints: null, calls: [], given: null, branches: null });
export const newBranch = (id = ''): DraftBranch => ({ key: newKey(), id, called: null, rules: null, said: [row()], user: '', tag: '', reference: '', hints: null, calls: [] });
export const newResult = (): DraftResult => ({ key: newKey(), tool: '', when: '', result: '', isError: false, exitCode: '', times: '', acts: false });
export const newItem = (): DraftItem => ({ key: newKey(), id: '', description: '', keywords: [row()], placeKeywords: [], locations: [] });
export const newLocation = (): DraftLocation => ({ key: newKey(), file: '', startLine: '', endLine: '' });
export const newTools = (): DraftTools => ({ standard: [], custom: [], fixture: '', files: [], scripted: [], failWrites: [], actions: [] });
export const newParameter = (): DraftParameter => ({ key: newKey(), name: '', kind: 'list', picks: [row(), row()], min: '', max: '' });
export const newCall = (name = '', step = '0'): DraftCall => ({ key: newKey(), name, step, args: { key: newKey(), name: '', kind: 'group', text: '', children: [] }, source: '{}', changed: true });
export const newRule = (): DraftRule => ({ key: newKey(), kind: 'fileExists', path: '', field: '', values: null, min: '', max: '', text: '', message: '' });
export const newAction = (tool = '', kind = 'read'): DraftAction => ({ key: newKey(), tool, kind, when: '', missing: '', path: '', where: null, fields: null, set: kind === 'update' || kind === 'create' ? [newField()] : null, append: null, newId: '', rules: kind === 'check' ? [newRule()] : null, success: '' });
export const newField = (): DraftField => ({ key: newKey(), name: '', value: fixedValue() });
export const fixedValue = (text = ''): FieldValue => ({ from: 'fixed', node: toNode(text), source: JSON.stringify(text), changed: true });
export const newReview = (): DraftReview => ({ format: '', scores: null, verdictTag: '', lineTolerance: '', maxLineSpan: '', maxFalsePositives: '', maxUnrelated: '', approveWords: null, rejectWords: null, nonBlockingWords: null });
const NOTHING_KEPT: Draft['kept'] = { enabled: null, casesOnly: null, cases: null, without: null };
export function newDraft(): Draft {
  return { id: '', dimension: '', subDimension: '', kind: 'standard', requires: [], description: '', system: '', paraphrases: [], turns: [newTurn()], asTurns: false, others: [], asSessions: false, unusedCalls: [], parameters: [], tools: null, carried: null, graders: [], hints: [], toolIterations: '', kept: NOTHING_KEPT, case: null };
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
/** Whether a check of files forbids every change: its list of allowed files is there and has no entry. */
export const noFileMayChange = (check: DraftCheck): boolean => Array.isArray(check.fields.allowedPaths) && check.fields.allowedPaths.length === 0;
export const toGrader = (g: TestGrader): DraftGrader => ({ key: newKey(), type: g.type, schema: g.type === 'jsonSchema' || g.schemaJson ? readSchema(g.schemaJson) : null, allowFence: g.allowFence ?? false, checks: (g.checks ?? []).map(toCheck) });
export const fromGrader = (g: DraftGrader): TestGrader => ({ type: g.type, schemaJson: g.schema ? textOr(writeSchema(g.schema)) : null, allowFence: g.allowFence, checks: g.checks.map(fromCheck) });

const toCall = (c: TestToolCall): DraftCall => ({ key: newKey(), name: c.name, step: numberText(c.step ?? 0), args: readValue(c.argumentsJson ?? '{}'), source: c.argumentsJson ?? '{}', changed: false });
const fromCall = (c: DraftCall): TestToolCall => ({ name: c.name, argumentsJson: c.changed && c.args ? writeValue(c.args) : c.source, step: numberOr(c.step) ?? 0 });

const ARGUMENT = /^\{([A-Za-z0-9_]+)\}$/;
/** A stored value of a field: one `{name}` copies what the model handed over, everything else is JSON. */
export function toFieldValue(text: string): FieldValue {
  const name = ARGUMENT.exec(text)?.[1];
  if (name !== undefined) return { from: 'argument', name };
  // A damaged value is shown as a text and stays as it is until somebody changes it.
  return { from: 'fixed', node: readValue(text) ?? toNode(text), source: text, changed: false };
}
export const fromFieldValue = (v: FieldValue): string => (v.from === 'argument' ? `{${v.name}}` : v.changed ? writeValue(v.node) : v.source);
const toFields = (map: Readonly<Record<string, string>> | null | undefined): DraftField[] | null => (map ? Object.entries(map).map(([name, text]) => ({ key: newKey(), name, value: toFieldValue(text) })) : null);
const fromFields = (list: readonly DraftField[] | null): Record<string, string> | null => (list ? Object.fromEntries(list.filter((x) => x.name !== '').map((x) => [x.name, fromFieldValue(x.value)])) : null);
const toRule = (r: TestToolRule): DraftRule => ({ key: newKey(), kind: r.kind, path: r.path, field: r.field ?? '', values: r.values?.map((x) => ({ key: newKey(), value: toFieldValue(x) })) ?? null, min: numberText(r.min), max: numberText(r.max), text: r.text ?? '', message: r.message });
const fromRule = (r: DraftRule): TestToolRule => ({ kind: r.kind, path: r.path, field: textOr(r.field), values: r.values?.map((x) => fromFieldValue(x.value)) ?? null, min: numberOr(r.min), max: numberOr(r.max), text: textOr(r.text), message: r.message });
export const toAction = (a: TestToolAction): DraftAction => ({ key: newKey(), tool: a.tool, kind: a.kind, when: a.whenArgumentContains ?? '', missing: a.whenArgumentMissing ?? '', path: a.path ?? '', where: toFields(a.where), fields: a.fields ? rows(a.fields) : null, set: toFields(a.set), append: toFields(a.append), newId: a.newId ?? '', rules: a.rules?.map(toRule) ?? null, success: a.success ?? '' });
const fromAction = (a: DraftAction): TestToolAction => ({ tool: a.tool, kind: a.kind, whenArgumentContains: textOr(a.when), whenArgumentMissing: textOr(a.missing), where: fromFields(a.where), path: textOr(a.path), fields: a.fields ? texts(a.fields) : null, set: fromFields(a.set), append: fromFields(a.append), newId: textOr(a.newId), rules: a.rules?.map(fromRule) ?? null, success: textOr(a.success) });

const toTools = (tools: TestTools | null | undefined): DraftTools | null => tools ? {
  standard: [...(tools.tools ?? [])], fixture: tools.fixture ?? '', files: pairs(tools.files), failWrites: rows(tools.failWrites),
  custom: (tools.customTools ?? []).map((c) => ({ key: newKey(), name: c.name, description: c.description ?? '', destructive: c.destructive ?? false, schema: readSchema(c.parametersSchemaJson) })),
  scripted: (tools.scripted ?? []).map((s) => ({ key: newKey(), tool: s.tool, when: s.whenArgumentContains ?? '', result: s.result, isError: s.isError ?? false, exitCode: numberText(s.exitCode), times: numberText(s.times), acts: s.acts ?? false })),
  actions: (tools.actions ?? []).map(toAction),
} : null;
const fromTools = (tools: DraftTools | null): TestTools | null => tools && {
  tools: some([...tools.standard]), fixture: textOr(tools.fixture), files: someMap(tools.files), failWrites: some(texts(tools.failWrites)),
  customTools: some(tools.custom.map((c) => ({ name: c.name, description: c.description, parametersSchemaJson: textOr(writeSchema(c.schema)), destructive: c.destructive }))),
  scripted: some(tools.scripted.map((s) => ({ tool: s.tool, whenArgumentContains: textOr(s.when), result: s.result, isError: s.isError, exitCode: numberOr(s.exitCode), times: numberOr(s.times), acts: s.acts }))),
  actions: some(tools.actions.map(fromAction)),
};

/** What a message and one of its branches have alike. */
type Said = Pick<DraftTurn, 'key' | 'user' | 'reference' | 'tag' | 'hints' | 'calls'>;
const toSaid = (x: Pick<TestTurn, 'user' | 'reference' | 'tag' | 'hints' | 'referenceToolCalls'>): Said => ({ key: newKey(), user: x.user, reference: x.reference ?? '', tag: x.tag ?? '', hints: x.hints ? pairs(x.hints) : null, calls: (x.referenceToolCalls ?? []).map(toCall) });
const fromSaid = (x: Said) => ({ user: x.user, tag: textOr(x.tag), reference: textOr(x.reference), hints: x.hints ? mapOf(x.hints) : null, referenceToolCalls: some(x.calls.map(fromCall)) });
export const toBranch = (x: TestBranch): DraftBranch => ({ ...toSaid(x), id: x.id, called: x.called ? rows(x.called) : null, rules: x.rules?.map(toRule) ?? null, said: x.said ? rows(x.said) : null });
const fromBranch = (x: DraftBranch): TestBranch => ({ id: x.id, called: x.called ? texts(x.called) : null, rules: x.rules?.map(fromRule) ?? null, said: x.said ? texts(x.said) : null, ...fromSaid(x) });
export const toTurn = (x: TestTurn): DraftTurn => ({ ...toSaid(x), given: x.given ?? null, branches: x.branches?.map(toBranch) ?? null });
const fromTurn = (x: DraftTurn): TestTurn => ({ ...fromSaid(x), given: x.given, branches: x.branches?.map(fromBranch) ?? null });

/** The part of a definition that a test and a written case share. */
type Talking = Pick<TestDefinition, 'system' | 'prompt' | 'turns' | 'sessions' | 'tools' | 'reference' | 'referenceToolCalls'>;
function toTalks(test: Talking): Pick<Draft, 'system' | 'turns' | 'asTurns' | 'tools' | 'carried' | 'others' | 'asSessions' | 'unusedCalls'> {
  if (test.sessions && test.sessions.length > 0) {
    const first = JSON.stringify(test.sessions[0]!.tools), shared = toTools(test.sessions[0]!.tools);
    // Conversations with the same tools share one set, which is then shown and changed once.
    const talks = test.sessions.map((s, i): DraftSession => ({ key: newKey(), system: s.system ?? '', asTurns: true, turns: s.turns.length > 0 ? s.turns.map(toTurn) : [newTurn()], tools: i === 0 || JSON.stringify(s.tools) === first ? shared : toTools(s.tools), carried: s.carriedFiles ? rows(s.carriedFiles) : null }));
    const { system, turns, asTurns, tools, carried } = talks[0]!;
    return { system, turns, asTurns, tools, carried, others: talks.slice(1), asSessions: true, unusedCalls: [] };
  }
  const asTurns = (test.turns?.length ?? 0) > 0, calls = (test.referenceToolCalls ?? []).map(toCall);
  return {
    system: test.system ?? '', tools: toTools(test.tools), carried: null, asTurns, others: [], asSessions: false, unusedCalls: asTurns ? calls : [],
    turns: asTurns ? test.turns!.map(toTurn) : [{ ...newTurn(), user: test.prompt ?? '', reference: test.reference ?? '', calls }],
  };
}
function fromTalks(d: Draft): Talking {
  if (hasSessions(d)) return { system: null, prompt: null, turns: null, tools: null, reference: null, referenceToolCalls: null, sessions: talksOf(d).map((s): TestSession => ({ system: textOr(s.system), turns: s.turns.map(fromTurn), tools: fromTools(s.tools), carriedFiles: s.carried ? texts(s.carried) : null })) };
  const many = d.asTurns || d.turns.length > 1, first = d.turns[0] ?? newTurn();
  return {
    system: textOr(d.system), prompt: many ? null : first.user, reference: many ? null : textOr(first.reference), turns: many ? d.turns.map(fromTurn) : null, sessions: null, tools: fromTools(d.tools),
    referenceToolCalls: some((many ? d.unusedCalls : first.calls).map(fromCall)),
  };
}
/** Whether the conversations are stored as a list. */
export const hasSessions = (d: Draft): boolean => d.asSessions || d.others.length > 0;
/** Every conversation. The first one is the one of the test itself. */
export const talksOf = (d: Draft): DraftTalk[] => [d, ...d.others];
/** Whether all conversations use one set of tools. */
export const sharesTools = (d: Draft): boolean => d.others.every((s) => s.tools === d.tools);

export function toDraft(test: TestDefinition): Draft {
  const range = (p: { min?: number | null; max?: number | null }) => p.min !== null && p.min !== undefined || p.max !== null && p.max !== undefined;
  return {
    id: test.id ?? '', dimension: test.dimension, subDimension: test.subDimension, kind: test.kind, requires: [...(test.requires ?? [])], description: test.description ?? '', paraphrases: rows(test.paraphrases), ...toTalks(test),
    parameters: Object.entries(test.parameters ?? {}).map(([name, p]) => ({ key: newKey(), name, kind: !p.pick && range(p) ? 'range' : 'list', picks: rows(p.pick), min: numberText(p.min), max: numberText(p.max) })),
    graders: (test.graders ?? []).map(toGrader), hints: pairs(test.hints), toolIterations: numberText(test.toolIterations),
    kept: { enabled: test.enabled ?? null, casesOnly: test.casesOnly ?? null, cases: test.cases ?? null, without: test.without ?? null }, case: null,
  };
}

/** The test as the server takes it. Rows without a name are left out: a problem stands at them until then. */
export function fromDraft(d: Draft): TestDefinition {
  return {
    id: textOr(d.id), dimension: d.dimension, subDimension: d.subDimension, kind: d.kind, requires: d.requires, description: textOr(d.description), paraphrases: some(texts(d.paraphrases)), ...fromTalks(d),
    parameters: d.parameters.length === 0 ? null : Object.fromEntries(d.parameters.filter((p) => p.name !== '').map((p) => [p.name, p.kind === 'list' ? { pick: texts(p.picks), min: null, max: null } : { pick: null, min: numberOr(p.min), max: numberOr(p.max) }])),
    graders: some(d.graders.map(fromGrader)), hints: someMap(d.hints), toolIterations: numberOr(d.toolIterations), ...d.kept,
  };
}

/** The test that a case belongs to, as far as a case needs it. */
export type CaseHome = Pick<TestDefinition, 'dimension' | 'subDimension' | 'kind' | 'requires'>;
export const newCase = (): TestCaseDefinition => ({ id: null, name: null, enabled: true, replaces: null, kind: null, requires: null, system: null, prompt: '', turns: null, sessions: null, tools: null, graders: null, reference: null, referenceToolCalls: null, toolIterations: null, testsAnswerLine: false, parameters: null, curveParameter: null, gridParameters: null, hints: null });
/** A written case in the form of a test. */
export function toCaseDraft(one: TestCaseDefinition, home: CaseHome): Draft {
  return {
    ...newDraft(), dimension: home.dimension, subDimension: home.subDimension, kind: one.kind ?? '', requires: [...(one.requires ?? home.requires)], ...toTalks(one), graders: (one.graders ?? []).map(toGrader), hints: pairs(one.hints), toolIterations: numberText(one.toolIterations),
    case: { id: one.id, name: one.name ?? '', enabled: one.enabled ?? true, replaces: one.replaces, testKind: home.kind, testRequires: [...home.requires], ownRequires: one.requires !== null && one.requires !== undefined, kept: { testsAnswerLine: one.testsAnswerLine ?? false, parameters: one.parameters ?? null, curveParameter: one.curveParameter ?? null, gridParameters: one.gridParameters ?? null } },
  };
}
export function fromCaseDraft(d: Draft): TestCaseDefinition {
  const own = d.case ?? toCaseDraft(newCase(), { dimension: d.dimension, subDimension: d.subDimension, kind: d.kind, requires: [] }).case!;
  const requires = own.ownRequires || JSON.stringify(d.requires) !== JSON.stringify(own.testRequires) ? d.requires : null;
  return { id: own.id, name: textOr(own.name.trim()), enabled: own.enabled, replaces: own.replaces, kind: textOr(d.kind), requires, ...fromTalks(d), graders: some(d.graders.map(fromGrader)), toolIterations: numberOr(d.toolIterations), hints: someMap(d.hints), ...own.kept };
}

const namesOf = (tools: DraftTools | null): string[] => (tools ? [...tools.standard, ...tools.custom.map((c) => c.name).filter((n) => n !== '')] : []);
/** Names of every tool that the first conversation offers. */
export const toolNames = (d: Pick<DraftTalk, 'tools'>): string[] => namesOf(d.tools);
/** Names of every tool that some conversation offers, each once. */
export const allToolNames = (d: Draft): string[] => [...new Set(talksOf(d).flatMap(toolNames))];

/** The checks after messages of a conversation changed their places. `to` gives the new place of a message, or null for one that is gone. */
function followTurns(graders: readonly DraftGrader[], session: number, to: (turn: number) => number | null): DraftGrader[] {
  return graders.map((g) => ({ ...g, checks: g.checks.map((c) => { const now = numberOr(c.turn); return now === null || (numberOr(c.session) ?? 0) !== session ? c : { ...c, turn: numberText(to(now)) }; }) }));
}
/** One conversation as if it were the whole test, so that every part of the form can work on any of them. */
export const viewOf = (d: Draft, session: number): Draft => { const s = session > 0 ? d.others[session - 1] : undefined; return s ? { ...d, system: s.system, turns: s.turns, asTurns: s.asTurns, tools: s.tools, carried: s.carried } : d; };
/** Changes a conversation through its view. */
export function changeView(d: Draft, session: number, make: (view: Draft) => Draft): Draft {
  const shared = sharesTools(d), at = d.others[session - 1];
  const next = make(viewOf(d, session));
  const { system, turns, asTurns, tools, carried } = next, all = { tools };
  if (session === 0 || !at) return shared && tools !== d.tools ? { ...next, others: next.others.map((s) => ({ ...s, ...all })) } : next;
  const base = { ...next, system: d.system, turns: d.turns, asTurns: d.asTurns, carried: d.carried, tools: shared ? tools : d.tools };
  return { ...base, others: next.others.map((s, i) => (i === session - 1 ? { ...s, system, turns, asTurns, tools, carried } : shared ? { ...s, ...all } : s)) };
}
/** Adds a conversation with the same tools. */
export const addSession = (d: Draft): Draft => ({ ...d, others: [...d.others, { key: newKey(), system: d.system, turns: [newTurn()], asTurns: true, tools: d.tools, carried: null }] });
const anew = <T extends Keyed>(list: readonly T[]): T[] => list.map((x) => ({ ...x, key: newKey() }));
const again = (turn: DraftTurn): DraftTurn => ({ ...turn, key: newKey(), calls: anew(turn.calls), branches: turn.branches && turn.branches.map((b) => ({ ...b, key: newKey(), called: b.called && anew(b.called), said: b.said && anew(b.said), rules: b.rules && anew(b.rules), calls: anew(b.calls) })) });
/** The same conversation once more, at the end. */
export const repeatSession = (d: Draft, session: number): Draft => { const s = viewOf(d, session); return { ...d, others: [...d.others, { key: newKey(), system: s.system, turns: s.turns.map(again), asTurns: true, tools: s.tools, carried: s.carried && anew(s.carried) }] }; };
/** Removes a conversation. A check that read it reads the last message of the first one, and a new first one has no files to take over. */
export function removeSession(d: Draft, session: number): Draft {
  if (d.others.length === 0 || session < 0 || session > d.others.length) return d;
  const left = talksOf(d).filter((_, i) => i !== session), first = left[0]!;
  const graders = d.graders.map((g) => ({ ...g, checks: g.checks.map((c) => { const now = numberOr(c.session) ?? 0; return now === session ? { ...c, session: '', turn: '' } : now > session ? { ...c, session: now === 1 ? '' : numberText(now - 1) } : c; }) }));
  return { ...d, system: first.system, turns: first.turns, asTurns: first.asTurns, tools: first.tools, carried: session === 0 ? null : d.carried, others: left.slice(1) as DraftSession[], graders };
}
/** Gives each conversation tools of its own, or all of them those of the first one. */
export const splitTools = (d: Draft): Draft => ({ ...d, others: d.others.map((s) => ({ ...s, tools: s.tools && { ...s.tools } })) });
export const joinTools = (d: Draft): Draft => ({ ...d, others: d.others.map((s) => ({ ...s, tools: d.tools })) });

/** Removes a message. A check that read it reads the last one. */
export function removeTurn(d: Draft, index: number, session = 0): Draft {
  if (d.turns.length < 2) return d;
  return { ...d, turns: d.turns.filter((_, i) => i !== index), graders: followTurns(d.graders, session, (n) => (n === index ? null : n > index ? n - 1 : n)) };
}
export function moveTurn(d: Draft, from: number, to: number, session = 0): Draft {
  const order = d.turns.map((_, i) => i);
  if (!(from in order) || !(to in order)) return d;
  order.splice(to, 0, ...order.splice(from, 1));
  return { ...d, turns: order.map((i) => d.turns[i]!), graders: followTurns(d.graders, session, (n) => { const at = order.indexOf(n); return at < 0 ? n : at; }) };
}

/** Another name for a changing value, also in every text that uses it. Texts follow only a name that can be used. */
export function nameParameter(d: Draft, key: string, name: string): Draft {
  const p = d.parameters.find((x) => x.key === key);
  if (!p) return d;
  const old = p.used ?? p.name, ready = isValueName(name) && !d.parameters.some((x) => x.key !== key && x.name === name);
  const { kept, case: own, ...texts } = d, rename = ready && isValueName(old) && old !== name;
  const changed: Draft = rename ? { ...renameValue(texts, old, name), kept, case: own } : d;
  const next = rename && sharesTools(d) ? joinTools(changed) : changed;
  return { ...next, parameters: next.parameters.map((x) => (x.key === key ? { ...x, name, used: ready ? undefined : old } : x)) };
}
/** Adds a changing value. Without a name it gets a free one. */
export function addParameter(d: Draft, name?: string): { draft: Draft; name: string } {
  let free = name ?? 'value';
  for (let n = 2; name === undefined && d.parameters.some((x) => x.name === free); n += 1) free = `value${n}`;
  return { draft: { ...d, parameters: [...d.parameters, { ...newParameter(), name: free }] }, name: free };
}
