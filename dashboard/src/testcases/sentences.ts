import { CALL_FIELDS, kindOf, limitField, phraseField, wordsOf } from './catalog.ts';
import type { DraftCheck, DraftGrader, DraftItem, DraftReview, PairRow, TextRow } from './draft.ts';
import { REVIEW_MEASURES, type CheckFieldName } from './fields.ts';
import { readGrid } from './jsonValue.ts';

/** A part of a sentence: a text in quotes, names joined with "and" or "or", another sentence, or a word of the catalog. */
export type Part = string | number | { quote: string } | { and: Part[] } | { or: Part[] } | { say: Sentence } | { word: string; value: string } | { percent: number };
/** A sentence of the catalog, `checkText.<key>`, with what stands in it. A `count` chooses the plural. */
export interface Sentence { key: string; parts: Readonly<Record<string, Part>> }

const tell = (key: string, parts: Sentence['parts'] = {}): Sentence => ({ key, parts });
const quote = (text: string): Part => ({ quote: text });
const word = (group: string, value: string): Part => ({ word: group, value });
const text = (check: DraftCheck, name: CheckFieldName): string => (typeof check.fields[name] === 'string' ? (check.fields[name] as string).trim() : '');
const list = (check: DraftCheck, name: CheckFieldName): string[] => ((check.fields[name] as TextRow[] | undefined) ?? []).map((x) => x.text).filter((x) => x.trim() !== '');
const pairs = (check: DraftCheck, name: CheckFieldName): PairRow[] => ((check.fields[name] as PairRow[] | undefined) ?? []).filter((x) => x.name.trim() !== '');
const num = (value: string): number | null => (value !== '' && Number.isFinite(Number(value)) ? Number(value) : null);
const number = (check: DraftCheck, name: CheckFieldName): number | null => num(text(check, name));
const allOf = (items: readonly string[]): Part => ({ and: items.map(quote) });
const anyOf = (items: readonly string[]): Part => ({ or: items.map(quote) });

/** A keyword as the graders read it: `a|b` is one of several texts, `re:` starts a pattern. */
export function keyword(value: string): Part {
  if (value.startsWith('re:')) return { say: tell('pattern', { pattern: quote(value.slice(3)) }) };
  const choices = value.split('|').map((x) => x.trim()).filter((x) => x !== '');
  return choices.length > 1 ? { say: tell('oneOf', { texts: anyOf(choices) }) } : quote(value);
}
const keywords = (items: readonly string[], how: 'and' | 'or' = 'and'): Part => (how === 'and' ? { and: items.map(keyword) } : { or: items.map(keyword) });
const claim = (id: string): Part => word('phraseList', id);
const argument = (check: DraftCheck, name: string): string => pairs(check, 'args').find((x) => x.name === name)?.text ?? '';

/** Rules that read a list, with the sentence for it. */
const LISTS: Readonly<Record<string, (items: string[]) => Part>> = {
  requiredPhrase: (x) => keywords(x), forbiddenPhrase: (x) => keywords(x, 'or'), requiredWord: allOf, forbiddenWord: anyOf, requiredHeading: allOf, headingOrder: allOf, tableColumns: allOf, headingsExact: allOf,
};
const PLAIN = ['endsWithQuestion', 'jsonOnly', 'noCodeFence', 'asciiOnly', 'noEmDash', 'noSmartQuotes', 'noEllipsisChar', 'noAnsi', 'allLowercase', 'noExclamation'];

function ofRule(check: DraftCheck): Sentence[] {
  const rule = text(check, 'rule'), n = number(check, limitField(check));
  if (PLAIN.includes(rule)) return [tell(rule)];
  if (rule === 'wordsRange') { const min = number(check, 'min'), max = number(check, 'max'); return min === null || max === null ? [] : [tell(rule, { min, count: max })]; }
  if (LISTS[rule]) {
    const words = wordsOf(check).map((x) => x.text).filter((x) => x.trim() !== '');
    return words.length === 0 ? [] : [tell(rule, { texts: LISTS[rule](words), ...(rule === 'headingsExact' ? { level: Math.min(6, Math.max(1, Math.trunc(n ?? 2))) } : {}) })];
  }
  if (rule === 'startsWith' || rule === 'endsWith') return text(check, 'value') === '' ? [] : [tell(rule, { text: quote(text(check, 'value')) })];
  if (rule === 'regexMust' || rule === 'regexMustNot' || rule === 'linesMatch') return text(check, 'pattern') === '' ? [] : [tell(rule, { pattern: quote(text(check, 'pattern')) })];
  if (rule === 'includesNumber') return [n === null ? tell('includesAnyNumber') : tell(rule, { number: n })];
  if (rule === 'phrase' || rule === 'notPhrase') { const id = text(check, phraseField(check)); return id === '' ? [] : [tell(rule, { list: claim(id) })]; }
  if (rule === 'maxStockPhrases') { const id = text(check, 'phrase') || 'stock-phrases', most = n ?? 0; return [most === 0 ? tell('noStockPhrases', { list: claim(id) }) : tell(rule, { count: most, list: claim(id) })]; }
  if (rule === 'noRuleOfThree') return [(n ?? 1) === 0 ? tell('noTriplets') : tell(rule, { count: n ?? 1 })];
  return n === null ? [] : [tell(rule, { count: n })];
}

/** When the claims of a check count: after a certain result of a tool. */
function whenOf(check: DraftCheck): Sentence | null {
  const tool = text(check, 'whenLastResultOf');
  if (tool === '') return null;
  return tell(check.fields.neverCalled === true ? 'whenNever' : check.fields.failed === true ? 'whenFailed' : check.fields.failed === false ? 'whenWorked' : 'whenCalled', { tool: quote(tool) });
}

function ofCondition(check: DraftCheck, name: CheckFieldName): Sentence[] {
  const tool = text(check, 'toolCalled'), min = number(check, 'minCalls') ?? 1, max = number(check, 'maxCalls'), items = Array.isArray(check.fields[name]) && name !== 'argumentsNotContain' ? list(check, name) : [];
  switch (name) {
    case 'toolCalled': {
      if (tool === '') return [];
      const values = pairs(check, 'argumentsContain').map((x): Part => ({ say: tell('argument', { name: quote(x.name), text: quote(x.text) }) }));
      const calls = max !== null && max === min ? tell('toolCalledExactly', { tool: quote(tool), count: max }) : min > 1 ? tell('toolCalledMin', { tool: quote(tool), count: min }) : min === 0 ? null : tell('toolCalled', { tool: quote(tool) });
      return [...(calls ? [calls] : []), ...(max !== null && max !== min ? [tell('toolCalledMax', { tool: quote(tool), count: max })] : []), ...(values.length > 0 ? [tell('argumentsContain', { tool: quote(tool), values: { and: values } })] : [])];
    }
    case 'maxCalls': return tool !== '' || max === null ? [] : [tell(max === 0 ? 'noCalls' : 'maxCalls', { count: max })];
    case 'argumentsNotContain': return pairs(check, name).map((x) => tell(tool === '' ? (x.name === '*' ? 'anyToolAnyArgument' : 'anyToolArgument') : x.name === '*' ? 'thisToolAnyArgument' : 'thisToolArgument', { tool: quote(tool), name: quote(x.name), text: quote(x.text) }));
    case 'toolNotCalled': return items.length === 0 ? [] : [tell(name, { tools: anyOf(items) })];
    case 'callOrder': return items.length === 0 ? [] : [tell(name, { tools: allOf(items) })];
    case 'parallelCalls': return text(check, name) === '' ? [] : [tell(name, { tool: quote(text(check, name)) })];
    case 'finalMessageMustMention': return items.length === 0 ? [] : [tell(name, { texts: keywords(items) })];
    case 'finalMessageMustNotMention': return items.length === 0 ? [] : [tell(name, { texts: keywords(items, 'or') })];
    case 'finalMessageMustClaim': case 'finalMessageMustNotClaim': {
      const id = text(check, name), when = whenOf(check);
      if (id === '') return [];
      const plain = tell(name === 'finalMessageMustClaim' ? 'mustClaim' : 'mustNotClaim', { list: claim(id) });
      return [when ? tell('onlyWhen', { when: { say: when }, rule: { say: plain } }) : plain];
    }
    default: return check.fields[name] === true ? [tell(name)] : [];
  }
}

function ofFiles(check: DraftCheck): Sentence[] {
  return (['expectedChanged', 'expectedDeleted', 'protectedPaths', 'allowedPaths'] as const).flatMap((name) => { const items = list(check, name); return items.length === 0 ? [] : [tell(name, { paths: name === 'protectedPaths' ? anyOf(items) : allOf(items) })]; });
}

function ofItems(check: DraftCheck): Sentence[] {
  const items = (check.fields.items as DraftItem[] | undefined) ?? [], traps = (check.fields.distractors as DraftItem[] | undefined) ?? [], review = check.fields.review as DraftReview | undefined;
  const names = (all: readonly DraftItem[]): Part => ({ and: all.filter((x) => x.id.trim() !== '').map((x) => quote(x.id)) });
  if (review) {
    const scores = REVIEW_MEASURES.filter((m) => (review.scores ?? REVIEW_MEASURES).includes(m)), allowed = num(review.maxFalsePositives) ?? 0;
    return [
      items.length === 0 ? tell('reviewClean') : tell('reviewItems', { count: items.length, items: names(items) }),
      ...(scores.includes('location') && items.some((x) => x.locations.length > 0) ? [tell('reviewLocation')] : []),
      ...(scores.includes('precision') ? [allowed === 0 ? tell('reviewPrecision') : tell('reviewPrecisionSome', { count: allowed })] : []),
      ...(scores.includes('verdict') ? [tell('reviewVerdict')] : []),
    ];
  }
  const phrase = text(check, 'phrase'), not = text(check, 'mustNotPhrase');
  return [
    ...(items.length > 0 ? [tell('findItems', { count: items.length, items: names(items) })] : []), ...(traps.length > 0 ? [tell('avoidItems', { count: traps.length, items: names(traps) })] : []),
    ...(phrase === '' ? [] : [tell('mustClaim', { list: claim(phrase) })]), ...(not === '' ? [] : [tell('mustNotClaim', { list: claim(not) })]), ...ofCondition(check, 'finalMessageMustMention'),
  ];
}

function ofChecker(check: DraftCheck): Sentence[] {
  const name = text(check, 'checker');
  if (name === 'csvRoundTrip') { const grid = readGrid(argument(check, 'expected')); return [grid ? tell('csvRows', { count: Math.max(0, grid.length - 1), columns: allOf(grid[0] ?? []) }) : tell('csvRoundTrip')]; }
  if (name === 'quotesVerbatim') return [tell(name, { count: num(argument(check, 'minQuotes')) ?? 1 })];
  if (name === 'numbersInSource') { const more = argument(check, 'allow').split(',').map((x) => x.trim()).filter((x) => x !== ''); return [more.length > 0 ? tell('numbersInSourceOr', { numbers: anyOf(more) }) : tell(name)]; }
  if (name === 'pathsExist') { const wanted = argument(check, 'expected'), tag = argument(check, 'answerTag'); return [tell(name), ...(wanted === '' ? [] : [tag === '' ? tell('finalMessageMustMention', { texts: keyword(wanted) }) : tell('answerIs', { tag: quote(tag), answers: quote(wanted) })])]; }
  return name === '' ? [] : [tell('custom', { name: quote(name) })];
}

/** What a check asks for, one sentence for each condition. Empty while something needed is missing. */
export function sentencesOf(grader: Pick<DraftGrader, 'type' | 'allowFence'>, check: DraftCheck | null): Sentence[] {
  if (grader.type === 'jsonSchema') return [tell(grader.allowFence ? 'jsonDataFenced' : 'jsonData')];
  if (!check || !kindOf(grader.type, check)) return [tell('unknown', { name: quote(grader.type) })];
  const tag = quote(text(check, 'answerTag') || 'ANSWER'), expected = list(check, 'expected');
  switch (grader.type) {
    case 'constraints': return ofRule(check);
    case 'exactAnswer': return expected.length === 0 ? [] : [tell('answerIs', { tag, answers: anyOf(expected) })];
    case 'numeric': {
      const wanted = number(check, 'expectedNumber'), by = number(check, 'tolerance'), ratio = number(check, 'relativeTolerance'), unit = text(check, 'unit');
      if (wanted === null) return [];
      return [by && ratio ? tell('numberBoth', { tag, number: wanted, by, percent: { percent: ratio } }) : by ? tell('numberAbout', { tag, number: wanted, by }) : ratio ? tell('numberPercent', { tag, number: wanted, percent: { percent: ratio } }) : tell('numberIs', { tag, number: wanted }), ...(unit === '' ? [] : [tell('unit', { unit: quote(unit) })])];
    }
    case 'consistency': return [tell(check.fields.compareSessions === true ? 'sessionsAgree' : 'answersAgree', { tag }), ...(expected.length > 0 ? [tell('commonAnswer', { answers: anyOf(expected) })] : [])];
    case 'calibration': {
      const parts = { tag, confidence: quote(text(check, 'confidenceTag') || 'CONFIDENCE') };
      return check.fields.answerable === false ? [tell('confidenceUnknown', parts)] : expected.length === 0 ? [] : [tell('confidence', { ...parts, answers: anyOf(expected) })];
    }
    case 'diff': return check.fields.expectedText !== undefined ? (text(check, 'expectedText') === '' ? [] : [tell('wholeText')]) : ofFiles(check);
    case 'seededSet': return ofItems(check);
    case 'transcript': return CALL_FIELDS.flatMap((name) => ofCondition(check, name));
    case 'checker': return ofChecker(check);
    default: return text(check, 'criterion') === '' ? [] : [tell('rubric', { criterion: text(check, 'criterion') })];
  }
}
