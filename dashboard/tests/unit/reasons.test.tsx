import { act, fireEvent, render, screen } from '@testing-library/react';
import { createMemoryRouter, RouterProvider } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ApiError, type FieldProblem } from '../../src/api/errors.ts';
import type { Page, Run, ScorePoint } from '../../src/api/types.ts';
import DataTable from '../../src/components/DataTable.tsx';
import { Field, useForm, type FieldSpec } from '../../src/components/Form.tsx';
import { FeedbackProvider } from '../../src/context/FeedbackContext.tsx';
import { setActiveLocale } from '../../src/i18n/index.ts';
import { compareProblem, exportProblem, olderFirst, scoreProblem } from '../../src/utils/compareRuns.ts';
import { errorText, fieldReasons } from '../../src/utils/errorText.ts';
import { groupDetails, type ScoreGroup } from '../../src/views/analytics/scores.ts';
import { DoneCell, RanCell } from '../../src/views/run/WhatRan.tsx';

afterEach(async () => { await setActiveLocale('en'); });

const plain = (text: string | null): string | null => text?.replace(/[\u2066-\u2069]/g, '') ?? null;
const run = (id: string, more: Partial<Run> = {}): Run => ({ id, name: `Run ${id}`, tenantId: 't1', overallScore: 0.5, steps: ['behavior'], selection: ['quick'], hasReport: true, trialCount: 24, completedTrials: 20, packTrials: 0, completedPackTrials: 0, startedUtc: null, createdUtc: '2026-01-01T00:00:00Z', ...more }) as Run;

describe('runs that cannot be compared or exported', () => {
  it('say why', () => {
    const packs = run('p', { steps: ['packs'], overallScore: null, hasReport: false });
    expect(compareProblem([run('a')])).toBe('Choose two runs.');
    expect(compareProblem([run('a'), run('b'), run('c')])).toBe('Choose two runs.');
    expect(compareProblem([run('a'), run('b')])).toBeNull();
    expect(compareProblem([run('a'), run('b', { tenantId: 't2' })])).toBe('These runs belong to different tenants.');
    expect(plain(compareProblem([packs, run('x', { overallScore: null })]))).toBe('Run p ran no cases, so it has no score. Run x has no score.');
    expect(scoreProblem(run('a', { overallScore: 0 }))).toBeNull();
    expect(exportProblem([run('a'), run('b')])).toBeNull();
    expect(exportProblem([run('a'), run('b', { tenantId: 't2' })])).toBe('Choose runs of one tenant only.');
    expect(plain(exportProblem([run('a'), packs]))).toBe('Run p has no report.');
  });
  it('take the older run as the baseline, whatever the order', () => {
    const older = run('old', { startedUtc: '2026-01-02T00:00:00Z' }), newer = run('new', { startedUtc: '2026-01-03T00:00:00Z' });
    for (const list of [[older, newer], [newer, older]]) expect(olderFirst(list).map((r) => r.id)).toEqual(['old', 'new']);
    // A run that has not started counts from its creation.
    expect(olderFirst([older, run('created')]).map((r) => r.id)).toEqual(['created', 'old']);
  });
  it('close the action of a table with the reason beside it', async () => {
    const chosen = vi.fn();
    const rows = [run('a'), run('b')];
    const load = async (): Promise<Page<Run>> => ({ success: true, maxResults: 25, skip: 0, continuationToken: null, endOfResults: true, totalRecords: 2, recordsRemaining: 0, totalMs: 0, objects: rows });
    const table = <FeedbackProvider><DataTable<Run> id="reasons" load={load} rowId={(r) => r.id} rowName={(r) => r.name} empty={{ title: '-' }} columns={[{ key: 'name', label: 'Name', help: 'What it is called.', render: (r) => r.name }]} bulk={[{ label: 'Compare', hint: 'Puts two runs side by side.', problem: compareProblem, onSelect: chosen }]} /></FeedbackProvider>;
    render(<RouterProvider router={createMemoryRouter([{ path: '*', element: table }])} />);
    fireEvent.click(await screen.findByLabelText('Select Run a'));
    const action = screen.getByRole('button', { name: 'Compare' });
    expect(action.getAttribute('aria-disabled')).toBe('true');
    expect(document.getElementById(action.getAttribute('aria-describedby')!)?.textContent).toBe('Compare: Choose two runs.');
    // Hidden from view until somebody presses the button, so that long lists of names do not push the table down.
    expect(document.querySelector('.bulk-reason')).toBeNull();
    fireEvent.click(action);
    expect(chosen).not.toHaveBeenCalled();
    expect(document.querySelector('.bulk-reason')?.textContent).toBe('Compare: Choose two runs.');
    fireEvent.click(screen.getByLabelText('Select Run b'));
    expect(action.getAttribute('aria-disabled')).toBeNull();
    fireEvent.click(action);
    expect(chosen).toHaveBeenCalledTimes(1);
  });
});

describe('a refusal of the server', () => {
  const field = (name: string, code: string, parameters: Record<string, string> = {}, message = 'English.'): FieldProblem => ({ field: name, code, message, parameters });
  const refusal = (fields: FieldProblem[], code = 'validationFailed') => new ApiError(400, code, 'Bad.', {}, fields);
  it('names each field and its reason', () => {
    expect(plain(errorText(refusal([field('subjectId', 'deleted', { name: 'Short lived' }), field('judgeId', 'inactive', { name: 'Main' })])))).toBe('Subject: Short lived was deleted. Judge: Main is turned off.');
    expect(errorText(refusal([field('runIds', 'severalTenants')]))).toBe('Choose runs of one tenant only.');
    expect(plain(errorText(refusal([field('runIds', 'noReport', { name: 'Tasks' })])))).toBe('Tasks has no report.');
    expect(plain(errorText(refusal([field('files', 'unsafePath', { path: '../evil.json' })], 'uploadInvalid')))).toContain('../evil.json: This path leads out of its folder');
    expect(plain(errorText(refusal([field('limits.other', 'odd', {}, 'Too odd.')])))).toBe('limits.other: Too odd.');
  });
  it('says the same reason once, and something when there is none', () => {
    expect(fieldReasons(refusal([field('name', 'required'), field('name', 'required')]))).toHaveLength(1);
    expect(errorText(new ApiError(400, 'validationFailed', '', {}))).toBe('Some values are missing or not valid.');
  });
  it('is translated', async () => {
    await setActiveLocale('de');
    expect(plain(errorText(refusal([field('subjectId', 'deleted', { name: 'X' })])))).toBe('Subjekt: X wurde gelöscht.');
  });
});

describe('a list with a value that it does not have', () => {
  function Form({ spec, value }: { spec: FieldSpec; value: string }) {
    const form = useForm([spec], { subjectId: value });
    return <Field spec={spec} form={form} />;
  }
  it('says so, and never shows another entry as chosen', () => {
    const spec: FieldSpec = { name: 'subjectId', label: 'Subject', type: 'select', required: true, choices: [{ value: 'a', label: 'First' }] };
    render(<Form spec={spec} value="gone" />);
    const select = screen.getByRole<HTMLSelectElement>('combobox');
    expect(select.selectedOptions[0]!.textContent).toBe('Not in the list');
    act(() => { fireEvent.change(select, { target: { value: 'a' } }); });
    expect([...select.options].map((o) => o.textContent)).toEqual(['First']);
  });
});

describe('what a run did', () => {
  const text = (node: React.ReactNode) => { const { container, unmount } = render(<>{node}</>); const found = container.textContent; unmount(); return found; };
  it('is not the selection of a run without cases', () => {
    expect(text(<RanCell run={run('a')} />)).toBe('Quick');
    expect(text(<RanCell run={run('a', { steps: ['packs'] })} />)).toBe('Task packs');
    expect(text(<RanCell run={run('a', { steps: ['performance'] })} />)).toBe('Performance');
    expect(text(<RanCell run={run('a', { steps: ['behavior', 'packs'], selection: ['tools', 'output', 'safety', 'honesty'] })} />)).toMatch(/\+1Task packs$/);
  });
  it('counts finished tasks', () => {
    expect(text(<DoneCell run={run('a')} />)).toBe('20 / 24');
    expect(text(<DoneCell run={run('a', { steps: ['packs'], trialCount: 0, completedTrials: 0, packTrials: 10, completedPackTrials: 9 })} />)).toBe('9 / 10');
    expect(text(<DoneCell run={run('a', { steps: ['performance'], trialCount: 0, completedTrials: 0 })} />)).toBe('-');
    expect(text(<DoneCell run={run('a', { steps: ['behavior', 'packs'], packTrials: 3, completedPackTrials: 1 })} />)).toBe('20 / 24Tasks: 1 / 3');
  });
});

describe('groups of runs with the same selection', () => {
  const group = (more: Partial<ScorePoint> = {}): ScoreGroup => ({ hash: 'h', selection: ['writing'], points: [{ judged: true, complete: true, subDimensions: 4, atUtc: '2026-01-01T00:00:00Z', ...more } as ScorePoint] });
  const none = { withoutJudge: false, unfinished: false, behaviors: null, newestUtc: null };
  it('are told apart by what differs', () => {
    expect(groupDetails([group(), group()], ['A', 'B'])).toEqual([null, null]);
    expect(groupDetails([group(), group({ judged: false }), group({ complete: false })], ['A', 'A', 'A'])).toEqual([none, { ...none, withoutJudge: true }, { ...none, unfinished: true }]);
    expect(groupDetails([group(), group({ subDimensions: 2 })], ['A', 'A'])).toEqual([{ ...none, behaviors: 4 }, { ...none, behaviors: 2 }]);
    expect(groupDetails([group(), group({ atUtc: '2026-02-01T00:00:00Z' })], ['A', 'A']).map((d) => d?.newestUtc)).toEqual(['2026-01-01T00:00:00Z', '2026-02-01T00:00:00Z']);
    // What is true of all of them tells nothing.
    expect(groupDetails([group({ judged: false }), group({ judged: false, subDimensions: 2 })], ['A', 'A'])[0]).toEqual({ ...none, behaviors: 4 });
  });
});
