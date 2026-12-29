import { act, render, renderHook } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiClient } from '../../src/api/client.ts';
import type { Run, RunPhase, RunRequest } from '../../src/api/types.ts';
import { dropUnsaved, hasUnsaved, useUnsaved } from '../../src/hooks/useUnsaved.ts';
import { EARLIER_PROFILE, startFrom, stepsChoice, type Known } from '../../src/utils/newRun.ts';
import { noScoreKey, onlyPacks, quarter, resultKind } from '../../src/utils/runResult.ts';
import { byPack } from '../../src/views/run/PackResults.tsx';
import { counted } from '../../src/views/run/progress.ts';
import { mergeSteps, rateOf } from '../../src/views/run/RunLive.tsx';
import { isWaiting } from '../../src/views/run/runState.ts';
import { resumeText } from '../../src/views/run/runActions.tsx';

describe('requests of a session that ended', () => {
  const fetchMock = vi.fn<(url: string, init: RequestInit) => Promise<Response>>();
  const reply = (status: number, body: unknown) => new Response(JSON.stringify(body), { status });
  const make = (kept = true) => { const http: ApiClient = new ApiClient('old', () => 'en', () => { http.setToken(null); if (kept) http.hold(); return kept; }); return http; };
  const settle = () => new Promise((r) => { setTimeout(r, 5); });
  beforeEach(() => { fetchMock.mockReset(); vi.stubGlobal('fetch', fetchMock); fetchMock.mockImplementation(async (_, init) => ((init.headers as Record<string, string>).Authorization === 'Bearer new' ? reply(200, { by: 'new' }) : reply(401, { code: 'notAuthenticated' }))); });
  afterEach(() => vi.unstubAllGlobals());

  it('wait and are sent again with the new token', async () => {
    const http = make();
    const first = http.post('/a', { x: 1 });
    await settle();
    const later = http.get('/b');
    await settle();
    expect(fetchMock).toHaveBeenCalledTimes(1);
    http.setToken('new');
    http.resume();
    expect(await Promise.all([first, later])).toEqual([{ by: 'new' }, { by: 'new' }]);
    expect(fetchMock.mock.calls[1]![1].body).toBe('{"x":1}');
  });
  it('never settle for another person', async () => {
    const http = make();
    const done = vi.fn();
    http.get('/a').then(done, done);
    await settle();
    http.abandon();
    http.setToken('new');
    expect(await http.get('/b')).toEqual({ by: 'new' });
    await settle();
    expect(done).not.toHaveBeenCalled();
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });
  it('can be stopped while they wait, and signing in does not wait', async () => {
    const http = make();
    http.hold();
    const control = new AbortController();
    const stopped = http.get('/a', undefined, control.signal);
    control.abort();
    await expect(stopped).rejects.toMatchObject({ name: 'AbortError' });
    http.setToken('new');
    expect(await http.post('/login', {}, { direct: true })).toEqual({ by: 'new' });
  });
  it('do not end the new session when the refusal of the old token comes late', async () => {
    let answer: (r: Response) => void = () => undefined;
    fetchMock.mockImplementationOnce(() => new Promise((r) => { answer = r; }));
    const http = make();
    const slow = http.get('/a');
    await settle();
    http.setToken('new');
    answer(reply(401, {}));
    expect(await slow).toEqual({ by: 'new' });
    expect(http.getToken()).toBe('new');
  });
  it('fail at once when nobody was signed in', async () => { await expect(make(false).get('/a')).rejects.toMatchObject({ status: 401 }); });
});

describe('unsaved input', () => {
  it('counts every form until it is saved, given up or gone', () => {
    const a = renderHook(({ dirty }) => useUnsaved(dirty), { initialProps: { dirty: false } });
    const b = renderHook(() => useUnsaved(true));
    expect(hasUnsaved()).toBe(true);
    b.unmount();
    expect(hasUnsaved()).toBe(false);
    a.rerender({ dirty: true });
    expect(hasUnsaved()).toBe(true);
    // Sending it lets it go, and a refusal brings it back.
    act(() => a.result.current(true));
    a.rerender({ dirty: true });
    expect(hasUnsaved()).toBe(false);
    act(() => a.result.current(false));
    expect(hasUnsaved()).toBe(true);
    dropUnsaved();
    expect(hasUnsaved()).toBe(false);
    a.unmount();
  });
  it('renders nothing of its own', () => { function Form() { useUnsaved(true); return null; } const { container, unmount } = render(<Form />); expect(container.innerHTML).toBe(''); unmount(); expect(hasUnsaved()).toBe(false); });
});

const run = (v: Partial<Run>): Run => ({ overallScore: null, packTrials: 0, completedPackTrials: 0, caseCount: 0, trialCount: 0, state: 'completed', ...v }) as Run;

describe('the result of a run', () => {
  it.each<[Partial<Run>, string]>([
    [{ overallScore: 0, caseCount: 3, trialCount: 3 }, 'score'], [{ overallScore: 0.5, packTrials: 2, completedPackTrials: 2 }, 'score'], [{ packTrials: 2, completedPackTrials: 1, state: 'cancelled' }, 'packs'],
    [{ packTrials: 2, state: 'failed' }, 'none'], [{}, 'measured'], [{ state: 'incomplete' }, 'measured'], [{ state: 'failed' }, 'none'], [{ caseCount: 4, trialCount: 12, state: 'cancelled' }, 'none'],
  ])('%j is %s', (v, kind) => expect(resultKind(run(v))).toBe(kind));
  it('is that of its packs only without cases', () => {
    expect(onlyPacks(run({ packTrials: 1 }))).toBe(true);
    expect(onlyPacks(run({}))).toBe(false);
    expect(onlyPacks(run({ packTrials: 1, caseCount: 1, trialCount: 1 }))).toBe(false);
  });
  it.each([[0, 0, 0], [5, 0, 0], [NaN, 4, 0], [-1, 4, 0], [24, 100, 0], [25, 100, 25], [74, 100, 50], [100, 100, 75], [300, 100, 75]])('%d of %d has reached %d percent', (done, total, share) => expect(quarter(done, total)).toBe(share));
  it('groups tasks by pack', () => expect(byPack([{ packId: 'p2', packName: 'b', task: 'x', outcome: 'passed' }, { packId: 'p2', packName: 'b', task: 'x', outcome: 'odd' }, { packId: null, packName: 'a', task: 'y', outcome: 'couldNotRun' }])).toEqual([
    { id: null, hash: null, name: 'a', tasks: 1, trials: 1, outcomes: { passed: 0, failed: 0, couldNotRun: 1, notGraded: 0 } }, { id: 'p2', hash: null, name: 'b', tasks: 1, trials: 2, outcomes: { passed: 1, failed: 0, couldNotRun: 0, notGraded: 1 } }]));
  it('counts what is going on', () => {
    const p = { totalTrials: 10, completedTrials: 10, measurements: 9, totalMeasurements: 4, packTrials: 3, completedPackTrials: 1 };
    expect(counted({ ...p, phase: 'packs' })).toEqual({ step: 'packs', done: 1, total: 3 });
    expect(counted({ ...p, phase: 'performance' })).toEqual({ step: 'performance', done: 4, total: 4 });
    expect(counted({ ...p, phase: 'running' })).toEqual({ step: 'evaluate', done: 10, total: 10 });
    expect(counted({ phase: 'packs', totalTrials: 2, completedTrials: 1, measurements: 0, totalMeasurements: 0, packTrials: 0, completedPackTrials: 0 })).toEqual({ step: 'evaluate', done: 1, total: 2 });
  });
});

describe('a copy of a run', () => {
  const known: Known = { subjects: [{ id: 's', name: 'S', active: true }, { id: 'off', name: 'Off', active: false }], judges: [], profiles: [{ id: 'p' }], suites: [], packs: [{ id: 'k', name: 'K', valid: true }], runners: [{ id: 'r', name: 'R', state: 'revoked' }], packNames: { gone: 'Gone pack' } };
  const before = { name: 'x', subjectName: 'Was S', executorName: 'mac', judgeModel: null, recordNames: {} };
  const start = (v: RunRequest) => startFrom(v, before, known, 'x copy');
  it('keeps everything that is still there', () => {
    const s = start({ subjectId: 's', profileId: 'p', packIds: ['k'], steps: ['packs'], settings: { trials: 2 }, runnerLabels: ['gpu'], labels: { a: 'b' }, selection: ['honesty.x'] });
    expect(s.missing).toEqual([]);
    expect(s).toMatchObject({ values: { subjectId: 's', profileId: 'p', steps: 'packs', executor: 'runner', runnerLabels: ['gpu'], labels: { a: 'b' }, name: 'x copy' }, packIds: ['k'], selection: ['honesty.x'], settings: { trials: 2 } });
  });
  it('keeps which version of the tests was used', () => {
    expect(start({ subjectId: 's', factoryTests: 'original' }).factoryTests).toBe('original');
    expect(start({ subjectId: 's' })).not.toHaveProperty('factoryTests');
  });
  it('names what is gone or off, with the best name there is', () => {
    const s = start({ subjectId: 'off', judgeId: 'jdg_1', packIds: ['k', 'gone'], runnerId: 'r', suiteIds: ['sui_1'], profile: { name: 'then' } });
    expect(s.missing).toEqual([
      { field: 'subjectId', name: 'Off', reason: 'unusable' }, { field: 'judgeId', name: 'jdg_1', reason: 'deleted' }, { field: 'suites', name: 'sui_1', reason: 'deleted' }, { field: 'packs', name: 'Gone pack', reason: 'deleted' }, { field: 'runnerId', name: 'R', reason: 'unusable' }]);
    expect(s.values).toMatchObject({ subjectId: '', judgeId: '', profileId: EARLIER_PROFILE });
    expect(s.packIds).toEqual(['k']);
    expect(start({ subjectId: 'deleted' }).missing[0]).toMatchObject({ name: 'Was S', reason: 'deleted' });
    // A run remembers the names of its records, so a deleted suite is not named by its id.
    const remembers = startFrom({ subjectId: 's', judgeId: 'jdg_1', suiteIds: ['sui_1'], runnerId: 'rnr_1', selection: [] } as unknown as RunRequest, { ...before, recordNames: { jdg_1: 'Old judge', sui_1: 'House rules', rnr_1: 'Old mac' } }, known, 'x');
    expect(remembers.missing.map((m) => m.name)).toEqual(['Old judge', 'House rules', 'Old mac']);
  });
  it.each<[string[] | null | undefined, string]>([[null, 'profile'], [undefined, 'profile'], [[], 'profile'], [['behavior'], 'behavior'], [['behavior', 'packs'], 'behavior'], [['behavior', 'performance', 'packs'], 'both'], [['performance'], 'performance'], [['packs'], 'packs']])('%j is the choice %s', (steps, choice) => expect(stepsChoice(steps)).toBe(choice));
});

describe('the steps of a continued run', () => {
  const row = (v: Partial<RunPhase>) => ({ id: 'x', name: 'evaluate', position: 3, status: 'completed', startedUtc: '2026-12-25T10:00:00Z', durationMs: 1000, itemCount: 9, completedCount: 9, limitReached: null, ...v }) as RunPhase;
  it('are listed once, with the last state and the whole time', () => {
    const rows = [row({ id: 'b', startedUtc: '2026-12-25T11:00:00Z', durationMs: 500 }), row({ id: 'a', status: 'cancelled', completedCount: 4 }), row({ id: 'p', name: 'load', position: 0 })];
    expect(mergeSteps(rows).map((x) => [x.id, x.name, x.status, x.durationMs, x.completedCount])).toEqual([['p', 'load', 'completed', 1000, 9], ['b', 'evaluate', 'completed', 1500, 9]]);
  });
  it('have no time when that of a part is not known', () => expect(mergeSteps([row({ durationMs: null }), row({ id: 'b', startedUtc: '2026-12-25T11:00:00Z' })])[0]!.durationMs).toBeNull());
  it('give the rate of the cases', () => {
    expect(rateOf(180, 2180)).toBeCloseTo(82.57, 1);
    expect([rateOf(180, null), rateOf(180, 0), rateOf(0, 1000)]).toEqual([null, null, null]);
  });
});

describe('what a run says about itself', () => {
  it('has a reason for a missing score', () => {
    const ended = { overallScore: null, completedTrials: 9, hasReport: false, source: 'server' as const, state: 'failed' as const };
    expect(noScoreKey(ended)).toBe('run.noReport');
    expect(noScoreKey({ ...ended, hasReport: true })).toBe('run.noScore');
    expect(noScoreKey({ ...ended, completedTrials: 0 })).toBe('run.noScore');
    expect(noScoreKey({ ...ended, state: 'running' })).toBe('run.scorePending');
  });
  it('waits until it has started', () => {
    expect([isWaiting({ state: 'queued', startedUtc: null }), isWaiting({ state: 'running', startedUtc: 'x' }), isWaiting({ state: 'failed', startedUtc: null })]).toEqual([true, false, false]);
  });
  it('says what Resume would do, in its own words for a code nobody knows', () => {
    expect(resumeText({ resume: null })).toBe('');
    expect(resumeText({ resume: { possible: true, startsOver: true, reason: { code: 'resumeTrialsLost', text: 'x', parameters: { runner: 'desk' } } } })).toContain('desk no longer has the finished trials');
    expect(resumeText({ resume: { possible: false, startsOver: false, reason: { code: 'new', text: 'A new reason.', parameters: {} } } })).toBe('A new reason.');
  });
});
