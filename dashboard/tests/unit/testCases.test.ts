import { describe, expect, it } from 'vitest';
import contract from '../../mock/contract.json';
import type { TestCaseDefinition, TestDefinition, TestSession, TestTools } from '../../src/api/types.ts';
import { ACTION_KINDS, actionSentences, RULE_KINDS, ruleSentence } from '../../src/testcases/actions.ts';
import { addSession, allToolNames, changeView, fixedValue, fromCaseDraft, fromDraft, joinTools, moveTurn, newAction, newCase, newField, newRule, removeSession, removeTurn, repeatSession, sharesTools, splitTools, toCaseDraft, toCheck, toDraft, viewOf, type Draft } from '../../src/testcases/draft.ts';
import { placeOf, problemsOf, sectionOf, sessionPath, turnPath } from '../../src/testcases/problems.ts';
import { speak } from '../../src/testcases/speak.ts';

const lean = (value: unknown): unknown => (Array.isArray(value) ? value.map(lean) : value === null || typeof value !== 'object' ? value : Object.fromEntries(Object.entries(value).filter(([, v]) => v !== null && v !== undefined).map(([k, v]) => [k, lean(v)])));
const tools = (name: string): TestTools => ({ tools: [name], customTools: null, fixture: null, files: { 'a.txt': 'A' }, scripted: null, failWrites: null, actions: null });
const turn = (user: string, reference: string | null = 'ok') => ({ user, tag: null, reference, hints: null, referenceToolCalls: null });
const session = (user: string, set: TestTools | null = null): TestSession => ({ system: null, turns: [turn(user)], tools: set }) as TestSession;
const check = (id: string, on: number, at: number | null) => ({ id, required: true, session: on, turn: at, expected: ['x'] });
const test = (more: Partial<TestDefinition> = {}): TestDefinition => ({ id: 'output.own', dimension: 'output', subDimension: 'output.format', kind: 'standard', requires: [], description: null, system: null, prompt: null, paraphrases: null, turns: null, parameters: null, tools: null, graders: null, reference: null, referenceToolCalls: null, hints: null, sessions: null, toolIterations: null, enabled: null, casesOnly: null, cases: null, without: null, ...more });
const home = { dimension: 'output', subDimension: 'output.format', kind: 'trap', requires: ['tools'] };
const graded = (d: Draft): Draft => ({ ...d, graders: [{ key: 'g', type: 'exactAnswer', schema: null, allowFence: false, checks: [check('a', 0, null), check('b', 1, 0), check('c', 2, 0)].map((c) => toCheck(c as never)) }] });
const reads = (d: Draft) => d.graders[0]!.checks.map((c) => `${c.session || 0}:${c.turn}`);

describe('several conversations', () => {
  const three = () => graded(toDraft(test({ sessions: [session('one', tools('read_file')), session('two', tools('read_file')), session('three', tools('grep'))] })));
  it('come back unchanged, also a list of one', () => {
    for (const sessions of [[session('one')], [session('one', tools('read_file')), session('two')]]) { const t = test({ sessions, toolIterations: 4 }); expect(lean(fromDraft(toDraft(t)))).toEqual(lean(t)); }
  });
  it('share their tools until each gets its own', () => {
    const d = toDraft(test({ sessions: [session('one', tools('read_file')), session('two', tools('read_file'))] }));
    expect([sharesTools(d), sharesTools(splitTools(d)), sharesTools(joinTools(splitTools(d)))]).toEqual([true, false, true]);
    const add = (x: Draft) => changeView(x, 1, (v) => ({ ...v, tools: { ...v.tools!, standard: ['grep'] } }));
    expect(add(d).tools!.standard).toEqual(['grep']);
    expect([add(splitTools(d)).tools!.standard, viewOf(add(splitTools(d)), 1).tools!.standard]).toEqual([['read_file'], ['grep']]);
    expect(allToolNames(add(splitTools(d)))).toEqual(['read_file', 'grep']);
  });
  it('a change of one leaves the others alone', () => {
    const d = changeView(three(), 2, (v) => ({ ...v, system: 'S', description: 'whole test', turns: v.turns.map((x) => ({ ...x, user: 'new' })) }));
    expect([d.turns[0]!.user, d.others.map((s) => s.turns[0]!.user), d.system, d.others[1]!.system, d.description]).toEqual(['one', ['two', 'new'], '', 'S', 'whole test']);
  });
  it('can be added, repeated and removed, and the checks follow', () => {
    const d = three();
    expect(addSession(d).others).toHaveLength(3);
    const twice = repeatSession(d, 1);
    expect(twice.others[2]!.turns[0]!.user).toBe('two');
    expect(twice.others[2]!.turns[0]!.key).not.toBe(twice.others[0]!.turns[0]!.key);
    expect(reads(removeSession(d, 1))).toEqual(['0:', '0:', '1:0']);
    expect(removeSession(d, 0).turns[0]!.user).toBe('two');
    expect(removeSession(d, 9)).toBe(d);
  });
  it('checks follow only the messages of their conversation', () => {
    const d = changeView(three(), 1, (v) => ({ ...v, turns: [...v.turns, { ...v.turns[0]!, key: 'x', user: 'later' }] }));
    expect(reads(changeView(d, 1, (v) => moveTurn(v, 0, 1, 1)))).toEqual(['0:', '1:1', '2:0']);
    expect(reads(changeView(d, 1, (v) => removeTurn(v, 0, 1)))).toEqual(['0:', '1:', '2:0']);
  });
  it('have places of their own', () => {
    const d = three(), one = toDraft(test({ prompt: 'x' }));
    expect([sessionPath(d, 1), sessionPath(one, 0), turnPath(viewOf(d, 1), 0, 'user')]).toEqual(['sessions[1].', '', 'turns[0].user']);
    expect(['sessions[1].turns[0].user', 'sessions[1].turns[0].reference', 'sessions[2].tools.files[0].text', 'toolIterations'].map(sectionOf)).toEqual(['conversation', 'answer', 'tools', 'tools']);
    expect(placeOf(d, 'definition.sessions[2].tools.files.a.txt')).toBe('sessions[2].tools.files[0].text');
    const empty = changeView(d, 2, (v) => ({ ...v, turns: v.turns.map((x) => ({ ...x, user: '' })) }));
    expect(problemsOf(empty).map((p) => p.path)).toContain('sessions[2].turns[0].user');
  });
});

describe('a written case', () => {
  const full: TestCaseDefinition = { ...newCase(), id: 'mine', name: 'Mine', enabled: false, replaces: 'd10-l4000/v0', prompt: 'Say {{this}}', reference: 'x', toolIterations: 3, testsAnswerLine: true, parameters: { a: '1' }, curveParameter: 'a', hints: { k: 'v' } };
  it('comes back unchanged, with and without its own kind and needs', () => {
    for (const one of [full, { ...full, kind: 'control', requires: ['judge'] }, { ...full, prompt: null, reference: null, turns: [turn('a'), turn('b')] }, { ...full, requires: [] }] as TestCaseDefinition[]) expect(lean(fromCaseDraft(toCaseDraft(one, home)))).toEqual(lean(one));
  });
  it('has every field of the contract', () => expect(Object.keys(fromCaseDraft(toCaseDraft(newCase(), home))).sort()).toEqual(contract.records.TestCaseDefinition.fields.map((f) => f.name).sort()));
  it('keeps braces as plain text, so nothing is missing', () => expect(problemsOf(graded(toCaseDraft(full, home))).filter((p) => p.path === 'prompt' || p.key.includes('Value'))).toEqual([]));
  it('finds the places that the server names', () => expect([placeOf(toCaseDraft(full, home), 'case.prompt'), placeOf(toCaseDraft(full, home), 'definition.prompt')]).toEqual(['prompt', 'prompt']));
});

describe('tools that change records', () => {
  const said = (a: Parameters<typeof actionSentences>[0]) => actionSentences(a).map((s) => speak(s));
  it('knows every kind of the contract', () => {
    expect([...ACTION_KINDS].sort()).toEqual([...contract.codes.testToolAction.values].sort());
    expect([...RULE_KINDS].sort()).toEqual([...contract.codes.testToolRule.values].sort());
  });
  it('are told in sentences', () => {
    const base = { ...newAction('refund', 'update'), path: 'orders/{id}.json' };
    expect(said({ ...base, set: [{ ...newField(), name: 'status', value: fixedValue('refunded') }, { ...newField(), name: 'reason', value: { from: 'argument', name: 'reason' } }], success: 'Done.' })).toMatchInlineSnapshot(`
      [
        "“refund” changes the record “orders/{id}.json”.",
        "“status” becomes “refunded”.",
        "“reason” becomes what the model gives as “reason”.",
        "Answer when it worked: “Done.”",
      ]
    `);
    expect(said({ ...newAction('look', 'read'), path: 'a.json' })).toMatchInlineSnapshot(`
      [
        "“look” answers with everything in “a.json”.",
      ]
    `);
    expect(said({ ...newAction('make', 'create'), path: 'o/{new}.json', newId: '7', set: null })).toMatchInlineSnapshot(`
      [
        "“make” makes the new record “o/{new}.json”. The first one gets the number “7”.",
      ]
    `);
    expect(said({ ...newAction('', 'read') })).toEqual([]);
  });
  it.each([
    [{ kind: 'fileExists' }, true], [{ kind: 'fieldIn', field: 'status' }, false], [{ kind: 'fieldIn', field: 'status', values: [{ key: 'a', value: fixedValue('new') }] }, true], [{ kind: 'fieldRange', field: 'n', min: '1' }, true], [{ kind: 'fieldRange', field: 'n' }, false], [{ kind: 'fieldUnique', field: 'n' }, true], [{ kind: 'textContains', text: 'a' }, true], [{ kind: 'textMissing' }, false],
  ])('a rule %j is a sentence: %s', (rule, whole) => { const s = ruleSentence({ ...newRule(), path: 'a.json', ...rule }); expect(s !== null).toBe(whole); if (s) expect(speak(s)).not.toMatch(/\{\{|checkText/); });
  it('a star in the address of a field is said in words', () => {
    const said = (field: string) => speak(ruleSentence({ ...newRule(), kind: 'fieldUnique', path: 'a.json', field })!);
    expect(said('services.*.port')).toContain('“port” of every entry in “services”');
    expect(said('*.port')).toContain('“port” of every entry');
    expect(said('a.*.b.*')).toContain('every entry in “b” of every entry in “a”');
    expect(said('address.city')).toContain('“address.city”');
  });
  it('an answer that is data is said as names with values', () => {
    const text = actionSentences({ ...newAction('book'), path: 'a.json', success: '{"id":"{new}","status":"done"}' }).map((s) => speak(s)).join(' ');
    expect(text).toContain('{new}');
    expect(text).not.toMatch(/"status"|\{"/);
  });
  it('names what is missing', () => {
    const d = toDraft(test({ prompt: 'x', tools: tools('read_file') }));
    const paths = problemsOf({ ...d, tools: { ...d.tools!, actions: [newAction('', 'update'), { ...newAction('read_file', 'check'), rules: [] }, { ...newAction('read_file', 'check'), rules: [{ ...newRule(), kind: 'fieldRange' }] }] } }).map((p) => p.path);
    expect(paths).toEqual(expect.arrayContaining(['tools.actions[0].tool', 'tools.actions[0].path', 'tools.actions[1].rules', 'tools.actions[2].rules[0].path', 'tools.actions[2].rules[0].field', 'tools.actions[2].rules[0].message']));
  });
});
