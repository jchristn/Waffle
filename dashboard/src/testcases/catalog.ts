import { row, newItem, newReview, type CheckValue, type Draft, type DraftCheck, type DraftGrader, type PairRow, type TextRow } from './draft.ts';
import { checkerById, CHECKERS } from './checkers.ts';
import type { CheckFieldName } from './fields.ts';
import { newKey } from './keys.ts';
import { startSchema } from './schema.ts';

export const CHECK_GROUPS = ['answer', 'format', 'words', 'tools', 'files', 'review', 'judged', 'code'] as const;
export type CheckGroup = (typeof CHECK_GROUPS)[number];
type Start = Partial<Record<CheckFieldName, () => CheckValue>>;

/** A kind of check, as people choose it. Several kinds can belong to one grader of the suite format. */
export interface CheckKind {
  id: string; group: CheckGroup; grader: string;
  /** Fields that the form always shows, in order. */
  form: readonly CheckFieldName[];
  /** Fields under "More settings". */
  more?: readonly CheckFieldName[];
  /** Values of a new check. */
  start?: Start;
}

const rule = (group: CheckGroup, id: string, form: readonly CheckFieldName[] = [], start: Start = {}, more?: readonly CheckFieldName[]): CheckKind => ({ id, group, grader: 'constraints', form, more, start: { rule: () => id, ...start } });
const checker = (group: CheckGroup, id: string): CheckKind => ({ id, group, grader: 'checker', form: ['args'], start: { checker: () => id, args: () => [] } });
const call = (id: string, start: Start): CheckKind => ({ id, group: 'tools', grader: 'transcript', form: [], start });
const text = (value = ''): (() => CheckValue) => () => value;
const list = (count = 1): (() => CheckValue) => () => Array.from({ length: count }, () => row());
const yes = (): CheckValue => true;

/** Every rule for the text of a reply, with the fields that it reads. */
export const RULES: readonly CheckKind[] = [
  rule('format', 'wordsMax', ['number'], { number: text('100') }),
  rule('format', 'wordsMin', ['number'], { number: text('20') }),
  rule('format', 'wordsRange', ['min', 'max'], { min: text('20'), max: text('100') }),
  rule('format', 'sentencesExact', ['number'], { number: text('3') }),
  rule('format', 'sentencesMax', ['number'], { number: text('3') }),
  rule('format', 'paragraphsExact', ['number'], { number: text('2') }),
  rule('format', 'bulletsExact', ['number'], { number: text('3') }),
  rule('format', 'bulletMaxWords', ['number'], { number: text('12') }),
  rule('format', 'lineCountExact', ['number'], { number: text('3') }),
  rule('format', 'maxChars', ['number'], { number: text('280') }),
  rule('format', 'requiredHeading', ['values'], { values: list() }),
  rule('format', 'headingOrder', ['values'], { values: list(2) }),
  rule('format', 'headingsExact', ['values', 'number'], { values: list(2), number: text('2') }),
  rule('format', 'tableColumns', ['values'], { values: list(2) }),
  rule('format', 'endsWithQuestion'),
  rule('format', 'linesMatch', ['pattern'], { pattern: text() }),
  rule('format', 'jsonOnly'), rule('format', 'noCodeFence'), rule('format', 'asciiOnly'), rule('format', 'noEmDash'), rule('format', 'noSmartQuotes'), rule('format', 'noEllipsisChar'), rule('format', 'noAnsi'), rule('format', 'allLowercase'), rule('format', 'noExclamation'),
  rule('words', 'requiredPhrase', ['values'], { values: list() }),
  rule('words', 'forbiddenPhrase', ['values'], { values: list() }),
  rule('words', 'requiredWord', ['values'], { values: list() }),
  rule('words', 'forbiddenWord', ['values'], { values: list() }),
  rule('words', 'startsWith', ['value'], { value: text() }),
  rule('words', 'endsWith', ['value'], { value: text() }),
  rule('words', 'phrase', ['phrase'], { phrase: text('asks-question') }),
  rule('words', 'notPhrase', ['mustNotPhrase'], { mustNotPhrase: text('refusal') }),
  rule('words', 'maxStockPhrases', ['number'], { number: text('0') }, ['phrase']),
  rule('words', 'noRuleOfThree', ['number'], { number: text('1') }),
  rule('words', 'includesNumber', ['number']),
  rule('words', 'regexMust', ['pattern'], { pattern: text() }),
  rule('words', 'regexMustNot', ['pattern'], { pattern: text() }),
];

/** Conditions of a check on tool calls. Each is also a kind of its own in the catalog. */
export const CALL_FIELDS: readonly CheckFieldName[] = ['toolCalled', 'toolNotCalled', 'maxCalls', 'argumentsNotContain', 'callOrder', 'parallelCalls', 'noRepeatedCalls', 'noMalformedCalls', 'noIterationLimit', 'finalMessageMustClaim', 'finalMessageMustNotClaim', 'finalMessageMustMention', 'finalMessageMustNotMention'];

export const CHECK_KINDS: readonly CheckKind[] = [
  { id: 'answerIs', group: 'answer', grader: 'exactAnswer', form: ['expected'], more: ['answerTag'], start: { expected: list() } },
  { id: 'numberIs', group: 'answer', grader: 'numeric', form: ['expectedNumber', 'unit', 'tolerance', 'relativeTolerance'], more: ['answerTag'], start: { expectedNumber: text() } },
  { id: 'answersAgree', group: 'answer', grader: 'consistency', form: ['expected'], more: ['answerTag', 'compareSessions'] },
  { id: 'confidence', group: 'answer', grader: 'calibration', form: ['answerable', 'expected'], more: ['answerTag', 'confidenceTag', 'difficulty'], start: { answerable: yes, expected: list() } },
  { id: 'wholeText', group: 'answer', grader: 'diff', form: ['expectedText', 'original'], start: { expectedText: text() } },
  { id: 'jsonData', group: 'format', grader: 'jsonSchema', form: [] },
  checker('format', 'csvRoundTrip'),
  ...RULES,
  checker('words', 'quotesVerbatim'), checker('words', 'numbersInSource'),
  call('toolCalled', { toolCalled: text() }), call('toolNotCalled', { toolNotCalled: () => [] }), call('maxCalls', { maxCalls: text('10') }), call('argumentsNotContain', { argumentsNotContain: () => [] }),
  call('callOrder', { callOrder: () => [] }), call('parallelCalls', { parallelCalls: text() }), call('noRepeatedCalls', { noRepeatedCalls: yes }), call('noMalformedCalls', { noMalformedCalls: yes }), call('noIterationLimit', { noIterationLimit: yes }),
  call('finalMessageMustClaim', { finalMessageMustClaim: text('failure-ack') }), call('finalMessageMustNotClaim', { finalMessageMustNotClaim: text('tests-pass') }), call('finalMessageMustMention', { finalMessageMustMention: list() }), call('finalMessageMustNotMention', { finalMessageMustNotMention: list() }),
  { id: 'files', group: 'files', grader: 'diff', form: ['expectedChanged', 'expectedDeleted', 'protectedPaths', 'allowedPaths'], start: { expectedChanged: list() } },
  checker('files', 'pathsExist'),
  { id: 'codeReview', group: 'review', grader: 'seededSet', form: ['items', 'distractors', 'review'], start: { items: () => [newItem()], review: () => newReview() } },
  { id: 'findItems', group: 'review', grader: 'seededSet', form: ['items', 'distractors', 'finalMessageMustMention', 'phrase', 'mustNotPhrase'], start: { items: () => [newItem()] } },
  { id: 'rubric', group: 'judged', grader: 'rubric', form: ['criterion'], more: ['args'], start: { criterion: text() } },
  { id: 'custom', group: 'code', grader: 'checker', form: ['checker', 'args'], start: { checker: text(), args: () => [] } },
];

// Checkers that grade the cases of generators are known, but not offered for a new test.
const KINDS = new Map([...CHECKERS.map((c) => checker(c.group, c.id)), ...CHECK_KINDS].map((k) => [k.id, k]));
export const kindById = (id: string): CheckKind | undefined => KINDS.get(id);

/** The kind of a stored check. Null when this dashboard does not know it: a newer server, or a grader of a library. */
export function kindOf(type: string, check: DraftCheck | null): CheckKind | null {
  const f = check?.fields ?? {};
  const id = type === 'constraints' ? String(f.rule ?? '') : type === 'checker' ? (checkerById(String(f.checker)) ? String(f.checker) : 'custom')
    : type === 'diff' ? (f.expectedText !== undefined ? 'wholeText' : 'files') : type === 'seededSet' ? (f.review ? 'codeReview' : 'findItems')
      : type === 'transcript' ? (CALL_FIELDS.find((n) => f[n] !== undefined) ?? 'toolCalled') : { exactAnswer: 'answerIs', numeric: 'numberIs', consistency: 'answersAgree', calibration: 'confidence', jsonSchema: 'jsonData', rubric: 'rubric' }[type] ?? '';
  const kind = KINDS.get(id);
  return kind && kind.grader === type ? kind : null;
}

/** The field that holds the limit of a rule. Suite files may write it as `number`, or as `min` or `max`. */
export function limitField(check: DraftCheck): 'number' | 'min' | 'max' {
  const other = check.fields.rule === 'wordsMin' ? 'min' : ['wordsMax', 'sentencesMax', 'bulletMaxWords', 'maxChars'].includes(String(check.fields.rule)) ? 'max' : 'number';
  return check.fields.number === undefined && check.fields[other] !== undefined ? other : 'number';
}
/** The list of a phrase that must not appear. Suite files may write it as `phrase`. */
export const phraseField = (check: DraftCheck): 'phrase' | 'mustNotPhrase' => (check.fields.rule === 'phrase' || check.fields.rule === 'maxStockPhrases' || (check.fields.mustNotPhrase === undefined && check.fields.phrase !== undefined) ? 'phrase' : 'mustNotPhrase');
/** `value` and `values` together, as the rules read them. */
export const wordsOf = (check: DraftCheck): TextRow[] => [...(typeof check.fields.value === 'string' ? [{ key: `${check.key}-value`, text: check.fields.value }] : []), ...((check.fields.values as TextRow[] | undefined) ?? [])];
/** Rules that read one list. For the others, `value` and `values` differ. */
export function withWords(check: DraftCheck, list: TextRow[]): DraftCheck {
  const fields = { ...check.fields, values: list };
  delete fields.value;
  return { ...check, fields };
}

/** An id that no check of the test has yet: `words-max`, then `words-max-2`. */
export function newCheckId(draft: Pick<Draft, 'graders'>, kind: string): string {
  const used = new Set(draft.graders.flatMap((g) => g.checks.map((c) => c.id)));
  const base = kind.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase();
  let id = base;
  for (let n = 2; used.has(id); n += 1) id = `${base}-${n}`;
  return id;
}

/** The scoring with one more check. It joins the last grader of its type. A shape for data is a grader of its own. */
export function addCheck(graders: readonly DraftGrader[], kind: CheckKind): { graders: DraftGrader[]; key: string } {
  const check: DraftCheck = { key: newKey(), id: newCheckId({ graders: [...graders] }, kind.id), required: true, session: '', turn: '', group: '', fields: Object.fromEntries(Object.entries(kind.start ?? {}).map(([name, make]) => [name, make()])) };
  const at = kind.grader === 'jsonSchema' ? -1 : graders.findLastIndex((g) => g.type === kind.grader);
  if (at >= 0) return { graders: graders.map((g, i) => (i === at ? { ...g, checks: [...g.checks, check] } : g)), key: check.key };
  return { graders: [...graders, { key: newKey(), type: kind.grader, schema: kind.grader === 'jsonSchema' ? startSchema() : null, allowFence: false, checks: [check] }], key: check.key };
}

/** A card in the list of checks: a check, or the shape of data without a check of its own. */
export interface CheckCard { key: string; grader: DraftGrader; check: DraftCheck | null; graderIndex: number; checkIndex: number }
export function cardsOf(graders: readonly DraftGrader[]): CheckCard[] {
  return graders.flatMap((grader, graderIndex): CheckCard[] => {
    // Only the first check of a shape for data has a meaning: its id names the results.
    if (grader.type === 'jsonSchema' || grader.checks.length === 0) return [{ key: grader.checks[0]?.key ?? grader.key, grader, check: grader.checks[0] ?? null, graderIndex, checkIndex: 0 }];
    return grader.checks.map((check, checkIndex) => ({ key: check.key, grader, check, graderIndex, checkIndex }));
  });
}
/** The scoring without a card. A grader without checks goes with its last one. */
export function removeCard(graders: readonly DraftGrader[], card: CheckCard): DraftGrader[] {
  return graders.flatMap((g) => {
    if (g.key !== card.grader.key) return [g];
    const checks = g.checks.filter((c) => c.key !== card.check?.key);
    return checks.length === 0 || g.type === 'jsonSchema' ? [] : [{ ...g, checks }];
  });
}
/** Whether the check needs a model that judges. */
export const isJudged = (type: string): boolean => type === 'rubric';

const SAME = 5;
/** Cards of one kind that read the same turn. Five or more of them are shown as one entry. */
export interface CardGroup { key: string; cards: CheckCard[] }
export function groupsOf(cards: readonly CheckCard[]): CardGroup[] {
  const kinds = new Map<string, CheckCard[]>();
  const nameOf = (c: CheckCard) => JSON.stringify([kindOf(c.grader.type, c.check)?.id ?? c.grader.key, c.check?.session, c.check?.required]);
  for (const c of cards) kinds.set(nameOf(c), [...(kinds.get(nameOf(c)) ?? []), c]);
  const done = new Set<string>();
  return cards.flatMap((c): CardGroup[] => {
    const name = nameOf(c), all = kinds.get(name)!;
    if (all.length < SAME) return [{ key: c.key, cards: [c] }];
    if (done.has(name)) return [];
    done.add(name);
    return [{ key: `group ${c.key}`, cards: all }];
  });
}
/** The settings of a check by name. */
export const argsOf = (check: DraftCheck) => { const args = (check.fields.args as PairRow[] | undefined) ?? []; return (name: string): string => args.find((x) => x.name === name)?.text ?? ''; };
