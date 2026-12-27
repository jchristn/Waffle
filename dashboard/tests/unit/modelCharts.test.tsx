import { fireEvent, render, screen } from '@testing-library/react';
import i18next from 'i18next';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import type { Translate } from '../../src/i18n/useText.ts';
import type { ModelProfile, ModelProfilePart, ValueSpread } from '../../src/api/types.ts';
import BoxPlot, { farApart, whiskers } from '../../src/charts/BoxPlot.tsx';
import { heat } from '../../src/charts/heat.ts';
import RadarChart, { namePlaces } from '../../src/charts/RadarChart.tsx';
import { labelPlace, logTicks, timeTicks } from '../../src/charts/scale.ts';
import ScatterPlot, { frontier, placeNames } from '../../src/charts/ScatterPlot.tsx';
import StackBars from '../../src/charts/StackBars.tsx';
import { exactly, MEASURES, measure, measureHelp, ofBest, partRows, ranked } from '../../src/views/analytics/measures.ts';
import { BestTiles, HostsNotice, SideBySide, SpeedCharts, UseCharts } from '../../src/views/analytics/ModelCharts.tsx';

const spread = (median: number, extra: Partial<ValueSpread> = {}): ValueSpread => ({ count: 30, mean: median, minimum: median / 4, p05: median / 3, p25: median / 2, median, p75: median * 2, p95: median * 3, maximum: median * 9, ...extra });
const part = (id: string, score: number | null): ModelProfilePart => ({ id, dimension: id.split('.')[0]!, score, trials: 4, solved: 2, medianAnswerMs: null, meanOutputTokens: null });
const profile = (model: string, extra: Partial<ModelProfile> = {}): ModelProfile => ({
  rankFrom: 1, rankTo: 1, pool: 1, model, harness: null, score: 0.5, runIds: ['run_1'], endpointHosts: ['one'], graded: 10, solved: 5, partial: 3, failed: 2, errors: 0, checksTotal: 20, checksPassed: 15, repeatedCases: 0, steadyCases: 0, requests: 10, retries: 0,
  inputTokens: 100, outputTokens: 1000, reasoningTokens: null, costUsd: null, tokensPerSecond: 50, answerMs: spread(2000), firstOutputMs: null, answerTokensPerSecond: spread(20), answerTokens: spread(100), dimensions: [], subDimensions: [], tests: [], ...extra,
});
const empty = profile('none', { score: null, graded: 0, solved: 0, partial: 0, failed: 0, checksTotal: 0, checksPassed: 0, requests: 0, inputTokens: 0, outputTokens: 0, tokensPerSecond: null, answerMs: null, answerTokensPerSecond: null, answerTokens: null, runIds: [], endpointHosts: [] });

describe('measures', () => {
  it('leave out what is not known instead of dividing by zero', () => {
    for (const m of MEASURES) expect([m.key, m.value(empty)]).toEqual([m.key, null]);
  });
  it('are computed per solved trial', () => {
    const p = profile('a', { costUsd: 1 });
    expect(['timePerSolved', 'tokensPerSolved', 'costPerSolved', 'solved', 'checks'].map((k) => measure(k).value(p))).toEqual([12000, 200, 0.2, 0.5, 0.75]);
  });
  it('need the time of every graded trial for the time per solved one', () => {
    expect(measure('timePerSolved').value(profile('a', { answerMs: spread(2000, { count: 9 }) }))).toBeNull();
  });
  it('say their unit, and the exact value where it is shortened', () => {
    const m = measure('tokens');
    expect([m.format(12345), exactly(m, 12345), m.axis!(12345)]).toEqual(['12.3K tokens', '12,345 tokens', '12.3K']);
    expect(exactly(measure('answer'), 90000)).toContain('90,000');
  });
  it('are explained, those of a trial as such', () => {
    const t: Translate = (key, params) => i18next.t(key, params ?? {});
    for (const m of MEASURES) expect(measureHelp(m, t), m.key).toMatch(/\.$/);
    for (const key of ['answer', 'slow', 'first']) expect(measure(key).text(t)).toMatch(/per trial$/);
  });
  it('rank the best first, whichever way is better', () => {
    const list = [profile('slow', { tokensPerSecond: 10, answerMs: spread(9) }), profile('fast', { tokensPerSecond: 90, answerMs: spread(1) }), empty];
    expect(ranked(list, measure('speed')).map((r) => r.profile.model)).toEqual(['fast', 'slow']);
    expect(ranked(list, measure('answer')).map((r) => r.profile.model)).toEqual(['fast', 'slow']);
  });
  it('are compared with the best one, and shares with the whole', () => {
    const list = [profile('a', { tokensPerSecond: 100, answerMs: spread(1000) }), profile('b', { tokensPerSecond: 25, answerMs: spread(4000) })];
    expect([ofBest(measure('speed'), 25, list), ofBest(measure('answer'), 4000, list), ofBest(measure('score'), 0.5, list), ofBest(measure('tokens'), 0, [])]).toEqual([0.25, 0.25, 0.5, 1]);
  });
  it('find the tests on which models differ', () => {
    const rows = partRows([profile('a', { tests: [part('x.a', 1), part('x.b', 1), part('x.c', 1)] }), profile('b', { tests: [part('x.a', 0.5), part('x.b', null)] })], 'tests');
    expect(rows).toEqual([{ id: 'x.a', dimension: 'x', scores: [1, 0.5], gap: 0.5, mean: 0.75 }]);
    expect(partRows([profile('a', { tests: [part('x.a', 1)] })], 'tests')).toHaveLength(1);
    expect(partRows([], 'tests')).toEqual([]);
  });
});

describe('scales and places', () => {
  it('have ticks around the values on a logarithmic scale', () => {
    expect(logTicks(3, 40)).toEqual([2, 5, 10, 20, 50]);
    expect(logTicks(10, 10)).toEqual([10, 100]);
    for (const [a, b] of [[0, 5], [-1, 5], [Number.NaN, 1], [1, Infinity]] as const) expect(logTicks(a, b)).toEqual([1, 10]);
  });
  it('have round steps of time', () => {
    expect(timeTicks(0, 500000, false)).toEqual([0, 300000, 600000]);
    expect(timeTicks(0, 42000, false)).toEqual([0, 15000, 30000, 45000]);
    expect(timeTicks(1500, 400000, true)).toEqual([1000, 2000, 5000, 10000, 20000, 60000, 120000, 300000, 600000]);
    // Every range gives at least two rising ticks around it.
    for (const log of [true, false]) for (const low of [0, 0.2, 1, 999, 60000, 9e7]) for (const high of [0, 0.5, 1, 1001, 3.7e6, 8.6e8, 9e9]) {
      const ticks = timeTicks(low, high, log), positive = !log || Math.min(low, high) > 0;
      expect(ticks.length, `${low} ${high}`).toBeGreaterThan(1);
      expect(ticks.every((v, i) => Number.isFinite(v) && (i === 0 || v > ticks[i - 1]!)), `${low} ${high} rising`).toBe(true);
      if (positive) expect([ticks[0]! <= Math.min(low, high), ticks.at(-1)! >= Math.max(low, high)], `${low} ${high} ${log}`).toEqual([true, true]);
    }
  });
  it('keep a label inside the chart', () => {
    expect([labelPlace(100, 'ten', 200), labelPlace(198, '0123456789', 200), labelPlace(0, '0123456789', 200), labelPlace(5, 'far too long for it', 20)]).toEqual([100, 165, 35, 10]);
  });
  it('find the models that no other one beats in both values', () => {
    const p = [{ n: 'a', x: 1, y: 9 }, { n: 'b', x: 5, y: 5 }, { n: 'c', x: 4, y: 4 }, { n: 'd', x: 9, y: 1 }, { n: 'e', x: 9, y: 1 }];
    const names = (moreX: boolean, moreY: boolean) => frontier(p, moreX, moreY).map((q) => q.n).join('');
    expect([names(true, true), names(false, true), names(true, false)]).toEqual(['abde', 'a', 'de']);
  });
  it('put no name over another or outside the chart', () => {
    const area = { x: 0, y: 0, w: 300, h: 200 };
    const crowd = placeNames(Array.from({ length: 12 }, () => ({ px: 150, py: 100, name: 'a model with a name' })), area);
    expect(crowd.filter((x) => x !== null).length).toBeLessThan(5);
    expect(placeNames([{ px: 290, py: 100, name: 'at the edge' }], area)[0]!.anchor).toBe('end');
  });
  it('shade by share and never beyond', () => {
    expect([heat(-1), heat(0), heat(2), heat(Number.NaN)].map((x) => /(\d+)%/.exec(x)![1])).toEqual(['0', '0', '45', '0']);
  });
});

const tip = () => screen.queryByTestId('tip');
describe('charts of models', () => {
  it('show the spread, with the extremes when there are few values', () => {
    expect([whiskers(spread(6)), whiskers(spread(4, { p05: null, p95: null }))]).toEqual([[2, 18], [1, 36]]);
    expect([farApart([{ spread: spread(1) }, { spread: spread(100) }]), farApart([{ spread: spread(1) }, { spread: spread(2) }]), farApart([])]).toEqual([true, false, false]);
    render(<BoxPlot title="Times" nameHead="Model" format={String} rows={[{ key: 'a', name: 'Model a', spread: spread(6) }, { key: 'b', name: 'Zero', spread: spread(0) }]} />);
    fireEvent.pointerEnter(screen.getByRole('group', { name: /^Model a/ }));
    expect(tip()!.textContent).toContain('Median 6');
    fireEvent.click(screen.getByRole('button', { name: 'Logarithmic scale' }));
    expect(document.body.innerHTML).not.toContain('NaN');
    fireEvent.click(screen.getByRole('button', { name: 'Show table' }));
    expect(screen.getAllByRole('row')).toHaveLength(3);
  });
  it('split a bar, also one without anything in it', () => {
    render(<StackBars title="Split" nameHead="Model" share format={String} parts={[{ name: 'In', color: 'red' }, { name: 'Out', color: 'blue' }]} rows={[{ key: 'a', name: 'Model a', values: [1, 3] }, { key: 'b', name: 'Model b', values: [0, 0] }]} />);
    fireEvent.pointerEnter(screen.getByRole('group', { name: /^Model a/ }));
    expect(tip()!.textContent).toBe('Model aIn 1 (25%)Out 3 (75%)Total 4');
    expect(document.body.innerHTML).not.toContain('NaN');
  });
  it('open a point by mouse and keyboard, and tell which ones are beaten', () => {
    const pick = vi.fn();
    const axis = { name: 'Speed', format: String, more: true };
    const { container, rerender } = render(<ScatterPlot title="T" nameHead="Model" frontierName="Best" x={axis} y={{ ...axis, name: 'Score' }} points={[{ key: 'a', name: 'Model a', x: 1, y: 1 }, { key: 'b', name: 'Model b', x: 2, y: 2, onPick: pick }]} />);
    const best = screen.getByRole('button', { name: /^Model b: Speed 2, Score 2\. Best/ });
    fireEvent.pointerEnter(best);
    expect(tip()!.textContent).toContain('Best');
    fireEvent.click(best);
    fireEvent.keyDown(best, { key: 'Enter' });
    expect(pick).toHaveBeenCalledTimes(2);
    fireEvent.keyDown(best, { key: 'Escape' });
    expect(tip()).toBeNull();
    for (const points of [[], [{ key: 'a', name: 'One', x: 0, y: 0 }], [{ key: 'a', name: 'One', x: 5, y: 1 }, { key: 'b', name: 'Two', x: 5, y: 1 }]]) {
      rerender(<ScatterPlot title="T" nameHead="Model" frontierName="Best" x={axis} y={axis} points={points} />);
      expect(container.innerHTML).not.toMatch(/NaN|Infinity/);
    }
  });
  it('number the axes when their names have no room', () => {
    const names = Array.from({ length: 21 }, (_, i) => `Zusammenfassung ${i}`);
    expect(namePlaces(names, 160, 150, 60, 320)).toBeNull();
    expect(namePlaces(['Left', 'Right', 'Top'], 200, 150, 90, 400)).toHaveLength(3);
    render(<RadarChart title="T" axes={names.map((name) => ({ key: name, name }))} series={[{ key: 'x', name: 'X', color: 'red', points: names.map(() => ({ place: 1, value: 1, text: '1' })) }]} />);
    expect(screen.getAllByRole('listitem').map((x) => x.textContent)).toEqual(names);
  });
  it('draw no shape with a gap in it', () => {
    const axes = ['a', 'b', 'c'].map((key) => ({ key, name: `Axis ${key}` })), at = (place: number) => ({ place, value: place, text: `${place}` });
    const { container } = render(<RadarChart title="T" axes={axes} series={[{ key: 'x', name: 'Whole', color: 'red', points: [at(1), at(0.5), at(2)] }, { key: 'y', name: 'Gap', color: 'blue', points: [at(1), null, at(1)] }]} />);
    expect(container.querySelectorAll('polygon.line')).toHaveLength(1);
    fireEvent.pointerEnter(screen.getByRole('img', { name: 'Axis b: Whole 0.5, Gap -' }));
    expect(tip()!.textContent).toBe('Axis bWhole 0.5Gap -');
  });
});

describe('views', () => {
  const show = (view: React.ReactNode) => render(<MemoryRouter>{view}</MemoryRouter>);
  it('say why there is nothing to draw', () => {
    const { unmount } = show(<SpeedCharts profiles={[empty]} />);
    expect(screen.getByText(/These runs have no times/)).toBeTruthy();
    unmount();
    show(<UseCharts profiles={[empty]} />);
    expect(screen.getByText(/no token counts/)).toBeTruthy();
  });
  it('warn when the models ran on different computers', () => {
    const { unmount } = show(<SpeedCharts profiles={[profile('a'), profile('b', { endpointHosts: ['two'] })]} />);
    expect(screen.getByText(/different computers \(one and two\)/)).toBeTruthy();
    unmount();
    show(<SpeedCharts profiles={[profile('a'), profile('b')]} />);
    expect(screen.queryByText(/different computers/)).toBeNull();
  });
  it('name the computers only where times of several are compared', () => {
    const { container, rerender } = render(<HostsNotice profiles={[profile('a'), profile('b', { endpointHosts: ['two'] })]} />);
    expect(container.textContent).toContain('one and two');
    rerender(<HostsNotice profiles={[profile('a'), { ...empty, endpointHosts: ['two'] }]} />);
    expect(container.textContent).toBe('');
  });
  it('explain the best values with the exact number', () => {
    show(<BestTiles profiles={[profile('a', { answerMs: spread(90000) }), profile('b', { answerMs: spread(99000) })]} />);
    expect(screen.getByText('Shortest response time per trial').closest('.tile')!.getAttribute('data-hint')).toContain('90,000');
  });
  it('compare up to four models, and one that stays keeps its color', () => {
    show(<SideBySide entries={[]} profiles={['a', 'b', 'c', 'd', 'e'].map((m) => profile(m))} />);
    const pick = (name: string) => screen.getByRole<HTMLButtonElement>('button', { name });
    const color = (name: string) => pick(name).querySelector<HTMLElement>('.key-box')?.style.background;
    const before = color('b');
    fireEvent.click(pick('a'));
    expect(color('b')).toBe(before);
    fireEvent.click(pick('d'));
    fireEvent.click(pick('e'));
    expect([pick('a').disabled, pick('e').getAttribute('aria-pressed')]).toEqual([true, 'true']);
    for (const name of ['b', 'c', 'd', 'e']) fireEvent.click(pick(name));
    expect(screen.getByText('Choose at least one model.')).toBeTruthy();
  });
});
