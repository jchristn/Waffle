import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { createMemoryRouter, RouterProvider } from 'react-router-dom';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ApiError } from '../../src/api/errors.ts';
import type { Query } from '../../src/api/query.ts';
import type { ExportFormat, Job, Page, Run, Trial } from '../../src/api/types.ts';
import Badge from '../../src/components/Badge.tsx';
import { percentFilter } from '../../src/components/columns.tsx';
import DataTable from '../../src/components/DataTable.tsx';
import ExportDialog from '../../src/components/ExportDialog.tsx';
import SettingsEditor, { settingProblems, settingsAt, settingText } from '../../src/components/SettingsEditor.tsx';
import { RUN_SETTINGS } from '../../src/config/runSettings.ts';
import { jobEnd } from '../../src/hooks/useExports.tsx';
import { percentInput, percentLabel } from '../../src/i18n/formatters.ts';
import { setActiveLocale } from '../../src/i18n/index.ts';
import { LOCALES } from '../../src/i18n/localeRegistry.ts';
import { fromWire, parsePercent, toWire, validateField, type FieldRules } from '../../src/utils/validate.ts';
import { trialStatus } from '../../src/utils/verdict.ts';
import ChangedCases from '../../src/views/compare/ChangedCases.tsx';
import { firstDifferent, verdictOf, type Difference } from '../../src/views/compare/report.ts';
import { deleteRuns, failureText, keptReason, namesOf } from '../../src/views/run/deleteRuns.ts';

afterEach(async () => { await setActiveLocale('en'); });

describe('percent', () => {
  const rules: FieldRules = { type: 'percent', min: 0, max: 1 };
  it.each([['90', 0.9], ['2.5', 0.025], ['2,5', 0.025], ['90 %', 0.9], ['٩٠٫٥٪', 0.905], ['%90', 0.9], ['९०', 0.9], ['９０％', 0.9], ['57.1', 0.571], ['0', 0], ['100', 1], ['\u200e7\u200f', 0.07]])('reads %s', (text, ratio) => expect(parsePercent(text)).toBe(ratio));
  it.each(['', 'x', '1e1', '1.2.3', '1.234,5', '% 5 %', '--1'])('refuses %j', (text) => expect(parsePercent(text)).toBeNull());
  it('says the limits in percent', () => {
    expect(['0', '100', '', '90'].map((v) => validateField(v, rules))).toEqual([null, null, null, null]);
    expect(['101', '-1'].map((v) => validateField(v, rules))).toEqual(['Enter a value from 0% to 100%.', 'Enter a value from 0% to 100%.']);
    expect(validateField('abc', rules)).toBe('Enter a percentage, such as 90 or 2.5.');
  });
  it('gives back every ratio it shows, in every language', async () => {
    for (const { code } of LOCALES) {
      await setActiveLocale(code);
      for (const ratio of [0, 0.02, 0.025, 0.07, 0.29, 0.333, 0.571, 1]) expect([code, toWire(fromWire(ratio, rules), rules)]).toEqual([code, ratio]);
      expect(validateField(fromWire(0.025, rules), rules), code).toBeNull();
    }
    await setActiveLocale('de');
    expect(percentInput(0.025)).toBe('2,5');
  });
  it('is part of the name of the field', () => expect(percentLabel('Tolerance')).toBe('Tolerance (%)'));

  function Table({ load }: { load: (q: Query) => Promise<Page<{ id: string }>> }) {
    return <DataTable id="t" columns={[{ key: 'id', label: 'Id', help: 'Its id.', render: (r: { id: string }) => r.id }]} filters={[percentFilter('minScore')]} load={load} rowId={(r) => r.id} rowName={(r) => r.id} empty={{ title: 'None' }} />;
  }
  const open = (address: string) => {
    const load = vi.fn(() => Promise.resolve({ success: true, objects: [{ id: 'a' }], totalRecords: 1 } as unknown as Page<{ id: string }>));
    const router = createMemoryRouter([{ path: '*', element: <Table load={load} /> }], { initialEntries: [address] });
    render(<RouterProvider router={router} />);
    return { load, router, input: () => document.querySelector<HTMLInputElement>('.filter input')! };
  };
  const sent = (load: ReturnType<typeof open>['load']) => (load.mock.lastCall as unknown as [Query])[0].minScore;
  it('is typed at a filter, while the address and the server get the ratio', async () => {
    const { load, router, input } = open('/x');
    await waitFor(() => expect(load).toHaveBeenCalled());
    fireEvent.change(input(), { target: { value: '90' } });
    fireEvent.keyDown(input(), { key: 'Enter' });
    await waitFor(() => expect(sent(load)).toBe('0.9'));
    expect(router.state.location.search).toBe('?minScore=0.9');
    expect(input().value).toBe('90');
    fireEvent.change(input(), { target: { value: '90.0' } });
    fireEvent.keyDown(input(), { key: 'Enter' });
    expect(input().value).toBe('90.0');
  });
  it('shows an old link in percent and sends it unchanged', async () => {
    const { load, input } = open('/x?minScore=0.25');
    await waitFor(() => expect(sent(load)).toBe('0.25'));
    expect(input().value).toBe('25');
  });
  it('explains a link with percent in it and does not send it', async () => {
    const { load, input } = open('/x?minScore=90');
    await waitFor(() => expect(load).toHaveBeenCalled());
    // The filter is not in the request, so a default of the page stays.
    expect(sent(load)).toBeUndefined();
    expect(input().getAttribute('aria-invalid')).toBe('true');
  });
  it('sets the highest error rate as a ratio', () => {
    const change = vi.fn();
    const info = RUN_SETTINGS.find((s) => s.name === 'maxErrorRate')!;
    expect(settingsAt(null, 'run')).toContain(info);
    render(<SettingsEditor settings={[info]} values={{ maxErrorRate: 0.1 }} onChange={change} />);
    const input = screen.getByLabelText<HTMLInputElement>('Highest error rate (%)');
    expect(input.value).toBe('10');
    fireEvent.change(input, { target: { value: '7.5' } });
    expect(change).toHaveBeenLastCalledWith({ maxErrorRate: 0.075 });
    expect(settingText(info, '0.05')).toBe('5%');
    expect(settingProblems({ maxErrorRate: 10 }, [info])).toHaveProperty('maxErrorRate');
    expect(settingProblems({ maxErrorRate: 0.1 }, [info])).toEqual({});
  });
});

describe('verdicts', () => {
  const row = (v: Partial<Difference>): Difference => ({ id: 'tools', baseline: 0.9, candidate: 0.5, delta: -0.4, low: -0.7, high: -0.1, matchedCases: 9, discordant: 4, signTestP: 0.125, significant: false, regression: false, improvement: false, ...v });
  it('says no change only within the tolerance', () => {
    expect(verdictOf(row({}), 0.02)).toBe('uncertain');
    expect(verdictOf(row({ uncertain: true, tooFewCases: true }), 0.02)).toBe('tooFewCases');
    expect(verdictOf(row({ delta: 0.01 }), 0.02)).toBe('noChange');
    expect(verdictOf(row({ delta: null }), 0.02)).toBe('noChange');
    expect(verdictOf(row({ regression: true, significant: true }), 0.02)).toBe('regressed');
    expect(verdictOf(row({ delta: 0.4, improvement: true, significant: true }), 0.02)).toBe('improved');
  });
  it('are green for passed only', () => {
    const trial = (status: string, score: number | null) => trialStatus({ status, score } as Trial);
    expect([trial('graded', 1), trial('graded', 0.5), trial('graded', 0), trial('graded', null), trial('error', 0), trial('notRun', null)]).toEqual(['passed', 'failed', 'failed', 'failed', 'error', 'notRun']);
    const shade = (props: Parameters<typeof Badge>[0]) => { const { container, unmount } = render(<Badge {...props} />); const text = [container.firstElementChild!.className, container.textContent]; unmount(); return text; };
    expect(shade({ status: 'high', group: 'confidence' })).toEqual(['badge badge-neutral', 'High confidence']);
    expect(shade({ status: 'Insufficient', group: 'confidence' })).toEqual(['badge badge-warn', 'Too little data']);
    expect(shade({ status: 'graded' })).toEqual(['badge badge-neutral', 'Graded']);
    expect(shade({ status: 'passed' })).toEqual(['badge badge-good', 'Passed']);
    expect(shade({ status: 'uncertain' })).toEqual(['badge badge-warn', 'Not certain']);
  });
  it('start with a trial that ended differently', () => {
    const t = (trialNumber: number, score: number, status = 'graded') => ({ trialNumber, score, status });
    expect(firstDifferent([t(1, 1), t(2, 1)], [t(1, 1), t(2, 0)])).toBe(2);
    expect(firstDifferent([t(1, 0)], [t(1, 0, 'error')])).toBe(1);
    expect(firstDifferent([t(1, 1)], [t(1, 1)])).toBe(1);
    expect(firstDifferent([], [t(3, 1)])).toBe(3);
    expect(firstDifferent([], [])).toBeNull();
  });
  it('list the changed cases, the largest changes first', () => {
    const changed = (caseId: string, dimension: string, baseline: number, candidate: number) => ({ caseId, dimension, subDimension: `${dimension}.a`, kind: 'trap', baseline, candidate });
    const cases = [changed('tools.a.x#001', 'tools', 1, 0.5), changed('tools.a.y#002', 'tools', 0, 1), changed('output.a.z#003', 'output', 1, 0)];
    const page = (only: string) => createMemoryRouter([{ path: '*', element: <ChangedCases comparisonId="cmp_1" cases={cases} only={only} asked={0} onClear={vi.fn()} /> }]);
    const { unmount } = render(<RouterProvider router={page('tools')} />);
    expect(screen.getAllByRole('link').map((a) => [a.textContent, a.getAttribute('href')])).toEqual([['tools.a.y#002', '/compare/cmp_1/case?key=tools.a.y%23002'], ['tools.a.x#001', '/compare/cmp_1/case?key=tools.a.x%23001']]);
    expect(screen.getByText('Worse: 1, better: 1')).toBeTruthy();
    unmount();
    render(<RouterProvider router={page('safety')} />);
    expect(screen.getByText('No case changed.')).toBeTruthy();
  });
});

describe('exports', () => {
  it('offer both formats, the one for people first', () => {
    const chosen: ExportFormat[] = [];
    render(<ExportDialog title="Export" count={3} onExport={(f) => chosen.push(f)} onClose={vi.fn()} />);
    fireEvent.click(screen.getByRole('button', { name: 'Export' }));
    fireEvent.click(screen.getByLabelText('JSON'));
    fireEvent.click(screen.getByRole('button', { name: 'Export' }));
    expect(chosen).toEqual(['markdown', 'json']);
    expect(screen.getByText('The 3 reports come in one ZIP file.')).toBeTruthy();
  });
  it('wait until the job has ended, however it ends', async () => {
    for (const end of ['completed', 'failed', 'cancelled'] as const) {
      const states = ['queued', 'running', 'running', 'running', 'running', end];
      const get = vi.fn(() => Promise.resolve({ id: 'j', state: states.shift() } as unknown as Job));
      const pauses: number[] = [];
      const job = await jobEnd({ get } as never, 'j', (s) => { pauses.push(s); return Promise.resolve(); });
      expect(job.state).toBe(end);
      expect(pauses).toEqual([0.4, 0.8, 1.5, 3, 3]);
    }
  });
});

describe('deleting several runs', () => {
  const run = (id: string, state = 'completed', pinned = false) => ({ id, name: `Run ${id}`, state, pinned }) as Run;
  it('keeps pinned runs and runs that have not ended', () => {
    expect([keptReason(run('a')), keptReason(run('b', 'failed')), keptReason(run('c', 'completed', true)), keptReason(run('d', 'paused'))]).toEqual([null, null, 'This run is pinned. Unpin it first.', 'This run has not ended. Cancel it first.']);
  });
  it('goes on after a refusal and says what stayed and why', async () => {
    const asked: string[] = [];
    const refuse: Record<string, ApiError> = { b: new ApiError(409, 'inUse', ''), c: new ApiError(404, 'notFound', ''), d: new ApiError(409, 'inUse', ''), e: new ApiError(409, 'pinned', '') };
    const result = await deleteRuns(['a', 'b', 'c', 'd', 'e', 'f'].map((x) => run(x)), (id) => { asked.push(id); const e = refuse[id]; return e ? Promise.reject(e) : Promise.resolve(); });
    expect(asked).toEqual(['a', 'b', 'c', 'd', 'e', 'f']);
    expect(result.deleted).toBe(3);
    const text = failureText(result.failed).replace(/[\u2068\u2069]/g, '');
    expect(text).toBe('Run b and Run d: A baseline uses this run. Delete the baseline first. Run e: This run is pinned. Unpin it first.');
  });
  it('stops when the session has ended', async () => {
    const remove = vi.fn(() => Promise.reject(new ApiError(401, 'unauthorized', '')));
    expect((await deleteRuns([run('a'), run('b')], remove)).failed).toHaveLength(1);
    expect(remove).toHaveBeenCalledTimes(1);
  });
  it('names five runs and counts the others', () => {
    expect(namesOf(['a', 'b', 'c', 'd', 'e', 'f', 'g']).replace(/[\u2068\u2069]/g, '')).toBe('a, b, c, d, e, and 2 more');
  });
});
