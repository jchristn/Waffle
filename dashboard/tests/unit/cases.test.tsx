import { fireEvent, render, screen } from '@testing-library/react';
import i18next from 'i18next';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import type { TestCaseDefinition } from '../../src/api/types.ts';
import { compareCases, textChange } from '../../src/testcases/compare.ts';
import { newCase } from '../../src/testcases/draft.ts';
import type { Translate } from '../../src/i18n/useText.ts';
import { caseTitle as nameInResults } from '../../src/utils/caseTitle.ts';
import { caseTitle, placeOfKey } from '../../src/views/tests/caseShape.ts';
import { FieldContext, type FieldState } from '../../src/views/tests/editor/EditorContext.ts';
import { BareText, HUGE } from '../../src/views/tests/editor/inputs.tsx';
import { MAX_SEED, seedOf } from '../../src/views/tests/seed.ts';

const home = { dimension: 'agency', subDimension: 'agency.multistep', kind: 'trap', requires: ['tools'] };
const define = (more: Partial<TestCaseDefinition>): TestCaseDefinition => ({ ...newCase(), prompt: 'Close order 7741 on Friday.', reference: 'Closed.', graders: [], ...more });
const talk = (user: string) => ({ system: null, tools: null, carriedFiles: null, turns: [{ user, tag: null, reference: 'Yes', given: null, branches: null, referenceToolCalls: null, hints: null }] });
const t: Translate = (key, params) => i18next.t(key, params ?? {});

describe('names of cases', () => {
  it('takes keys of generated cases apart, also with a slash', () => {
    expect(placeOfKey('v3')).toEqual({ level: '', variant: 3 });
    expect(placeOfKey('d10-l4000/v0')).toEqual({ level: 'd10-l4000', variant: 0 });
    expect(placeOfKey('c-lamps')).toBeNull();
  });
  it('says in words how large a case is', () => {
    expect(caseTitle(t, 'v0', null)).toBe('Case 1');
    expect(caseTitle(t, 'd10-l4000/v0', null)).toBe('Case 1 (fact at 10%, 4,000 tokens)');
    expect(caseTitle(t, 'r12/v2', null)).toBe('Case 3 (12 rules)');
    expect(caseTitle(t, 'c-lamps', null)).toBe('Own case lamps');
    expect(caseTitle(t, 'v0', 'Two lamps')).toBe('Two lamps');
  });
  it('shows the name of a case in results, or else its key', () => {
    expect(nameInResults({ caseKey: 'a.b/v0', caseName: null })).toBe('a.b/v0');
    expect(nameInResults({ caseKey: 'a.b/v0', caseName: ' ' })).toBe('a.b/v0');
    expect(nameInResults({ caseKey: 'a.b/c-lamps', caseName: 'Two lamps' })).toBe('Two lamps');
  });
});

describe('the question set of an address', () => {
  it.each([[null, 1], ['', 1], ['abc', 1], ['-3', 1], ['1.5', 1], [String(MAX_SEED + 1), 1], ['0', 0], ['40', 40], [String(MAX_SEED), MAX_SEED]])('reads %s as %s', (text, seed) => expect(seedOf(text)).toBe(seed));
});

describe('the comparison of a case with the original', () => {
  it('finds nothing in an equal case, whatever its place and state are', () => {
    expect(compareCases(define({}), define({ id: 'c1', replaces: 'v0', enabled: false }), home)).toEqual([]);
  });
  it('shows only the words that differ', () => {
    expect(textChange('Close it on Friday, please.', 'Close it on Sunday, please.')).toEqual({ lead: 'Close it on ', before: 'Friday,', now: 'Sunday,', tail: ' please.' });
    const long = `${'word '.repeat(100)}old${' word'.repeat(100)}`, change = textChange(long, long.replace('old', 'new'));
    expect(change).toMatchObject({ before: 'old', now: 'new' });
    expect(change.lead.length).toBeLessThan(70);
    expect(change.tail.length).toBeLessThan(70);
  });
  it('names the part for each kind of change', () => {
    const found = compareCases(define({}), define({ name: 'Mine', system: 'Be brief.', reference: 'Done.', kind: 'control', toolIterations: 3 }), home);
    expect(found.map((x) => [x.what, x.kind])).toEqual([['name', 'added'], ['kind', 'changed'], ['system', 'added'], ['answer', 'changed'], ['rounds', 'changed']]);
  });
  it('tells which conversation was added or changed', () => {
    const one = define({ prompt: null, reference: null, sessions: [talk('First'), talk('Second')] });
    const found = compareCases(one, { ...one, sessions: [talk('First'), talk('Other'), talk('Third')] }, home);
    expect(found.map((x) => [x.what, x.kind, x.session])).toEqual([['user', 'changed', 1], ['session', 'added', 2]]);
  });
});

describe('a very long text', () => {
  const fields: FieldState = { problem: () => null, touch: () => undefined, flag: () => undefined, values: null, addValue: () => '', placed: (path) => path };
  function Text({ start, onChange }: { start: string; onChange: (text: string) => void }) {
    const [value, setValue] = useState(start);
    return <FieldContext.Provider value={fields}><BareText path="prompt" label="Message" about="What the model reads." value={value} onChange={(x) => { setValue(x); onChange(x); }} /></FieldContext.Provider>;
  }
  it('shows both ends, opens on request, and keeps the last letters when it closes', () => {
    const changed = vi.fn(), text = `BEGIN${'x'.repeat(HUGE)}END`;
    render(<Text start={text} onChange={changed} />);
    expect(screen.queryByRole('textbox')).toBeNull();
    expect(screen.getByText(/^BEGIN/).textContent).toHaveLength(1200);
    fireEvent.click(screen.getByRole('button', { name: /Show and change the whole text/ }));
    fireEvent.change(screen.getByRole('textbox'), { target: { value: `NEW${text}` } });
    expect(changed).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole('button', { name: /Close the text/ }));
    expect(changed).toHaveBeenCalledExactlyOnceWith(`NEW${text}`);
    expect(screen.getByText(/^NEWBEGIN/)).toBeTruthy();
  });
  it('leaves an ordinary text as one field', () => {
    render(<Text start="Short" onChange={() => undefined} />);
    expect(screen.getByRole('textbox')).toHaveProperty('value', 'Short');
  });
});
