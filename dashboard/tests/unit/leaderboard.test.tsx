import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import type { LeaderboardEntry, LeaderboardScore } from '../../src/api/types.ts';
import BarList from '../../src/charts/BarList.tsx';
import ColumnChart from '../../src/charts/ColumnChart.tsx';
import LineChart from '../../src/charts/LineChart.tsx';
import ScorePlot from '../../src/charts/ScorePlot.tsx';
import { tipPlace, tipText } from '../../src/charts/Tip.tsx';
import Waterfall from '../../src/charts/Waterfall.tsx';
import i18next from '../../src/i18n/index.ts';
import type { Translate } from '../../src/i18n/useText.ts';
import { spreadOut } from '../../src/views/analytics/TestQuality.tsx';
import { aloneInFront, behaviorDimensions, countedDimensions, countedSuites, entryName, leaders, notCounted, pairsOf, placedName, poolsOf, rankText, scoreOf, shownDimensions, suitesText } from '../../src/views/analytics/leaderboard.ts';

const t: Translate = (key, params) => i18next.t(key, params ?? {});
const score = (dimension: string, extra: Partial<LeaderboardScore> = {}): LeaderboardScore => ({ dimension, score: 0.5, low: 0.4, high: 0.6, cases: 9, confidence: 'high', subDimensions: 2, capability: true, comparable: true, ranked: true, judgeModel: null, runId: 'run_1', runName: 'Run', atUtc: '2026-01-01T00:00:00Z', ...extra });
const entry = (model: string, extra: Partial<LeaderboardEntry> = {}): LeaderboardEntry => ({ rankFrom: 1, rankTo: 1, groups: [1], pool: 1, poolModels: 2, smallestDifference: 0.06, reasons: [], notMeasured: [], casesTooLong: 0, runId: 'run_1', setup: { hardware: null, quantization: null, parameterSize: null, contextTokens: null, trials: 3, seed: 2026, maxContextTokens: 16000, maxToolIterations: 12, temperature: 0, topP: null, maxTokens: null, reasoningEffort: null, suiteVersions: {} }, comparisons: [], model, harness: null, provider: null, subjectId: null, subjectName: null, score: 0.5, low: 0.4, high: 0.6, cases: 9, runs: 1, tokensPerSecond: null, lastUtc: '2026-01-01T00:00:00Z', dimensions: [], ...extra });

describe('leaderboard', () => {
  it('names the program that used a model', () => {
    expect([entryName(entry('a')), entryName(entry('a', { harness: 'codex' }))]).toEqual(['a', 'a (codex)']);
  });
  it('says a rank as the places that the results allow', () => {
    expect([[2, 5], [3, 3], [null, null]].map(([rankFrom, rankTo]) => rankText({ rankFrom: rankFrom!, rankTo: rankTo! }, t))).toEqual(['2 to 5', '3', null]);
    expect([placedName(entry('a', { rankFrom: 1, rankTo: 2 }), t), placedName(entry('b', { rankFrom: null, rankTo: null }), t)]).toEqual(['1 to 2: a', 'b']);
  });
  it('gives a first place to one model only when no other can have it', () => {
    const shared = [entry('a', { rankTo: 2 }), entry('b', { rankTo: 2 }), entry('c', { rankFrom: 3, rankTo: 3 })];
    expect(leaders(shared).map((e) => e.model)).toEqual(['a', 'b']);
    expect(shared.some(aloneInFront)).toBe(false);
    expect([entry('a'), entry('b', { rankFrom: 2, rankTo: 2 })].map(aloneInFront)).toEqual([true, false]);
    expect(aloneInFront({ rankFrom: null, rankTo: null })).toBe(false);
  });
  it('keeps pools apart, and models without a rank out of them', () => {
    const list = [entry('a'), entry('b', { pool: 2 }), entry('c'), entry('d', { rankFrom: null, rankTo: null, pool: 0 })];
    expect(poolsOf(list).map((p) => [p.pool, p.entries.map((e) => e.model)])).toEqual([[1, ['a', 'c']], [2, ['b']]]);
    expect(poolsOf([])).toEqual([]);
  });
  it('puts the dimensions that count first and behavior apart', () => {
    const entries = [entry('a', { dimensions: [score('writing', { ranked: false, capability: false }), score('tools'), score('agency', { ranked: false }), score('code')] }), entry('b')];
    expect(countedDimensions(entries)).toEqual(['code', 'tools']);
    expect(shownDimensions(entries)).toEqual(['code', 'tools', 'agency']);
    expect(behaviorDimensions(entries)).toEqual(['writing']);
    expect([scoreOf(entries[0]!, 'agency')?.score, scoreOf(entries[1]!, 'agency')]).toEqual([0.5, undefined]);
    // Ranked by a behavior alone, it is the score.
    expect(shownDimensions([entry('a', { dimensions: [score('safety', { capability: false })] })])).toEqual(['safety']);
  });
  it('lists every pair once, the higher score first', () => {
    const to = (model: string, difference: number, harness: string | null = null) => ({ model, harness, difference, standardError: 0.02, pValue: 0.5, separable: false });
    const pairs = pairsOf([entry('low', { score: 0.4, comparisons: [to('high', -0.3), to('mid', -0.1, 'codex')] }), entry('high', { score: 0.7, comparisons: [to('low', 0.3), to('mid', 0.2, 'codex')] }), entry('mid', { harness: 'codex', score: 0.5, comparisons: [to('low', 0.1), to('high', -0.2)] })]);
    expect(pairs.map((p) => [entryName(p.first), entryName(p.second), p.comparison.difference])).toEqual([['high', 'low', 0.3], ['high', 'mid (codex)', 0.2], ['mid (codex)', 'low', 0.1]]);
    expect(new Set(pairs.map((p) => p.key)).size).toBe(3);
  });
  it('names the versions of the suites in one order', () => expect([suitesText({ suiteVersions: { tools: '5', code: '4' } }), suitesText({ suiteVersions: {} })]).toEqual(['code 4, tools 5', '']));
  it('shortens the versions to one when every suite that counts has the same', () => {
    const e = (suiteVersions: Record<string, string>) => countedSuites(entry('a', { setup: { ...entry('a').setup, suiteVersions }, dimensions: [score('code'), score('tools'), score('safety', { ranked: false })] }));
    expect([e({ tools: '4', code: '4', safety: '2' }), e({ tools: '5', code: '4', safety: '2' }), e({})]).toEqual(['4', 'code 4, tools 5', '']);
  });
  it('tells why a score does not count', () => {
    const why = (ranked: boolean, comparable: boolean, capability = true) => notCounted({ ranked, comparable, capability });
    expect([why(true, true), why(false, true), why(false, false), why(false, true, false), why(true, true, false)]).toEqual([null, 'rare', 'covers', 'behaviorOnly', null]);
  });
});

describe('distribution of tests', () => {
  it('counts every value once, with both ends in a step', () => {
    expect(spreadOut([0, 0.05, 0.1, 0.3, 0.95, 1], 0, 1).map((b) => b.count)).toEqual([2, 1, 0, 1, 0, 0, 0, 0, 0, 2]);
    expect(spreadOut([-1, -0.2, 0, 1], -1, 1).map((b) => b.count)).toEqual([1, 0, 0, 0, 1, 1, 0, 0, 0, 1]);
  });
});

describe('readouts', () => {
  const tip = () => screen.queryByTestId('tip');
  it('stay inside the window', () => {
    expect(tipPlace(100, 100, 1000, 800)).toEqual({ left: 114, top: 114 });
    expect(tipPlace(900, 700, 1000, 800)).toEqual({ right: 114, bottom: 114 });
    expect(tipPlace(300, 100, 390, 800)).toEqual({ left: 8, right: 8, top: 114 });
  });
  it('read as one sentence', () => {
    expect(tipText({ title: 'A', rows: [{ name: 'Score', value: '5' }, { value: '6' }], note: 'Why' })).toBe('A: Score 5, 6. Why');
  });
  it('of a bar shows its details, follows the pointer and closes', () => {
    const pick = vi.fn();
    render(<BarList title="Tokens" nameHead="Model" valueHead="Tokens" format={() => '1K'} formatFull={(v) => `${v} tokens`} rows={[{ key: 'a', name: 'Model a', value: 1234, details: [{ name: 'Requests', value: '7' }], hint: 'No prices' }, { key: 'b', name: 'Model b', value: 0, onPick: pick }]} />);
    expect(tip()).toBeNull();
    const bar = screen.getByRole('group', { name: 'Model a: Tokens 1234 tokens, Requests 7. No prices' });
    fireEvent.pointerEnter(bar);
    expect(tip()!.textContent).toBe('Model aTokens 1234 tokensRequests 7No prices');
    fireEvent.keyDown(document, { key: 'Escape' });
    expect(tip()).toBeNull();
    fireEvent.pointerEnter(bar);
    fireEvent.pointerLeave(bar);
    expect(tip()).toBeNull();
    fireEvent.pointerEnter(bar);
    fireEvent.scroll(window);
    expect(tip()).toBeNull();
    const button = screen.getByRole('button', { name: /^Model b/ });
    fireEvent.pointerEnter(button);
    expect(tip()!.textContent).toContain('Model b');
    fireEvent.click(button);
    expect(pick).toHaveBeenCalledOnce();
  });
  it('of a touch stays until the next touch elsewhere', () => {
    render(<BarList title="Tokens" nameHead="Model" valueHead="Tokens" format={String} rows={[{ key: 'a', name: 'Model a', value: 1 }]} />);
    const bar = screen.getByRole('group', { name: /^Model a/ });
    fireEvent.pointerEnter(bar, { pointerType: 'touch' });
    fireEvent.pointerDown(bar, { pointerType: 'touch' });
    fireEvent.pointerLeave(bar, { pointerType: 'touch' });
    expect(tip()).not.toBeNull();
    fireEvent.pointerDown(document.body);
    expect(tip()).toBeNull();
  });
  it('of a score has its interval and confidence, and of several scores a line for each', () => {
    const { unmount } = render(<ScorePlot title="Scores" rows={[{ key: 'a', name: 'Safety', entries: [{ score: 0.5, low: 0.4, high: 0.6 }], confidence: 'low', details: [{ name: 'Cases', value: '9' }] }]} />);
    fireEvent.pointerEnter(screen.getByRole('group', { name: /^Safety/ }));
    expect(tip()!.textContent).toBe('SafetyScore 50%95% interval 40% - 60%Confidence LowCases 9');
    unmount();
    render(<ScorePlot title="Scores" series={['Old', 'New']} rows={[{ key: 'a', name: 'Safety', entries: [{ score: 0.5, low: null, high: null }, { score: 0.7, low: 0.6, high: 0.8 }] }]} />);
    fireEvent.pointerEnter(screen.getByRole('group', { name: /^Safety/ }));
    expect(tip()!.textContent).toBe('SafetyOld 50%New 70% (60% - 80%)');
  });
  it('of a line has the interval and what the point carries', () => {
    const { container, rerender } = render(<LineChart title="T" xName="X" formatX={String} formatY={(v) => v.toFixed(0)} formatFull={(v) => v.toFixed(1)} series={[{ name: 'A', points: [{ x: 1, y: 2, low: 1, high: 3, details: [{ name: 'Run', value: 'r' }] }] }, { name: 'B', points: [{ x: 2, y: 5 }] }]} />);
    const svg = () => container.querySelector('.plot svg')!;
    fireEvent.keyDown(svg(), { key: 'ArrowRight' });
    expect(tip()!.textContent).toBe('1A 2.095% interval 1.0 - 3.0Run r');
    rerender(<LineChart title="T" xName="X" formatX={String} formatY={(v) => v.toFixed(0)} series={[{ name: 'A', points: [{ x: 1, y: 2, low: 1, high: 3 }] }, { name: 'B', points: [{ x: 1, y: 5 }] }]} />);
    expect(tip()!.textContent).toBe('1A 2 (1 - 3)B 5');
  });
  it('of a column has a total only when every part is known', () => {
    const { container } = render(<ColumnChart title="T" xName="Day" format={() => 'short'} formatFull={String} parts={[{ name: 'In', color: 'red' }, { name: 'Out', color: 'blue' }]} data={[{ key: 'a', label: 'Monday', axis: 'M', values: [1, 2] }, { key: 'b', label: 'Tuesday', axis: 'T', values: [1, null], extra: [{ name: 'Mean', value: '4' }] }]} />);
    const columns = container.querySelectorAll('.column');
    fireEvent.pointerEnter(columns[0]!);
    expect(tip()!.textContent).toBe('MondayIn 1Out 2Total 3');
    fireEvent.pointerEnter(columns[1]!);
    expect(tip()!.textContent).toBe('TuesdayIn 1Out -Mean 4');
  });
  it('of a timeline has the start, the duration and the status', () => {
    render(<Waterfall title="T" onSelect={() => undefined} bars={[{ id: 'a', kind: 'request', name: 'model', status: 'failed', start: 100, duration: 50 }, { id: 'b', kind: 'check', name: 'exact', start: null, duration: null }]} />);
    fireEvent.pointerEnter(screen.getByRole('option', { name: /model/ }));
    expect(tip()!.textContent).toMatch(/^modelKind RequestStart in the run 0 msDuration 50 msStatus Failed$/);
    fireEvent.pointerEnter(screen.getByRole('option', { name: /exact/ }));
    expect(tip()!.textContent).toMatch(/^exactKind CheckDuration /);
  });
});
