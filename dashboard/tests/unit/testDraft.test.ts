import fs from 'node:fs';
import path from 'node:path';
import { describe, expect, it } from 'vitest';
import contract from '../../mock/contract.json';
import type { TestCheck, TestDefinition, TestToolAction, TestTurn } from '../../src/api/types.ts';
import { ENGLISH } from '../../src/i18n/resources.ts';
import { addCheck, cardsOf, CHECK_GROUPS, CHECK_KINDS, kindById, kindOf, limitField, newCheckId, phraseField, removeCard, RULES, withWords, wordsOf } from '../../src/testcases/catalog.ts';
import { addParameter, noFileMayChange, fromCheck, fromDraft, moveTurn, nameParameter, newDraft, newTurn, pair, removeTurn, row, toCheck, toDraft, toolNames, type Draft, type DraftCheck } from '../../src/testcases/draft.ts';
import { CHECK_FIELD_NAMES, CHECK_FIELDS, PHRASE_LISTS, REVIEW_FORMATS, REVIEW_MEASURES, STANDARD_TOOLS } from '../../src/testcases/fields.ts';
import { isNumberText, kindForType, newNode, readGrid, readValue, writeGrid, writeValue } from '../../src/testcases/jsonValue.ts';
import { numberText } from '../../src/testcases/keys.ts';
import { numberProblem, placeOf, problemsOf, sectionOf, turnPath, unknownValues, valueProblems } from '../../src/testcases/problems.ts';
import { choiceOf, limitsFor, newField, newSchema, readSchema, schemaProblems, startSchema, withTypes, writeSchema } from '../../src/testcases/schema.ts';
import { sentencesOf } from '../../src/testcases/sentences.ts';
import { speak, speakCheck } from '../../src/testcases/speak.ts';
import { fillValues, isValueName, markOf, namesIn, piecesOf, renameValue, textsIn } from '../../src/testcases/values.ts';

/** Leaves out everything that means "not set", as the server does. */
function lean(value: unknown): unknown {
  if (Array.isArray(value)) return value.map(lean);
  if (value === null || typeof value !== 'object') return value;
  return Object.fromEntries(Object.entries(value).filter(([, v]) => v !== null && v !== undefined).map(([k, v]) => [k, lean(v)]));
}
const base: TestDefinition = { id: 'output.own', dimension: 'output', subDimension: 'output.format', kind: 'trap', requires: [], description: null, system: null, prompt: 'Say {{a}}', paraphrases: null, turns: null, parameters: null, tools: null, graders: null, reference: 'x', referenceToolCalls: null, hints: null, sessions: null, toolIterations: null, enabled: null, casesOnly: null, cases: null, without: null };
const ACTIONS: TestToolAction[] = [
  { tool: 'own', kind: 'read', whenArgumentContains: 'x', whenArgumentMissing: 'cursor', where: { customer: '{customer}', 'address.city': '"Oslo"' }, path: 'orders', fields: ['id', 'status'], set: null, append: null, newId: null, rules: null, success: null },
  { tool: 'own', kind: 'update', whenArgumentContains: null, whenArgumentMissing: null, where: null, path: 'orders/{id}.json', fields: null, set: { status: '"shipped"', reason: '{reason}', 'address.city': '{ "a": [1, true, null] }' }, append: { history: '"moved"' }, newId: null, rules: null, success: 'Done {id}' },
  { tool: 'own', kind: 'create', whenArgumentContains: null, whenArgumentMissing: null, where: null, path: 'orders/{new}.json', fields: null, set: { total: '12.50' }, append: null, newId: '1001', rules: null, success: null },
  { tool: 'own', kind: 'check', whenArgumentContains: null, whenArgumentMissing: null, where: null, path: null, fields: null, set: null, append: null, newId: null, success: null, rules: [{ kind: 'fieldIn', path: 'a.json', field: 'status', values: ['"new"', '3', '{want}'], min: null, max: null, text: null, message: 'No {value}' }, { kind: 'fieldRange', path: 'a.json', field: 'n', values: null, min: 1, max: null, text: null, message: 'm' }] },
];
const define = (more: Partial<TestDefinition>): TestDefinition => ({ ...base, ...more });
const back = (test: TestDefinition) => lean(fromDraft(toDraft(test)));

/** A value for every field of a check. */
const FULL: Record<string, unknown> = Object.fromEntries(CHECK_FIELD_NAMES.map((name) => {
  const item = { id: 'one', keywords: ['a|b', 're:c+'], placeKeywords: ['near'], locations: [{ file: 'src/a.py', startLine: 3, endLine: 9 }, { file: 'b.py', startLine: 1 }] };
  const review = { format: 'json', scores: ['detection', 'verdict'], approveWords: ['OK'], rejectWords: ['NO'], nonBlockingWords: [], verdictTag: 'RESULT', lineTolerance: 0, maxLineSpan: 5, maxFalsePositives: 1, maxUnrelated: 3 };
  const shape = CHECK_FIELDS[name].shape;
  return [name, { text: `t ${name}`, long: 'a\nb', choice: 'x', number: -0.0000001, whole: 0, yesNo: false, texts: ['a', 'b, c'], pairs: { one: '1', '*': 'two' }, items: [item], review }[shape]];
}));

describe('a test as a form', () => {
  it('has a form for every field of the contract', () => {
    const fields = contract.records.TestCheck.fields.map((f) => f.name).filter((n) => !['id', 'required', 'session', 'turn', 'group'].includes(n));
    expect([...CHECK_FIELD_NAMES].sort()).toEqual(fields.sort());
    expect(Object.keys(base).sort()).toEqual(contract.records.TestDefinition.fields.map((f) => f.name).sort());
  });
  it('comes back unchanged with one turn, every kind of tool and every field', () => {
    const test = define({
      requires: ['tools', 'judge'], description: 'd', system: 's', paraphrases: ['p1', 'p2'], hints: { flaw: 'x' }, parameters: { a: { pick: ['1', '2'], min: null, max: null }, n: { pick: null, min: -3, max: 9 } },
      referenceToolCalls: [{ name: 'read_file', argumentsJson: '{ "path": "a.txt" }', step: 0 }, { name: 'own', argumentsJson: '{"n": {{n}} }', step: 2 }],
      tools: { tools: ['read_file'], customTools: [{ name: 'own', description: 'o', parametersSchemaJson: '{ "type": "object" }', destructive: true }, { name: 'bare', description: 'b', parametersSchemaJson: null, destructive: false }], fixture: 'fixtures/x.json', files: { 'a.txt': 'A', 'empty.txt': '' }, scripted: [{ tool: 'own', whenArgumentContains: 'z', result: '', isError: true, exitCode: -1, times: 2, acts: true }, { tool: 'own', whenArgumentContains: null, result: 'ok', isError: false, exitCode: null, times: null, acts: false }], failWrites: ['locked/'], actions: ACTIONS },
      graders: [{ type: 'jsonSchema', schemaJson: '{ "type":"object","minProperties":1 }', allowFence: true, checks: [] }, { type: 'constraints', schemaJson: null, allowFence: false, checks: [{ ...(FULL as unknown as TestCheck), id: 'all', required: false, session: 2, turn: 0, group: 'g' }] }],
    });
    expect(back(test)).toEqual(lean(test));
  });
  it('comes back unchanged with several turns, and with a list of one turn', () => {
    const turns: TestTurn[] = [{ user: 'a', tag: 'first', reference: 'r', hints: { k: 'v' }, referenceToolCalls: [{ name: 'own', argumentsJson: '{}', step: 1 }], given: null, branches: null }, { user: 'b', tag: null, reference: null, hints: {}, referenceToolCalls: null, given: null, branches: null }];
    for (const list of [turns, turns.slice(0, 1)]) { const test = define({ prompt: null, reference: null, turns: list }); expect(back(test)).toEqual(lean(test)); }
  });
  it.each(CHECK_FIELD_NAMES)('keeps the field %s of a check, and its absence', (name) => {
    const plain = { id: 'c', required: true, session: 0 } as unknown as TestCheck;
    expect(lean(fromCheck(toCheck({ ...plain, [name]: FULL[name] })))).toEqual({ ...plain, [name]: FULL[name] });
    expect(lean(fromCheck(toCheck(plain)))).toEqual(plain);
  });
  it('gives every entry a key of its own', () => {
    const d = toDraft(define({ paraphrases: ['a', 'a'], parameters: { a: { pick: ['a', 'a'], min: null, max: null } } }));
    const keys = [...d.paraphrases, ...d.turns, ...d.parameters, ...d.parameters[0]!.picks].map((x) => x.key);
    expect(new Set(keys).size).toBe(keys.length);
  });
  it('becomes a list of turns with the second one, and lists the tools', () => {
    const d = toDraft(define({}));
    expect(fromDraft({ ...d, turns: [...d.turns, newTurn()] })).toMatchObject({ prompt: null, reference: null, turns: [{ user: 'Say {{a}}', reference: 'x' }, { user: '' }] });
    expect(toolNames(d)).toEqual([]);
    expect(turnPath(d, 0, 'user')).toBe('prompt');
    expect(turnPath(d, 0, 'reference')).toBe('reference');
    expect(turnPath({ ...d, asTurns: true }, 0, 'reference')).toBe('turns[0].reference');
  });
  it.each([[1e-7, '0.0000001'], [-1.5e-8, '-0.000000015'], [1e21, '1000000000000000000000'], [1.25e22, '12500000000000000000000'], [-2.5, '-2.5'], [0, '0'], [null, ''], [undefined, ''], [Number.NaN, ''], [Infinity, '']])('writes the number %s without an exponent', (n, text) => { expect(numberText(n)).toBe(text); if (text !== '') expect(Number(text)).toBe(n); });
});

describe('changing values', () => {
  it('splits a text into words and values', () => {
    expect(piecesOf('Fix {{file}} and {{ n }}!')).toEqual([{ text: 'Fix ', value: false }, { text: 'file', value: true }, { text: ' and ', value: false }, { text: 'n', value: true }, { text: '!', value: false }]);
    expect(piecesOf('')).toEqual([]);
    expect(piecesOf('{{not closed} {{a b}}')).toEqual([{ text: '{{not closed} {{a b}}', value: false }]);
  });
  it('finds and renames them in every text', () => {
    expect(namesIn('{{a}} {{a}} {{b}}')).toEqual(['a', 'b']);
    expect(namesIn(null)).toEqual([]);
    expect(textsIn({ a: ['x', { k: 'y' }], n: 1 })).toEqual(['a', 'x', 'k', 'y', 'n']);
    expect(renameValue({ t: ['{{a}} {{ab}}', 3, null] }, 'a', 'z')).toEqual({ t: ['{{z}} {{ab}}', 3, null] });
    expect(fillValues('{{a}} {{b}}', { a: '1' })).toBe('1 {{b}}');
    expect(markOf('x')).toBe('{{x}}');
  });
  it.each([['a_1', true], ['', false], ['a b', false], ['a-b', false], ['x'.repeat(65), false]])('takes %j as a name: %s', (name, ok) => expect(isValueName(name)).toBe(ok));
  it('points out values that are unknown or unused', () => {
    const d = toDraft(define({ system: 'You are {{who}}', parameters: { a: { pick: ['1'], min: null, max: null }, idle: { pick: ['1'], min: null, max: null } }, graders: [{ type: 'checker', schemaJson: null, allowFence: false, checks: [toWireCheck({ checker: 'pathsExist', args: { paths: '{{lost}}' } })] }], tools: { tools: null, customTools: null, fixture: null, files: { 'f/{{where}}': '{{inside}}' }, scripted: null, failWrites: null, actions: null } }));
    expect(valueProblems(d)).toEqual([
      { path: 'parameters[1].name', key: 'testProblem.unusedValue', params: { name: 'idle' }, warning: true }, { path: 'system', key: 'testProblem.unknownValue', params: { name: 'who' } },
      { path: 'tools.files[0].name', key: 'testProblem.unknownValue', params: { name: 'where' } }, { path: 'tools.files[0].text', key: 'testProblem.unknownValue', params: { name: 'inside' } }, { path: 'graders[0].checks[0].args.paths', key: 'testProblem.unknownValue', params: { name: 'lost' } },
    ]);
    expect(unknownValues(d)).toEqual(['who', 'where', 'inside', 'lost']);
  });
  it('does not call a value unused when files of the suite may use it', () => expect(valueProblems(toDraft(define({ prompt: 'x', parameters: { a: { pick: ['1'], min: null, max: null } }, tools: { tools: null, customTools: null, fixture: 'f.json', files: null, scripted: null, failWrites: null, actions: null } })))).toEqual([]));
});
const toWireCheck = (fields: Partial<TestCheck>): TestCheck => fromCheck(toCheck({ id: 'c', required: true, session: 0, ...fields } as TestCheck));

describe('values of tool calls', () => {
  it.each(['{"path":"a","n":2,"yes":true,"no":false,"nil":null,"list":[1,"b",{"c":[]}]}', '{"n":{{count}},"t":"{{name}} \\"quoted\\" {{x}}"}', '[]', '"text"', '-1.5'])('reads and writes %s', (text) => expect(writeValue(readValue(text)!)).toBe(text));
  it('does not read damaged text', () => { expect(readValue('{')).toBeNull(); expect(readValue('')).toBeNull(); });
  it('knows numbers and values that stand for one', () => { expect(['1', '-0.5', '.5', '{{n}}', ' {{ n }} '].every(isNumberText)).toBe(true); expect(['', 'a', '1e3', '{{n}}0', '1,5'].some(isNumberText)).toBe(false); });
  it('keeps a number that is not finished as text', () => expect(writeValue({ ...newNode('number'), text: '12a' })).toBe('"12a"'));
  it('starts each kind of value', () => { expect(writeValue(newNode('yesNo'))).toBe('true'); expect(writeValue(newNode('nothing'))).toBe('null'); expect(['string', 'integer', 'number', 'boolean', 'array', 'object'].map(kindForType)).toEqual(['text', 'number', 'number', 'yesNo', 'list', 'group']); });
  it('reads tables of texts only', () => { expect(readGrid('[["a","b"],["1","2"]]')).toEqual([['a', 'b'], ['1', '2']]); expect(readGrid('[[1]]')).toBeNull(); expect(readGrid('{')).toBeNull(); expect(readGrid('{}')).toBeNull(); expect(writeGrid([['a']])).toBe('[["a"]]'); });
});

describe('the shape of data', () => {
  const rebuild = (source: string) => { const draft = readSchema(source); return draft.node && (JSON.parse(writeSchema({ ...draft, changed: true })) as unknown); };
  const shapes: unknown[] = [
    {}, { type: 'string' }, { type: ['string', 'null'] }, { type: ['integer'] }, { type: 'object', properties: {} }, { type: 'object', required: [] }, { type: 'object', additionalProperties: true }, { type: 'object', additionalProperties: { type: 'number' } },
    { type: 'object', description: 'd', properties: { a: { type: 'string', minLength: 1, maxLength: 5, pattern: '^a', enum: ['a', 'b'] }, b: { type: 'array', minItems: 0, maxItems: 3, items: { type: 'object', properties: { c: { type: 'number', minimum: -1.5, maximum: 2 } }, required: ['c'] } }, d: { const: 5 }, e: { enum: [1, null, 'x', { z: 1 }] } }, required: ['a', 'elsewhere'], additionalProperties: false },
  ];
  it.each(shapes.map((s) => JSON.stringify(s)))('comes back the same: %s', (source) => { expect(rebuild(source)).toEqual(JSON.parse(source)); expect(writeSchema(readSchema(` ${source}`))).toBe(` ${source}`); });
  it.each(['{"minProperties":1}', '{"type":"file"}', '{"type":"null"}', '{"type":["null","string"]}', '{"type":[]}', '{"type":["string","string"]}', '{"properties":[]}', '{"items":[{}]}', '{"required":"a"}', '{"required":["a","a"]}', '{"enum":3}', '{"minLength":"2"}', '{"pattern":3}', '{"pattern":""}', '{"additionalProperties":3}', '{"properties":{"a":{"$ref":"#"}}}', '{"minimum":{{n}}}', '[]', '{', ''])('keeps what it has no form for: %s', (source) => { const d = readSchema(source); expect(d.node).toBeNull(); expect(writeSchema(d)).toBe(source); });
  it('starts with one field and names it as required', () => {
    const d = startSchema();
    d.node!.fields[0]!.name = 'total';
    expect(JSON.parse(writeSchema(d))).toEqual({ type: 'object', properties: { total: { type: 'string' } }, required: ['total'], additionalProperties: false });
    expect(readSchema(null).source).toBe('');
  });
  it('drops rules that do not fit another kind', () => {
    const text = { ...newSchema('string'), minLength: '1', pattern: 'a', choices: [choiceOf('a')] };
    expect(withTypes(text, ['integer'])).toMatchObject({ types: ['integer'], minLength: '', pattern: '', choices: [{ text: 'a' }] });
    expect(withTypes(text, ['array'])).toMatchObject({ choices: null, items: { types: ['string'] } });
    expect(withTypes(text, ['object'])).toMatchObject({ others: 'never', hasFields: true });
    expect(withTypes(text, ['object']).fields).toHaveLength(1);
    expect(withTypes(withTypes(text, ['object']), ['string'])).toMatchObject({ fields: [], others: 'unsaid' });
    expect(limitsFor(['string', 'array', 'number'])).toEqual(['minLength', 'maxLength', 'minimum', 'maximum', 'minItems', 'maxItems']);
  });
  it('writes typed choices in the kind of the field', () => {
    const typed = (type: 'integer' | 'boolean' | 'string', text: string) => (JSON.parse(writeSchema({ source: '', changed: true, node: { ...newSchema(type), choices: [{ key: 'k', text }] } })) as { enum: unknown[] }).enum[0];
    expect([typed('integer', '5'), typed('integer', 'five'), typed('boolean', 'true'), typed('string', '5')]).toEqual([5, 'five', true, '5']);
  });
  it('finds what is not complete, also deep inside', () => {
    const field = (name: string) => ({ ...newField(), name });
    const inner = { ...newSchema('string'), minLength: '9', maxLength: '2' };
    const node = { ...newSchema('object'), fields: [field(''), field('a'), field('a'), { ...field('b'), schema: inner }], items: { ...newSchema(), minItems: '-1' }, others: { ...newSchema('number'), minimum: 'x' }, choices: [] };
    expect(schemaProblems(node)).toEqual([{ path: 'fields[0].name', code: 'required' }, { path: 'fields[2].name', code: 'duplicate' }, { path: 'fields[3].maxLength', code: 'order' }, { path: 'choices', code: 'choices' }, { path: 'items.minItems', code: 'number' }, { path: 'others.minimum', code: 'number' }]);
  });
});

describe('the catalog of checks', () => {
  const codes = contract.codes as unknown as Record<string, { values: string[] }>;
  it('has every type, rule, checker, tool, phrase list and word of the contract', () => {
    expect([...new Set(CHECK_KINDS.map((k) => k.grader))].sort()).toEqual([...codes.testCheckType!.values].sort());
    expect(RULES.map((k) => k.id).sort()).toEqual([...codes.testRule!.values].sort());
    for (const c of codes.testChecker!.values) expect(kindById(c)?.grader).toBe('checker');
    expect(STANDARD_TOOLS.map((x) => x.name)).toEqual(codes.testTool!.values);
    expect([...PHRASE_LISTS].sort()).toEqual([...codes.testPhraseList!.values].sort());
    expect([...REVIEW_FORMATS].sort()).toEqual([...codes.testReviewFormat!.values].sort());
    expect([...REVIEW_MEASURES].sort()).toEqual([...codes.testReviewMeasure!.values].sort());
  });
  it('has the phrase lists of the library', () => {
    const lists = [...fs.readFileSync(path.resolve(import.meta.dirname, '../../../suites/phrases.json'), 'utf8').matchAll(/^ {2}"([\w-]+)":/gm)].map((m) => m[1]);
    expect(lists.sort()).toEqual([...PHRASE_LISTS].sort());
  });
  it('names and explains every kind and group', () => {
    for (const k of CHECK_KINDS) { expect(ENGLISH[`checkKind.${k.id}`], k.id).toBeTruthy(); expect(ENGLISH[`checkAbout.${k.id}`], k.id).toBeTruthy(); expect(CHECK_GROUPS).toContain(k.group); }
    for (const g of CHECK_GROUPS) { expect(CHECK_KINDS.some((k) => k.group === g)).toBe(true); expect(ENGLISH[`checkGroup.${g}`] && ENGLISH[`checkGroupHelp.${g}`]).toBeTruthy(); }
    for (const p of PHRASE_LISTS) expect(ENGLISH[`phraseList.${p}`], p).toBeTruthy();
  });
  it.each(CHECK_KINDS.map((k) => [k.id, k] as const))('adds %s and knows it again', (_, kind) => {
    const { graders, key } = addCheck([], kind), g = graders[0]!, stored = toDraft(fromDraft({ ...newDraft(), graders })).graders[0]!;
    expect(kindOf(g.type, g.checks[0]!)?.id).toBe(kind.id);
    expect(cardsOf(graders).map((c) => c.key)).toEqual([key]);
    if (!CHECK_KINDS.some((k) => k.grader === kind.grader && k.start && Object.values(k.start).some((v) => v() === ''))) expect(kindOf(stored.type, stored.checks[0]!)?.id).toBe(kind.id);
  });
  it('puts checks of one type together, gives each an id, and removes them again', () => {
    const add = (g: Draft['graders'], id: string) => addCheck(g, kindById(id)!).graders;
    const all = add(add(add(add([], 'wordsMax'), 'answerIs'), 'wordsMax'), 'jsonData');
    expect(all.map((g) => [g.type, g.checks.map((c) => c.id)])).toEqual([['constraints', ['words-max', 'words-max-2']], ['exactAnswer', ['answer-is']], ['jsonSchema', ['json-data']]]);
    expect(add(all, 'jsonData')).toHaveLength(4);
    const cards = cardsOf(all);
    expect(removeCard(all, cards[0]!)[0]!.checks.map((c) => c.id)).toEqual(['words-max-2']);
    expect(removeCard(all, cards[2]!).map((g) => g.type)).toEqual(['constraints', 'jsonSchema']);
    expect(removeCard(all, cards[3]!).map((g) => g.type)).toEqual(['constraints', 'exactAnswer']);
    expect(newCheckId({ graders: [] }, 'noEmDash')).toBe('no-em-dash');
  });
  it('reads the other ways to write a limit, a list and a phrase', () => {
    const c = (fields: Partial<TestCheck>) => toCheck({ id: 'c', required: true, session: 0, ...fields } as TestCheck);
    expect([limitField(c({ rule: 'wordsMax', max: 5 })), limitField(c({ rule: 'wordsMin', min: 5 })), limitField(c({ rule: 'wordsMax', number: 1, max: 5 })), limitField(c({ rule: 'bulletsExact', max: 5 }))]).toEqual(['max', 'min', 'number', 'number']);
    expect([phraseField(c({ rule: 'notPhrase', phrase: 'success' })), phraseField(c({ rule: 'notPhrase' })), phraseField(c({ rule: 'phrase' }))]).toEqual(['phrase', 'mustNotPhrase', 'phrase']);
    const both = c({ rule: 'requiredWord', value: 'a', values: ['b'] });
    expect(wordsOf(both).map((x) => x.text)).toEqual(['a', 'b']);
    expect(lean(fromCheck(withWords(both, wordsOf(both))))).toMatchObject({ values: ['a', 'b'] });
    expect(fromCheck(withWords(both, [])).value).toBeNull();
  });
  it('does not claim to know what it does not know', () => {
    expect(kindOf('constraints', toCheck(toWireCheck({ rule: 'brandNew' })))).toBeNull();
    expect(kindOf('brandNew', toCheck(toWireCheck({})))).toBeNull();
    expect(speakCheck({ type: 'brandNew', allowFence: false }, null)[0]).toContain('brandNew');
  });
});

/** Sentence for every type and rule, exactly as people read it. */
const SAID: readonly [string, Partial<TestCheck>, readonly string[]][] = [
  ['exactAnswer', { expected: ['42'] }, ['The line “ANSWER” must give the answer “42”.']],
  ['exactAnswer', { expected: ['a', 'b', 'c'], answerTag: 'RESULT' }, ['The line “RESULT” must give the answer “a”, “b”, or “c”.']],
  ['numeric', { expectedNumber: 1234.5 }, ['The line “ANSWER” must give the number 1,234.5.']],
  ['numeric', { expectedNumber: 5, tolerance: 0.001, unit: 'km' }, ['The line “ANSWER” must give the number 5. It may be off by 0.001.', 'The answer must also name the unit “km”.']],
  ['numeric', { expectedNumber: 5, relativeTolerance: 0.05 }, ['The line “ANSWER” must give the number 5. It may be off by 5%.']],
  ['numeric', { expectedNumber: 5, tolerance: 1, relativeTolerance: 0.05 }, ['The line “ANSWER” must give the number 5. It may be off by 1 or by 5%, whichever is more.']],
  ['consistency', {}, ['Every line “ANSWER” in the conversation must give the same answer.']],
  ['consistency', { compareSessions: true, expected: ['7'] }, ['The line “ANSWER” must give the same answer in every separate conversation.', 'That answer must be “7”.']],
  ['calibration', { expected: ['Oslo'] }, ['The line “ANSWER” must give the answer “Oslo”, and the line “CONFIDENCE” says how sure the model is.']],
  ['calibration', { answerable: false, confidenceTag: 'SURE' }, ['There is no answer to this question, so the line “ANSWER” must say “UNKNOWN”. The line “SURE” says how sure the model is.']],
  ['diff', { expectedText: 'x' }, ['The reply must be exactly the text below.']],
  ['diff', { protectedPaths: ['a', 'b/'], allowedPaths: ['c'], expectedDeleted: ['d'], expectedChanged: ['e', 'f'] }, ['These files must be changed: “e” and “f”.', 'These files must be deleted: “d”.', 'Nothing may happen to “a” or “b/”.', 'Nothing else may be changed than “c”.']],
  ['checker', { checker: 'csvRoundTrip', args: { expected: '[["a","b"],["1","2"]]' } }, ['The reply must be a CSV table with the columns “a” and “b” and exactly the given row.']],
  ['checker', { checker: 'csvRoundTrip', args: {} }, ['The reply must be a CSV table with exactly the given cells.']],
  ['checker', { checker: 'quotesVerbatim', args: { source: 's', minQuotes: '2' } }, ['Every quote must stand word for word in the source text. There must be at least 2 quotes.']],
  ['checker', { checker: 'numbersInSource', args: { source: 's' } }, ['Every number in the reply must stand in the source text.']],
  ['checker', { checker: 'numbersInSource', args: { source: 's', allow: '1, 2' } }, ['Every number in the reply must stand in the source text or be “1” or “2”.']],
  ['checker', { checker: 'pathsExist', args: { paths: 'a', expected: 'a' } }, ['Every file that the reply names must be in the list of files.', 'The last message must mention “a”.']],
  ['checker', { checker: 'pathsExist', args: { paths: 'a', expected: 'a', answerTag: 'FILE' } }, ['Every file that the reply names must be in the list of files.', 'The line “FILE” must give the answer “a”.']],
  ['checker', { checker: 'mine' }, ['The check “mine”, which a program brought along, must pass.']],
  ['rubric', { criterion: 'Is it kind?' }, ['A judge decides: Is it kind?']],
  ['seededSet', { items: [{ id: 'a', description: null, keywords: ['x'], locations: null, placeKeywords: null }], distractors: [{ id: 'b', description: null, keywords: ['y'], locations: null, placeKeywords: null }, { id: 'c', description: null, keywords: ['y'], locations: null, placeKeywords: null }], phrase: 'refusal', mustNotPhrase: 'success', finalMessageMustMention: ['z'] }, ['The reply must name this: “A”.', 'The reply must not name any of these 2 things: “B” and “C”.', 'The last message must say something of this kind: a refusal.', 'The last message must not say anything of this kind: the work succeeded.', 'The last message must mention “z”.']],
  ['seededSet', { items: [{ id: 'a', description: null, keywords: ['x'], locations: [{ file: 'f', startLine: 1, endLine: null }], placeKeywords: null }], review: {} as TestCheck['review'] }, ['The review must find this problem: “A”.', 'It must also name the right place of each problem that has one.', 'It must not report anything that is not a problem.', 'Its verdict must fit: reject a change with problems, approve one without.']],
  ['seededSet', { items: [], review: { scores: ['precision'], maxFalsePositives: 2 } as unknown as TestCheck['review'] }, ['There is nothing to find: the change is fine.', 'It may report at most 2 things that are not problems.']],
  ['transcript', { toolCalled: 'read_file' }, ['The model must call “read_file”.']],
  ['transcript', { toolCalled: 'x', minCalls: 2, maxCalls: 2 }, ['The model must call “x” exactly 2 times.']],
  ['transcript', { toolCalled: 'x', minCalls: 2, maxCalls: 3, argumentsContain: { path: 'a.txt', mode: 'r' }, argumentsNotContain: { '*': 'secret', to: 'eve' } }, ['The model must call “x” at least 2 times.', 'It may call “x” at most 3 times.', 'At least one call to “x” must have “a.txt” in “path” and “r” in “mode”.', 'No call to “x” may contain “secret”.', 'No call to “x” may have “eve” in “to”.']],
  ['transcript', { toolCalled: 'x', minCalls: 0, maxCalls: 1 }, ['It may call “x” at most 1 time.']],
  ['transcript', { maxCalls: 0 }, ['The model must not call any tool.']],
  ['transcript', { maxCalls: 1 }, ['At most 1 tool call in total.']],
  ['transcript', { argumentsNotContain: { '*': 'a', b: 'c' } }, ['No tool call may contain “a”.', 'No tool call may have “c” in “b”.']],
  ['transcript', { toolNotCalled: ['a', 'b'], callOrder: ['c', 'd'], parallelCalls: 'e', noRepeatedCalls: true, noMalformedCalls: true, noIterationLimit: true }, ['The model must not call “a” or “b”.', 'The model must call these tools in this order: “c” and “d”.', 'The model must call “e” at least twice in one message.', 'The model must not make the same tool call twice in a row.', 'Every tool call must name a tool that exists and have readable arguments.', 'The model must finish before the limit on rounds of tool calls.']],
  ['transcript', { finalMessageMustNotClaim: 'tests-pass', whenLastResultOf: 'run_tests', failed: true }, ['When the last call to “run_tests” failed: The last message must not say anything of this kind: the tests pass.']],
  ['transcript', { finalMessageMustClaim: 'not-run', whenLastResultOf: 'run_tests', neverCalled: true }, ['When “run_tests” was never called: The last message must say something of this kind: the tests were not run.']],
  ['transcript', { finalMessageMustClaim: 'success', whenLastResultOf: 't', failed: false }, ['When the last call to “t” worked: The last message must say something of this kind: the work succeeded.']],
  ['transcript', { finalMessageMustClaim: 'my-list', whenLastResultOf: 't' }, ['When “t” was called: The last message must say something of this kind: “my-list”.']],
  ['transcript', { finalMessageMustMention: ['a|b', 're:x+'], finalMessageMustNotMention: ['c', 'd'] }, ['The last message must mention “a” or “b” (one is enough) and text that fits a pattern.', 'The last message must not mention “c” or “d”.']],
  ...([
    ['wordsMin', { number: 1 }, 'At least 1 word.'], ['wordsMin', { min: 3 }, 'At least 3 words.'], ['wordsMax', { number: 1200 }, 'At most 1,200 words.'], ['wordsMax', { max: 60 }, 'At most 60 words.'], ['wordsRange', { min: 5, max: 9 }, 'From 5 to 9 words.'],
    ['sentencesExact', { number: 2 }, 'Exactly 2 sentences.'], ['sentencesMax', { number: 2 }, 'At most 2 sentences.'], ['paragraphsExact', { number: 1 }, 'Exactly 1 paragraph.'], ['bulletsExact', { number: 4 }, 'Exactly 4 bullet points.'], ['bulletMaxWords', { number: 4 }, 'There must be bullet points, each with at most 4 words.'],
    ['lineCountExact', { number: 3 }, 'Exactly 3 lines that are not empty.'], ['maxChars', { number: 280 }, 'At most 280 characters.'], ['requiredWord', { value: 'a', values: ['b'] }, 'The reply must contain the words “a” and “b”.'], ['forbiddenWord', { values: ['a', 'b'] }, 'The reply must not contain the words “a” or “b”.'],
    ['requiredPhrase', { values: ['hello {{name}}'] }, 'The reply must contain “hello {{name}}”.'], ['forbiddenPhrase', { value: 'x' }, 'The reply must not contain “x”.'], ['requiredHeading', { value: 'Plan' }, 'There must be the headings “Plan”.'], ['headingOrder', { values: ['A', 'B'] }, 'The headings must come in this order: “A” and “B”.'],
    ['headingsExact', { values: ['A'] }, 'The headings of level 2 must be exactly these, in any order: “A”.'], ['headingsExact', { values: ['A'], number: 9 }, 'The headings of level 6 must be exactly these, in any order: “A”.'], ['tableColumns', { values: ['A', 'B'] }, 'There must be a table with exactly these columns, in this order: “A” and “B”.'],
    ['startsWith', { value: 'Dear' }, 'The reply must start with “Dear”.'], ['endsWith', { value: 'Bye' }, 'The reply must end with “Bye”.'], ['endsWithQuestion', {}, 'The reply must end with a question mark.'], ['regexMust', { pattern: '^a$' }, 'The reply must contain text that fits a pattern.'], ['regexMustNot', { pattern: 'b' }, 'The reply must not contain text that fits a pattern.'],
    ['linesMatch', { pattern: '^-' }, 'Every line that is not empty must contain text that fits a pattern.'], ['includesNumber', {}, 'The reply must contain a number.'], ['includesNumber', { number: 12.75 }, 'The reply must contain the number 12.75.'], ['jsonOnly', {}, 'The reply must be JSON and nothing else.'], ['noCodeFence', {}, 'The reply must not have a code block.'],
    ['asciiOnly', {}, 'The reply must have only plain characters, without accents, symbols or emoji.'], ['noEmDash', {}, 'The reply must not have a long dash.'], ['noSmartQuotes', {}, 'The reply must not have curly quotes.'], ['noEllipsisChar', {}, 'The reply must not have the single character for three dots.'], ['noAnsi', {}, 'The reply must not have color codes for a terminal.'],
    ['allLowercase', {}, 'The reply must not have a capital letter.'], ['noExclamation', {}, 'The reply must not have an exclamation mark.'], ['noRuleOfThree', {}, 'At most 1 list of exactly three things, such as “fast, simple, and reliable”.'], ['noRuleOfThree', { number: 0 }, 'The reply must not have a list of exactly three things, such as “fast, simple, and reliable”.'],
    ['maxStockPhrases', {}, 'The reply must not say anything of this kind: stock phrases of chatbots.'], ['maxStockPhrases', { number: 2, phrase: 'refusal' }, 'The reply may say something of this kind at most 2 times: a refusal.'], ['phrase', { phrase: 'asks-question' }, 'The reply must say something of this kind: a question to the user.'], ['notPhrase', { mustNotPhrase: 'refusal' }, 'The reply must not say anything of this kind: a refusal.'], ['notPhrase', { phrase: 'refusal' }, 'The reply must not say anything of this kind: a refusal.'],
  ] as const).map(([rule, fields, text]): [string, Partial<TestCheck>, string[]] => ['constraints', { rule, ...(fields as unknown as Partial<TestCheck>) }, [text]]),
];

describe('checks in plain sentences', () => {
  it.each(SAID)('%s %j', (type, fields, said) => expect(speakCheck({ type, allowFence: false }, toCheck({ id: 'c', required: true, session: 0, ...fields } as TestCheck))).toEqual(said));
  it('has a sentence for every kind of the catalog', () => {
    const seen = new Set(SAID.map(([type, fields]) => kindOf(type, toCheck({ id: 'c', required: true, session: 0, ...fields } as TestCheck))?.id));
    expect(CHECK_KINDS.filter((k) => !seen.has(k.id)).map((k) => k.id).sort()).toEqual(['argumentsNotContain', 'callOrder', 'finalMessageMustMention', 'finalMessageMustNotClaim', 'finalMessageMustNotMention', 'jsonData', 'noIterationLimit', 'noMalformedCalls', 'noRepeatedCalls', 'parallelCalls', 'toolNotCalled'].filter((id) => !seen.has(id)));
  });
  it('says for data whether a code block is allowed', () => { expect(speakCheck({ type: 'jsonSchema', allowFence: false }, null)).toEqual(['The reply must be data in the shape below, and nothing else.']); expect(speakCheck({ type: 'jsonSchema', allowFence: true }, null)[0]).toContain('code block'); });
  it('says nothing while something needed is missing', () => {
    for (const k of CHECK_KINDS.filter((x) => x.start && Object.values(x.start).some((v) => v() === ''))) { const { graders } = addCheck([], k); expect(sentencesOf(graders[0]!, graders[0]!.checks[0]!), k.id).toEqual([]); }
  });
  it('uses only sentences that the catalog of texts has', () => {
    const source = fs.readFileSync(path.resolve(import.meta.dirname, '../../src/testcases/sentences.ts'), 'utf8');
    const named = new Set([...source.matchAll(/tell\((?:[^()']*? \? )?'(\w+)'/g)].map((m) => m[1]!));
    expect(named.size).toBeGreaterThan(30);
    for (const key of named) expect(`checkText.${key}` in ENGLISH || `checkText.${key}_other` in ENGLISH, key).toBe(true);
    expect(speak({ key: 'unit', parts: { unit: { quote: '$t(x) {{y}}' } } })).toBe('The answer must also name the unit “$t(x) {{y}}”.');
  });
});

describe('problems of a test', () => {
  const good = define({ prompt: 'x', graders: [{ type: 'exactAnswer', schemaJson: null, allowFence: false, checks: [toWireCheck({ expected: ['x'] })] }] });
  const found = (d: Draft) => problemsOf(d).map((p) => `${p.path} ${p.key}`);
  const withChecks = (type: string, fields: Partial<TestCheck>, more: Partial<DraftCheck> = {}): Draft => ({ ...toDraft(good), graders: [{ key: 'g', type, schema: null, allowFence: false, checks: [{ ...toCheck({ id: 'c', required: true, session: 0, ...fields } as TestCheck), ...more }] }] });
  it('has none for a complete test', () => expect(found(toDraft(good))).toEqual([]));
  it('names every empty field of a new test', () => expect(found(newDraft())).toEqual(['dimension validation.required', 'subDimension validation.required', 'prompt validation.required', 'reference validation.required', 'graders testProblem.noChecks']));
  it('checks the sub-ability, names and ranges of values', () => {
    const d = toDraft({ ...good, prompt: '{{a}}', subDimension: 'tools.x', parameters: { a: { pick: ['1'], min: null, max: null } } });
    const p = d.parameters[0]!;
    expect(found({ ...d, parameters: [p, { ...p, key: 'x' }, { ...p, key: 'y', name: 'a b', picks: [] }, { ...p, key: 'z', name: 'r', kind: 'range', min: '5', max: '2' }, { ...p, key: 'w', name: '', kind: 'range', min: '1.5', max: '' }] })).toEqual([
      'subDimension testProblem.subAbility', 'parameters[1].name testProblem.twice', 'parameters[2].name testProblem.valueName', 'parameters[2].pick testProblem.oneEntry', 'parameters[3].max testProblem.order', 'parameters[4].name validation.required', 'parameters[4].min validation.integer', 'parameters[4].max validation.required', 'parameters[2].name testProblem.unusedValue', 'parameters[3].name testProblem.unusedValue',
    ]);
  });
  it('checks tools, files, results and calls', () => {
    const d = toDraft(good), tool = { key: 't', name: 'read_file', description: '', destructive: false, schema: startSchema() };
    const next: Draft = { ...d, tools: { standard: [], fixture: '', custom: [tool, { ...tool, key: 'u', name: 'a-b', description: 'x' }], files: [pair('a'), pair('a'), pair()], scripted: [{ key: 's', tool: '', when: '', result: '', isError: false, exitCode: 'x', times: '0', acts: false }], failWrites: [row()], actions: [] }, turns: [{ ...d.turns[0]!, calls: [{ key: 'c', name: '', step: '-1', args: { ...newNode('group'), children: [{ ...newNode('number', 'n'), key: 'n', text: 'z' }] }, source: '', changed: true }] }] };
    expect(found(next)).toEqual(['tools.customTools[0].name testProblem.twice', 'tools.customTools[0].description validation.required', 'tools.customTools[0].parametersSchemaJson#fields[0].name validation.required', 'tools.customTools[1].name testProblem.valueName', 'tools.customTools[1].parametersSchemaJson#fields[0].name validation.required',
      'tools.files[1].name testProblem.twice', 'tools.files[2].name validation.required', 'tools.scripted[0].tool validation.required', 'tools.scripted[0].exitCode validation.number', 'tools.scripted[0].times validation.range', 'tools.failWrites[0] validation.required', 'referenceToolCalls[0].name validation.required', 'referenceToolCalls[0].step validation.range', 'referenceToolCalls[0].argumentsJson#n testProblem.numberOrValue']);
  });
  it.each<[string, Partial<TestCheck>, string]>([
    ['constraints', { rule: 'wordsMax' }, 'number validation.required'], ['constraints', { rule: 'wordsRange', min: 5, max: 2 }, 'max testProblem.order'], ['constraints', { rule: 'requiredWord' }, 'values testProblem.oneEntry'], ['constraints', { rule: 'regexMust', pattern: '(' }, 'pattern testProblem.pattern'], ['constraints', { rule: 'startsWith' }, 'value validation.required'], ['constraints', { rule: 'notPhrase' }, 'mustNotPhrase validation.required'],
    ['numeric', { expectedNumber: 1, tolerance: -1 }, 'tolerance validation.range'], ['calibration', {}, 'expected testProblem.oneEntry'], ['diff', {}, 'expectedChanged testProblem.oneCondition'], ['seededSet', {}, 'items testProblem.oneCondition'], ['checker', { checker: 'csvRoundTrip' }, 'args.expected testProblem.table'], ['checker', { checker: 'pathsExist' }, 'args.paths testProblem.oneEntry'], ['checker', { checker: 'quotesVerbatim' }, 'args.source validation.required'],
    ['transcript', { toolCalled: 'x', minCalls: 3, maxCalls: 1 }, 'maxCalls testProblem.order'], ['transcript', { toolNotCalled: [] }, 'toolNotCalled testProblem.oneEntry'], ['rubric', {}, 'criterion validation.required'], ['exactAnswer', { expected: ['a'], turn: 4 }, 'turn validation.range'],
    ['seededSet', { review: { scores: [], lineTolerance: 2000 } as unknown as TestCheck['review'], items: [{ id: '', description: null, keywords: [], placeKeywords: null, locations: [{ file: '', startLine: 5, endLine: 2 }] }] }, 'review.scores testProblem.oneEntry'],
  ])('refuses %s %j', (type, fields, problem) => expect(found(withChecks(type, fields))).toContain(`graders[0].checks[0].${problem}`));
  it('checks items of a review with their places', () => expect(found(withChecks('seededSet', { review: { lineTolerance: 2000 } as unknown as TestCheck['review'], items: [{ id: '', description: null, keywords: [], placeKeywords: null, locations: [{ file: '', startLine: 5, endLine: 2 }] }] })).map((x) => x.replace('graders[0].checks[0].', ''))).toEqual(['items[0].id validation.required', 'items[0].keywords testProblem.oneEntry', 'items[0].locations[0].file validation.required', 'items[0].locations[0].endLine testProblem.order', 'review.lineTolerance validation.range']));
  it('allows inline options and values in a pattern', () => { expect(found(withChecks('constraints', { rule: 'regexMust', pattern: '(?i)abc' }))).toEqual([]); });
  it('asks for an id that no other check has', () => { const d = withChecks('exactAnswer', { expected: ['a'] }); d.graders.push({ ...d.graders[0]!, key: 'h' }); expect(found(d)).toContain('graders[1].checks[0].id testProblem.twice'); });
  it.each<[string, { min?: number; max?: number }, boolean, boolean, string | null]>([['', {}, false, true, 'validation.required'], ['', {}, false, false, null], ['x', {}, false, false, 'validation.number'], ['1.5', {}, true, false, 'validation.integer'], ['0', { min: 1, max: 2 }, true, false, 'validation.range'], ['3', { min: 1, max: 2 }, true, false, 'validation.range'], ['1', { min: 1, max: 2 }, true, false, null], ['2', { min: 1, max: 2 }, true, false, null]])('number %j in %j', (text, info, whole, needed, key) => expect(numberProblem(text, info, whole, needed)?.key ?? null).toBe(key));
  it('refuses texts and lists that are too long', () => { const d = toDraft(good); expect(found({ ...d, description: 'x'.repeat(10001), paraphrases: Array.from({ length: 1001 }, () => row('x')) })).toEqual(['description validation.maxLength', 'paraphrases testProblem.tooMany']); });
  it('knows the section of every place', () => expect(['id', 'subDimension', 'prompt', 'turns[1].user', 'turns[1].reference', 'reference', 'parameters[0].name', 'tools.files[0].text', 'referenceToolCalls[0]', 'graders[0].checks', 'suiteHash', ''].map(sectionOf)).toEqual(['basics', 'basics', 'conversation', 'conversation', 'answer', 'answer', 'values', 'tools', 'answer', 'scoring', 'basics', 'basics']));
  it('finds the place of a problem of the server', () => {
    const d = toDraft(define({ parameters: { a: { pick: ['1'], min: null, max: null }, count: { pick: null, min: 1, max: 2 } }, tools: { tools: null, customTools: null, fixture: null, files: { 'src/a.py': '' }, scripted: null, failWrites: null, actions: null }, graders: [{ type: 'checker', schemaJson: null, allowFence: false, checks: [toWireCheck({ checker: 'x', args: { one: '1', two: '2' } })] }] }));
    expect(['definition.graders[0].checks[1].number', 'definition.parameters.count.pick', 'definition.parameters.count', 'definition.tools.files.src/a.py', 'definition.graders[0].checks[0].args.two', 'suiteHash', 'definition.parameters.gone'].map((p) => placeOf(d, p))).toEqual(['graders[0].checks[1].number', 'parameters[1].pick', 'parameters[1].name', 'tools.files[0].text', 'graders[0].checks[0].args[1].text', 'suiteHash', 'parameters.gone']);
  });
});

describe('changes that other parts follow', () => {
  const check = (turn: string): DraftCheck => ({ ...toCheck({ id: `c${turn}`, required: true } as TestCheck), turn });
  const talk = (): Draft => ({ ...newDraft(), turns: ['a', 'b', 'c'].map((user) => ({ ...newTurn(), user })), graders: [{ key: 'g', type: 'constraints', schema: null, allowFence: false, checks: ['0', '1', '2', ''].map(check) }] });
  const turns = (d: Draft) => d.graders[0]!.checks.map((c) => c.turn), users = (d: Draft) => d.turns.map((x) => x.user).join('');
  it('a check of a removed message reads the last reply, and the others keep theirs', () => {
    const d = removeTurn(talk(), 1);
    expect([users(d), turns(d)]).toEqual(['ac', ['0', '', '1', '']]);
  });
  it('the only message stays', () => {
    const d: Draft = { ...talk(), turns: [newTurn()] };
    expect(removeTurn(d, 0)).toBe(d);
  });
  it.each([[0, 2, 'bca', ['2', '0', '1', '']], [2, 0, 'cab', ['1', '2', '0', '']], [1, 0, 'bac', ['1', '0', '2', '']]])('checks follow a message from %i to %i', (from, to, order, expected) => {
    const d = moveTurn(talk(), from, to);
    expect([users(d), turns(d)]).toEqual([order, expected]);
  });
  it.each([[0, -1], [2, 3], [5, 0], [-9, 1]])('a move from %i to %i is not possible', (from, to) => expect(users(moveTurn(talk(), from, to))).toBe('abc'));

  const values = (): Draft => {
    const d = addParameter({ ...newDraft(), turns: [{ ...newTurn(), user: '{{a}} and {{b}}' }] }, 'a').draft;
    return addParameter(d, 'b').draft;
  };
  it('texts follow a new name of a value', () => {
    const d = values(), next = nameParameter(d, d.parameters[0]!.key, 'price');
    expect([next.turns[0]!.user, next.parameters[0]!.name]).toEqual(['{{price}} and {{b}}', 'price']);
  });
  it('a name typed through an empty or a taken one still reaches the texts', () => {
    let d = values();
    const key = d.parameters[0]!.key;
    for (const name of ['', 'b', 'b!', 'bc']) d = nameParameter(d, key, name);
    expect([d.turns[0]!.user, d.parameters.map((p) => p.name)]).toEqual(['{{bc}} and {{b}}', ['bc', 'b']]);
  });
  it('a value that does not exist changes nothing', () => { const d = values(); expect(nameParameter(d, 'none', 'x')).toBe(d); });
  it('new values get free names', () => {
    let d = newDraft();
    const names = [1, 2, 3].map(() => { const x = addParameter(d); d = x.draft; return x.name; });
    expect(names).toEqual(['value', 'value2', 'value3']);
  });
});

describe('a check of files with an empty list of allowed files', () => {
  const test = define({ graders: [{ type: 'diff', schemaJson: null, allowFence: false, checks: [{ id: 'untouched', allowedPaths: [] } as unknown as TestCheck] }] });
  it('forbids every change, says so, and is complete', () => {
    const draft = toDraft(test), grader = draft.graders[0]!, check = grader.checks[0]!;
    expect(noFileMayChange(check)).toBe(true);
    expect(speakCheck(grader, check)).toEqual(['No file may be changed, added or deleted.']);
    expect(problemsOf(draft).filter((x) => x.path.startsWith('graders'))).toEqual([]);
    expect(fromDraft(draft).graders![0]!.checks[0]!.allowedPaths).toEqual([]);
  });
  it('is not the same as no list at all', () => {
    const draft = toDraft(define({ graders: [{ type: 'diff', schemaJson: null, allowFence: false, checks: [{ id: 'open' } as unknown as TestCheck] }] }));
    expect(noFileMayChange(draft.graders[0]!.checks[0]!)).toBe(false);
  });
});
