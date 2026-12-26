import { describe, expect, it } from 'vitest';
import type { Trial } from '../../src/api/types.ts';
import { isReplay, onlyMeasured, partCost, runTotals, tokenParts } from '../../src/utils/runNumbers.ts';
import { TIME_PARTS, trialTime } from '../../src/utils/trialTime.ts';
import { runningSteps } from '../../src/views/NewRun.tsx';

const times = { queueMs: 10, setupMs: 1, requestWaitMs: 20, retryWaitMs: 5, firstOutputWaitMs: 30, generatingMs: 40, responseMs: 0, toolMs: 6, gradingMs: 2, cleanupMs: 1, otherMs: 3, totalMs: 118, missing: {} };
type Times = Parameters<typeof trialTime>[0];
const time = (change: Partial<Trial> = {}) => trialTime({ ...times, ...change } as Times);

describe('the time of a trial', () => {
  it('has parts that add up to the total, in order, without those that took none', () => {
    const { total, parts, unknown } = time();
    expect(parts.reduce((n, p) => n + p.ms, 0)).toBe(total);
    expect(parts.map((p) => p.name)).toEqual(TIME_PARTS.filter((x) => x !== 'responseMs'));
    expect(unknown).toEqual([]);
  });
  it('names parts without a time, but not those that do not apply', () => {
    const { unknown } = time({ firstOutputWaitMs: null, generatingMs: null, responseMs: 70, toolMs: null, gradingMs: null, missing: { firstOutputWaitMs: 'endpointDidNotStream', generatingMs: 'endpointDidNotStream', toolMs: 'notApplicable' } });
    expect(unknown).toEqual(['firstOutputWaitMs', 'generatingMs']);
  });
  it('is not divided when the total is not known or not a time', () => {
    for (const totalMs of [null, NaN, -1, Infinity, undefined]) expect(time({ totalMs: totalMs as number })).toEqual({ total: null, parts: [], unknown: [] });
  });
  it('leaves out values that cannot be times', () => {
    expect(time({ queueMs: -5, setupMs: NaN }).parts.map((p) => p.name)).not.toContain('queueMs');
    expect(time({ missing: null as unknown as Record<string, string> }).unknown).toEqual([]);
  });
});

const run = {
  inputTokens: 100, outputTokens: 10, requests: 4, estimatedCostUsd: 1 as number | null, measurementRequests: 0, measurementInputTokens: 0, measurementOutputTokens: 0, measurementCostUsd: null, packRequests: 0, packInputTokens: 0, packOutputTokens: 0, packCostUsd: null,
  judgeRequests: 0, judgeInputTokens: null, judgeOutputTokens: null, judgeCostUsd: null, earlierRequests: 0, earlierInputTokens: 0, earlierOutputTokens: 0, earlierCostUsd: null,
};
const none = { ...run, inputTokens: 0, outputTokens: 0, requests: 0, estimatedCostUsd: null };
const judge = { judgeRequests: 2, judgeInputTokens: 7, judgeOutputTokens: 3, judgeCostUsd: 0.25 };

describe('the totals of a run', () => {
  it('are those of the cases when there is nothing else', () => {
    expect(runTotals(run)).toEqual({ tokens: 110, requests: 4, costUsd: 1, unknown: [], parts: [{ part: 'cases', requests: 4, tokens: 110, costUsd: 1 }], without: null });
  });
  it('have every part once and name it', () => {
    const all = runTotals({ ...run, ...judge, measurementRequests: 2, measurementInputTokens: 50, measurementOutputTokens: 5, measurementCostUsd: 0.5, packRequests: 3, packInputTokens: 20, packOutputTokens: 1, packCostUsd: 2, earlierRequests: 13, earlierInputTokens: 1000, earlierOutputTokens: 100, earlierCostUsd: 4 });
    expect(all).toMatchObject({ tokens: 110 + 10 + 55 + 21 + 1100, requests: 24, costUsd: 7.75, unknown: [] });
    expect(all.parts.map((x) => x.part)).toEqual(['cases', 'measurements', 'packs', 'judge', 'earlier']);
  });
  it('have no cost when a part of it is not known, and say which', () => {
    expect(runTotals({ ...run, estimatedCostUsd: null })).toMatchObject({ costUsd: null, unknown: ['cases'] });
    expect(runTotals({ ...run, measurementRequests: 1 })).toMatchObject({ costUsd: null, unknown: ['measurements'] });
    expect(runTotals({ ...run, ...judge, judgeCostUsd: null })).toMatchObject({ costUsd: null, unknown: ['judge'], tokens: 120 });
    expect(runTotals({ ...run, judgeRequests: 1 })).toMatchObject({ costUsd: null, unknown: ['judge'] });
    expect(runTotals({ ...run, earlierInputTokens: 1 }).costUsd).toBeNull();
    expect(runTotals(none)).toEqual({ tokens: 0, requests: 0, costUsd: null, parts: [], unknown: [], without: null });
  });
  it('come with those without the judge, whose missing prices hide nothing', () => {
    expect(runTotals({ ...run, ...judge })).toMatchObject({ tokens: 120, requests: 6, costUsd: 1.25, without: { tokens: 110, requests: 4, costUsd: 1 } });
    expect(runTotals({ ...run, ...judge, judgeCostUsd: null })).toMatchObject({ costUsd: null, without: { tokens: 110, requests: 4, costUsd: 1 } });
    // Without prices of the model neither cost is known.
    expect(runTotals({ ...run, ...judge, estimatedCostUsd: null }).without!.costUsd).toBeNull();
    // Nothing is left of a replay.
    expect(runTotals({ ...none, ...judge }).without).toEqual({ tokens: 0, requests: 0, costUsd: null });
  });
  it('leave the judge out of the parts that were given up too', () => {
    const earlier = { earlierRequests: 13, earlierInputTokens: 1000, earlierOutputTokens: 100, earlierJudgeRequests: 3, earlierJudgeInputTokens: 200, earlierJudgeOutputTokens: 20 };
    expect(runTotals({ ...run, ...earlier, earlierCostUsd: 4, earlierCostWithoutJudgeUsd: 3 })).toMatchObject({ tokens: 1210, requests: 17, costUsd: 5, without: { tokens: 990, requests: 14, costUsd: 4 } });
    expect(runTotals({ ...run, ...earlier, earlierCostUsd: null, earlierCostWithoutJudgeUsd: 3 })).toMatchObject({ costUsd: null, without: { costUsd: 4 } });
    expect(runTotals({ ...run, ...earlier, earlierCostUsd: null, earlierCostWithoutJudgeUsd: null }).without!.costUsd).toBeNull();
  });
  it('of a command that says nothing about tokens have no unknown price', () => {
    expect(runTotals({ ...none, packRequests: 10 })).toMatchObject({ tokens: 0, requests: 10, costUsd: null, unknown: [] });
  });
  it('of a run that only measured have the cost of the measurement, as on the server', () => {
    expect(runTotals({ ...none, measurementRequests: 1, measurementInputTokens: 6, measurementCostUsd: 2 })).toMatchObject({ tokens: 6, costUsd: 2 });
  });
  it('of a replay are those of the judge', () => {
    expect(runTotals({ ...none, ...judge })).toMatchObject({ tokens: 10, costUsd: 0.25 });
    expect([isReplay({ source: 'replay' }), isReplay({ source: 'server' })]).toEqual([true, false]);
  });
  it('tell a run that only measured from one that failed early', () => {
    expect(onlyMeasured({ caseCount: 0, trialCount: 0, measurementRequests: 5 })).toBe(true);
    expect(onlyMeasured({ caseCount: 0, trialCount: 0, measurementRequests: 0 })).toBe(false);
    expect(onlyMeasured({ caseCount: 0, trialCount: 0, measurementRequests: 5, packTrials: 6 })).toBe(false);
    expect(onlyMeasured({ caseCount: 1, trialCount: 3, measurementRequests: 5 })).toBe(false);
  });
});

describe('sums over runs', () => {
  const group = { inputTokens: 110, outputTokens: 25, measurementInputTokens: 60, measurementOutputTokens: 5, measurementCostUsd: 0.25, judgeInputTokens: 10, judgeOutputTokens: 5, judgeCostUsd: 0.5 };
  it('divide tokens into parts that add up to all', () => {
    expect(tokenParts([group, group])).toEqual([80, 30, 130, 30]);
    expect(tokenParts([group]).reduce((a, b) => a + b, 0)).toBe(135);
    expect(tokenParts([])).toEqual([0, 0, 0, 0]);
  });
  it('do not turn an unknown cost of a part into zero', () => {
    expect(partCost([group, { measurementCostUsd: null }], 'measurementCostUsd')).toBe(0.25);
    expect(partCost([group, group], 'judgeCostUsd')).toBe(1);
    expect(partCost([{ judgeCostUsd: null }], 'judgeCostUsd')).toBeNull();
  });
});

describe('the steps of a plan', () => {
  type Plan = Parameters<typeof runningSteps>[0];
  const plan = (change: object = {}) => ({ trials: 3, performance: null, settings: [], ...change }) as unknown as Plan;
  it('are those that do something', () => {
    expect(runningSteps(plan(), {})).toEqual(['run', 'behavior']);
    expect(runningSteps(plan(), { judgeId: 'j', packIds: ['p'] })).toEqual(['run', 'behavior', 'judging', 'packs']);
    expect(runningSteps(plan({ trials: 0, performance: {} }), { judgeId: 'j' })).toEqual(['run', 'performance']);
    expect(runningSteps(plan({ settings: [{ name: 'judge', value: 'Main judge' }] }), {})).toContain('judging');
  });
});
