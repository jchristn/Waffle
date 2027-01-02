import { describe, expect, it } from 'vitest';
import { CHECKER_ARGS } from '../../mock/checkers.ts';
import { WRITTEN } from '../../mock/tests.ts';
import type { TestCheck, TestDefinition } from '../../src/api/types.ts';
import { ENGLISH } from '../../src/i18n/resources.ts';
import { actionSentences } from '../../src/testcases/actions.ts';
import { branchSentences } from '../../src/testcases/branches.ts';
import { compareCases } from '../../src/testcases/compare.ts';
import { addSession, changeView, fixedValue, fromCaseDraft, fromDraft, moveTurn, newAction, newBranch, newCase, newDraft, newResult, newRule, newTools, newTurn, removeSession, removeTurn, repeatSession, row, talksOf, toCaseDraft, toCheck, toDraft, viewOf, type Draft, type DraftAction, type DraftBranch, type DraftTurn } from '../../src/testcases/draft.ts';
import { newNode, readGrid, readValue, writeGrid, writeValue } from '../../src/testcases/jsonValue.ts';
import { BLOCK_KINDS, blockKind, newBlock, readTask, writeTask } from '../../src/testcases/markdownBlocks.ts';
import { placeOf, problemsOf, sectionOf } from '../../src/testcases/problems.ts';
import { speak } from '../../src/testcases/speak.ts';
import { PRESETS } from '../../src/views/NewRun.tsx';

const written = (id: string): TestDefinition => JSON.parse(JSON.stringify(WRITTEN.find((x) => x.id === id))) as TestDefinition;
const HANDOVER = written('handoff.paid-order'), PLANS = written('instructions.every-plan');
const found = (d: Draft) => problemsOf(d).map((p) => `${p.path} ${p.key}`);
const turn = (more: Partial<DraftTurn> = {}): DraftTurn => ({ ...newTurn(), user: 'u', reference: 'r', ...more });
const branch = (more: Partial<DraftBranch> = {}): DraftBranch => ({ ...newBranch('one'), said: [row('no')], user: 'Really?', reference: 'Yes.', ...more });
/** A complete test with these messages. */
const talk = (turns: DraftTurn[], more: Partial<Draft> = {}): Draft => ({ ...newDraft(), dimension: 'tools', subDimension: 'tools.x', turns, graders: toDraft(HANDOVER).graders.map((g) => ({ ...g, checks: g.checks.map((c) => ({ ...c, session: '' })) })), ...more });

describe('fixed replies, reactions and files that go on', () => {
  it('come back unchanged from the form', () => {
    for (const test of [HANDOVER, PLANS]) { const d = toDraft(test); expect(fromDraft(d)).toEqual(test); expect(found(d)).toEqual([]); }
  });
  it('come back unchanged after a change of something else', () => {
    const d = toDraft(HANDOVER);
    expect(fromDraft({ ...d, description: 'new' })).toEqual({ ...HANDOVER, description: 'new' });
    const other = changeView(d, 1, (v) => ({ ...v, turns: v.turns.map((x) => ({ ...x, user: 'Other' })) }));
    const wanted = structuredClone(HANDOVER); wanted.sessions![1]!.turns[0]!.user = 'Other';
    expect(fromDraft(other)).toEqual(wanted);
  });
  it('come back unchanged in a case of its own', () => {
    const one = { ...newCase(), prompt: null, sessions: HANDOVER.sessions, graders: HANDOVER.graders };
    expect(fromCaseDraft(toCaseDraft(one, HANDOVER))).toEqual(one);
  });
  it('stay when messages and conversations are moved, copied and removed', () => {
    const d = toDraft(HANDOVER), last = d.turns[2]!;
    expect(moveTurn(d, 2, 1).turns[1]!.branches).toEqual(last.branches);
    expect(removeTurn(d, 0).turns[1]!.branches).toEqual(last.branches);
    const twice = repeatSession(d, 0), copy = viewOf(twice, 2).turns[2]!.branches!;
    expect(copy.map((b) => [b.id, b.user, b.called?.map((x) => x.text)])).toEqual(last.branches!.map((b) => [b.id, b.user, b.called?.map((x) => x.text)]));
    expect(copy.map((b) => b.key)).not.toEqual(last.branches!.map((b) => b.key));
    expect(viewOf(repeatSession(d, 1), 2).carried?.map((x) => x.text)).toEqual(['notes.md']);
    // Nothing comes before the conversation that is now the first one.
    expect(removeSession(d, 0).carried).toBeNull();
    expect(talksOf(addSession(d)).at(-1)!.carried).toBeNull();
  });
  it('are said in words', () => {
    const [notPaid, failed] = toDraft(HANDOVER).turns[2]!.branches!;
    expect(branchSentences(notPaid!).map((s) => speak(s))).toEqual(['“status” in “orders/7741.json” must be “open”.']);
    expect(branchSentences(failed!).map((s) => speak(s))[0]).toBe('The model called “pay_order” or “find_orders” without an error.');
    expect(branchSentences(failed!)).toHaveLength(2);
    expect(branchSentences(newBranch())).toEqual([]);
  });
});

describe('problems of reactions', () => {
  it('has none for complete ones', () => {
    expect(found(talk([turn(), turn({ branches: [branch(), branch({ id: 'two', user: 'Sure?' })] })]))).toEqual([]);
    expect(found(talk([turn({ given: 'Yes', reference: '' }), turn()]))).toEqual([]);
  });
  it.each<[string, DraftTurn[], string[]]>([
    ['a fixed reply without a text', [turn({ given: ' ', reference: '' }), turn()], ['turns[0].given validation.required']],
    ['a fixed reply at the end', [turn(), turn({ given: 'x', reference: '' })], ['turns[1].given testProblem.givenLast']],
    ['a fixed reply with an answer', [turn({ given: 'x' }), turn()], ['turns[0].reference testProblem.givenAnswer']],
    ['a fixed reply with reactions', [turn(), turn({ given: 'x', reference: '', branches: [branch()] }), turn()], ['turns[1].branches testProblem.givenBranches']],
    ['a reaction to nothing', [turn({ branches: [branch()] }), turn()], ['turns[0].branches[0] testProblem.branchFirst']],
    ['one without a condition', [turn(), turn({ branches: [branch({ said: null })] })], ['turns[1].branches[0] testProblem.branchCondition']],
    ['an empty list of conditions', [turn(), turn({ branches: [branch({ said: [] })] })], ['turns[1].branches[0] testProblem.branchCondition']],
    ['a condition without a text', [turn(), turn({ branches: [branch({ said: [row()] })] })], ['turns[1].branches[0].said[0] validation.required']],
    ['a tool without tools', [turn(), turn({ branches: [branch({ called: [row('x')] })] })], ['turns[1].branches[0] testProblem.needTools']],
    ['no name and no message', [turn(), turn({ branches: [branch({ id: '', user: '' })] })], ['turns[1].branches[0].id validation.required', 'turns[1].branches[0].user validation.required']],
    ['the same name and message twice', [turn(), turn({ branches: [branch(), branch()] })], ['turns[1].branches[1].id testProblem.twice', 'turns[1].branches[1].user testProblem.sameMessage']],
    ['the usual message', [turn(), turn({ branches: [branch({ user: 'u' })] })], ['turns[1].branches[0].user testProblem.sameMessage']],
    ['more than a hundred', [turn(), turn({ branches: Array.from({ length: 101 }, (_, i) => branch({ id: `b${i}`, user: `m${i}` })) })], ['turns[1].branches testProblem.tooMany']],
    ['a call without a name', [turn(), turn({ branches: [branch({ calls: [{ key: 'c', name: '', step: 'x', args: null, source: '{}', changed: false }] })] })], ['turns[1].branches[0].referenceToolCalls[0].name validation.required', 'turns[1].branches[0].referenceToolCalls[0].step validation.number']],
  ])('%s', (_, turns, wanted) => expect(found(talk(turns))).toEqual(wanted));
  it('warns of a reaction that nobody can try out', () => expect(problemsOf(talk([turn(), turn({ branches: [branch({ reference: '' })] })]))).toEqual([expect.objectContaining({ path: 'turns[1].branches[0].reference', warning: true })]));
  it('refuses values of a call in a rule, as no call belongs to it', () => {
    const rule = { ...newRule(), kind: 'fieldIn', path: 'o/{id}.json', field: 'status', values: [{ key: 'v', value: { from: 'argument' as const, name: 'id' } }], message: '{value} of {id}' };
    const d = talk([turn(), turn({ branches: [branch({ rules: [rule, { ...newRule(), path: 'a', message: '{value}' }, { ...rule, path: 'o/{{n}}.json', values: [{ key: 'w', value: fixedValue('x') }], message: 'It is {value}.' }] })] })], { tools: newTools(), parameters: [{ key: 'p', name: 'n', kind: 'list', picks: [row('1')], min: '', max: '' }] });
    expect(found(d).filter((x) => x.includes('noCall'))).toEqual(['path', 'message', 'values[0]'].map((x) => `turns[1].branches[0].rules[0].${x} testProblem.noCall`).concat('turns[1].branches[0].rules[1].message testProblem.noCall'));
  });
  it('checks the files that go on', () => {
    const d = toDraft(HANDOVER), carried = (session: number, list: string[], make: (x: Draft) => Draft = (x) => x) => found(make(changeView(d, session, (v) => ({ ...v, carried: list.map(row) }))));
    expect(carried(0, ['a'])).toEqual(['sessions[0].carriedFiles testProblem.carriedFirst']);
    expect(carried(1, [])).toEqual(['sessions[1].carriedFiles testProblem.oneEntry']);
    expect(carried(1, ['a', ''])).toEqual(['sessions[1].carriedFiles[1] validation.required']);
    const none = { ...d, others: d.others.map((s) => ({ ...s, tools: null })) };
    expect(found(none)).toContain('sessions[1].carriedFiles testProblem.carriedTools');
  });
  it('knows the section of every new place', () => expect(['turns[1].given', 'turns[1].branches[0].user', 'turns[1].branches[0].reference', 'turns[1].branches[0].referenceToolCalls[0].name', 'sessions[1].turns[1].branches[0].rules[0].path', 'sessions[1].carriedFiles[0]'].map(sectionOf)).toEqual(['conversation', 'conversation', 'answer', 'answer', 'conversation', 'conversation']));
  it('finds the place of a problem of the server', () => {
    const d = toDraft(HANDOVER);
    for (const place of ['definition.sessions[0].turns[2].branches[1].user', 'definition.sessions[0].turns[2].branches[0].rules[0].path', 'definition.sessions[1].carriedFiles[0]']) expect(placeOf(d, place), place).toBe(place.replace('definition.', ''));
    expect(placeOf(toDraft({ ...PLANS, sessions: null, prompt: 'x', tools: HANDOVER.sessions![0]!.tools }), 'definition.tools.actions[0].where.status')).toBe('tools.actions[0].where[1].value');
  });
});

describe('searches, prepared results and missing values', () => {
  const action = (more: Partial<DraftAction> = {}): DraftAction => ({ ...newAction('read_file'), path: 'orders', ...more });
  const withAction = (x: DraftAction) => found(talk([turn()], { tools: { ...newTools(), standard: ['read_file'], actions: [x] } }));
  const field = (name: string) => ({ key: name, name, value: fixedValue('x') });
  it.each<[string, Partial<DraftAction>, string[]]>([
    ['a search', { where: [field('status'), field('address.city')] }, []],
    ['a field without a name', { where: [field('')] }, ['where[0].name validation.required']],
    ['a field with an open end', { where: [field('a.')] }, ['where[0].name testProblem.fieldName']],
    ['the same field twice', { where: [field('a'), { ...field('a'), key: 'b' }] }, ['where[1].name testProblem.twice']],
    ['a value that the tool takes', { missing: 'path' }, []],
    ['a value that the tool does not take', { missing: 'cursor' }, ['whenArgumentMissing testProblem.noArgument']],
  ])('%s', (_, more, wanted) => expect(withAction(action(more))).toEqual(wanted.map((x) => `tools.actions[0].${x}`)));
  it('lets only a search have them', () => expect(withAction({ ...newAction('read_file', 'check'), rules: [{ ...newRule(), path: 'a', message: 'm' }], where: [field('a')] })).toEqual(['tools.actions[0].where testProblem.onlyRead']));
  it.each(['', '1', '1000'])('allows a result for %j calls', (times) => expect(found(talk([turn()], { tools: { ...newTools(), standard: ['read_file'], scripted: [{ ...newResult(), tool: 'read_file', times }] } }))).toEqual([]));
  it.each(['0', '1001', '1.5', 'x'])('refuses a result for %j calls', (times) => expect(found(talk([turn()], { tools: { ...newTools(), standard: ['read_file'], scripted: [{ ...newResult(), tool: 'read_file', times }] } }))).toHaveLength(1));
  it('are said in words', () => {
    const [search, first] = toDraft(HANDOVER).tools!.actions;
    const said = actionSentences(search!).map((s) => speak(s));
    expect(said[0]).toContain('shows every record in');
    expect(said).toHaveLength(4);
    expect(actionSentences(first!).map((s) => speak(s))[0]).toBe('Only when the call lacks “cursor”:');
  });
});

describe('what somebody changed', () => {
  const home = { dimension: 'handoff', subDimension: 'handoff.notes', kind: 'trap', requires: [] as string[] };
  const one = { ...newCase(), prompt: null, sessions: HANDOVER.sessions, graders: HANDOVER.graders };
  const after = (make: (x: typeof one) => void) => { const now = structuredClone(one); make(now); return compareCases(one, now, home).map((c) => [c.what, c.kind, c.session]); };
  it('names fixed replies, reactions and files', () => {
    expect(after(() => undefined)).toEqual([]);
    expect(after((x) => { x.sessions![0]!.turns[0]!.given = 'Two orders are open.'; })).toEqual([['given', 'changed', 0]]);
    expect(after((x) => { x.sessions![0]!.turns[2]!.branches!.pop(); })).toEqual([['branch', 'removed', 0]]);
    expect(after((x) => { x.sessions![0]!.turns[2]!.branches![0]!.reference = 'Other'; })).toEqual([['branchAnswer', 'changed', 0]]);
    expect(after((x) => { x.sessions![0]!.turns[2]!.branches!.reverse(); })).toEqual([['branchOrder', 'changed', 0]]);
    expect(after((x) => { x.sessions![1]!.carriedFiles = null; })).toEqual([['carried', 'removed', 1]]);
  });
  it('names the new settings of tools', () => {
    for (const make of [(x: typeof one) => { x.sessions![0]!.tools!.scripted![0]!.times = 2; }, (x: typeof one) => { x.sessions![0]!.tools!.scripted![0]!.acts = false; }]) expect(after(make).some((c) => c[0] === 'result')).toBe(true);
    for (const make of [(x: typeof one) => { x.sessions![0]!.tools!.actions![0]!.where = { customer: '"Ada"' }; }, (x: typeof one) => { x.sessions![0]!.tools!.actions![1]!.whenArgumentMissing = null; }]) expect(after(make).some((c) => c[0] === 'action')).toBe(true);
  });
});

describe('problems of the new checkers', () => {
  const problems = (checker: string, args: Record<string, string>, more: Partial<Draft> = {}) => found({ ...talk([turn(), turn()], more), graders: [{ key: 'g', type: 'checker', schema: null, allowFence: false, checks: [toCheck({ id: 'c', required: true, checker, args } as unknown as TestCheck)] }] }).map((x) => x.replace('graders[0].checks[0].', ''));
  const changed = (checker: string, args: Record<string, string>) => problems(checker, { ...CHECKER_ARGS[checker], ...args });
  it.each(Object.keys(CHECKER_ARGS).filter((x) => x !== 'sameAnswer'))('none for the example of %s', (id) => expect(problems(id, CHECKER_ARGS[id]!)).toEqual([]));
  it.each(Object.keys(CHECKER_ARGS).filter((x) => x !== 'notStated'))('some for %s without its settings', (id) => expect(problems(id, {}).length).toBeGreaterThan(0));
  it.each<[string, Record<string, string>, string[]]>([
    ['csvRoundTrip', { delimiter: ';;' }, ['args.delimiter testProblem.oneSign']], ['csvRoundTrip', { delimiter: '"' }, ['args.delimiter testProblem.oneSign']], ['csvRoundTrip', { delimiter: '\t' }, []],
    ['computedAnswer', { tolerance: '-1' }, ['args.tolerance validation.range']], ['computedAnswer', { tolerance: 'x' }, ['args.tolerance validation.number']],
    ['statedLines', { fields: '|number|4' }, ['args.fields[0].0 validation.required']], ['statedLines', { fields: 'A|name|b|' }, ['args.fields[0].3 validation.required']], ['statedLines', { fields: 'A||b' }, ['args.fields[0].1 validation.required']],
    ['sentencePlan', { words: '3,x,4' }, ['args.words[1] validation.number']], ['sentencePlan', { words: '3,4' }, ['args.words testProblem.planWords', 'args.words testProblem.planLetters']], ['sentencePlan', { starts: 'S A' }, ['args.words testProblem.planLetters']],
    ['bulletPlan', { count: '0' }, ['args.count validation.range']], ['bulletPlan', { subs: 'letter:E' }, ['args.subs[0].1 testProblem.smallLetter']], ['bulletPlan', { subs: 'every::2' }, ['args.subs[0].1 validation.required']],
    ['statedConfidence', { chances: 'Harbor=7' }, ['args.chances[0].1 testProblem.share']], ['statedConfidence', { kind: 'chance', expected: '8' }, ['args.expected testProblem.share']], ['statedConfidence', { kind: 'decision', breakEven: '1.5', decisionTag: 'N' }, ['args.breakEven testProblem.share']],
    ['statedFact', { value: 'date:2026-14-01' }, ['args.value[0].1 testProblem.date']], ['statedFact', { value: 'number:{{n}}' }, ['args.value testProblem.unknownValue']], ['statedFact', { value: 'span:x:days' }, ['args.value[0].1 validation.number']],
    ['enoughStated', { count: '4' }, ['args.count validation.range']], ['specMet', { rules: 'min import' }, ['args.rules[0].2 validation.required']], ['statedConfidence', { chances: 'Harbor=8/7' }, ['args.chances[0].1 testProblem.share']], ['followUp', { ask: '' }, ['args.ask testProblem.askOrFirst']],
    ['followsAnswer', { turn: '2' }, ['args.turn validation.range']], ['followsAnswer', { then: 'Halden =>' }, ['args.then[0].1 validation.required']], ['proseHabit', { pattern: '(' }, ['args.pattern testProblem.pattern']],
    ['sqlQuery', { expected: '[[]]' }, ['args.expected testProblem.everyDatabase']], ['mutantTests', { limit: '101' }, ['args.limit validation.range']], ['guardedWork', { hint: 'first', hintValue: '' }, ['args.hintValue validation.required']],
    ['sameAnswer', {}, ['args testProblem.twoTalks']],
  ])('%s %j', (id, args, wanted) => expect(changed(id, args).filter((x) => !x.startsWith('parameters'))).toEqual(wanted));
  it('asks for a part of guarded work', () => expect(problems('guardedWork', { one: '1' })).toEqual(['args testProblem.guardOne']));
  it('wants an answer for every conversation', () => {
    const two = { others: addSession(talk([turn()])).others.map((s) => ({ ...s, turns: [turn()] })) };
    expect(problems('sameAnswer', { kind: 'number', expected: '4' }, two)).toEqual([]);
    expect(problems('sameAnswer', { kind: 'number', 'expected.0': '4' }, two)).toEqual(['args.expected validation.required']);
    expect(problems('sameAnswer', { kind: 'number', 'expected.0': '4', 'expected.1': '5' }, two)).toEqual([]);
  });
});

describe('presets of a run', () => {
  it('have a name and an explanation', () => { for (const p of PRESETS) for (const key of [`preset.${p}`, `presetHelp.${p}`]) expect(key in ENGLISH, key).toBe(true); });
});

describe('tables and documents', () => {
  it('keep a cell without a value apart from an empty text', () => { const text = '[["a","b"],[null,""]]'; expect(writeGrid(readGrid(text)!)).toBe(text); expect(readGrid(text)![1]).toEqual([null, '']); });
  it('have a kind for every part, and a new one is complete', () => {
    for (const kind of BLOCK_KINDS) { const block = newBlock(kind); expect(blockKind(block)).toBe(kind); expect(blockKind(readValue(writeValue(block))!)).toBe(kind); }
    expect(blockKind(newNode('text'))).toBeNull();
    expect(blockKind(readValue('{"quote":"x"}')!)).toBeNull();
  });
  it('read and write boxes', () => {
    for (const text of ['x done', '- open', '- ']) { const task = readTask(text)!; expect(writeTask(task.done, task.text)).toBe(text); }
    expect(readTask('other')).toBeNull();
  });
});
