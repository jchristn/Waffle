import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import type { LeaderboardEntry, LeaderboardScore } from '../../src/api/types.ts';
import BarList from '../../src/charts/BarList.tsx';
import ColumnChart from '../../src/charts/ColumnChart.tsx';
import LineChart from '../../src/charts/LineChart.tsx';
import ScorePlot from '../../src/charts/ScorePlot.tsx';
import { tipPlace, tipText } from '../../src/charts/Tip.tsx';
import Waterfall from '../../src/charts/Waterfall.tsx';
import { closeRace, countedDimensions, entryName, notCounted, scoreOf, shownDimensions } from '../../src/views/analytics/leaderboard.ts';

const score = (dimension: string, extra: Partial<LeaderboardScore> = {}): LeaderboardScore => ({ dimension, score: 0.5, low: 0.4, high: 0.6, cases: 9, confidence: 'high', subDimensions: 2, comparable: true, ranked: true, judgeModel: null, runId: 'run_1', runName: 'Run', atUtc: '2026-01-01T00:00:00Z', ...extra });
const entry = (model: string, extra: Partial<LeaderboardEntry> = {}): LeaderboardEntry => ({ rank: 1, model, harness: null, provider: null, subjectId: null, subjectName: null, score: 0.5, low: 0.4, high: 0.6, cases: 9, runs: 1, tokensPerSecond: null, lastUtc: '2026-01-01T00:00:00Z', dimensions: [], missingDimensions: [], ...extra });

describe('leaderboard', () => {
  it('names the program that used a model', () => {
    expect([entryName(entry('a')), entryName(entry('a', { harness: 'codex' }))]).toEqual(['a', 'a (codex)']);
  });
  it('puts the dimensions that count first, also those that a model lacks', () => {
    const entries = [entry('a', { dimensions: [score('writing'), score('agency', { ranked: false })] }), entry('b', { rank: null, missingDimensions: ['safety', 'writing'] })];
    expect(countedDimensions(entries)).toEqual(['safety', 'writing']);
    expect(shownDimensions(entries)).toEqual(['safety', 'writing', 'agency']);
    expect([scoreOf(entries[0]!, 'agency')?.score, scoreOf(entries[1]!, 'agency')]).toEqual([0.5, undefined]);
  });
  it('says when the first two cannot be told apart', () => {
    const at = (rank: number | null, low: number | null, high: number | null) => entry('m', { rank, low, high });
    expect(closeRace([])).toBe(false);
    expect(closeRace([at(1, 0.8, 0.9)])).toBe(false);
    expect(closeRace([at(1, 0.8, 0.9), at(null, 0.8, 0.9)])).toBe(false);
    expect(closeRace([at(1, 0.8, 0.9), at(2, 0.6, 0.79)])).toBe(false);
    expect(closeRace([at(1, 0.8, 0.9), at(2, 0.6, 0.8)])).toBe(true);
    expect(closeRace([at(1, null, null), at(2, 0.6, 0.7)])).toBe(true);
  });
  it('tells why a score does not count', () => {
    expect([notCounted({ ranked: true, comparable: true }), notCounted({ ranked: false, comparable: true }), notCounted({ ranked: false, comparable: false })]).toEqual([null, 'rare', 'covers']);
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
