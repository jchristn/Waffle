import { describe, expect, it } from 'vitest';
import type { Trial } from '../../src/api/types.ts';
import { isReplay, measuredCost, onlyMeasured, runTotals, tokenParts } from '../../src/utils/runNumbers.ts';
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

const run = { inputTokens: 100, outputTokens: 10, estimatedCostUsd: 1, measurementRequests: 0, measurementInputTokens: 0, measurementOutputTokens: 0, measurementCostUsd: null, judgeInputTokens: null, judgeOutputTokens: null };

describe('the totals of a run', () => {
  it('are those of the cases without measurements', () => {
    expect(runTotals(run)).toEqual({ tokens: 110, measuredTokens: 0, costUsd: 1, measuredCostUsd: null });
  });
  it('include measurements and name their part', () => {
    expect(runTotals({ ...run, measurementRequests: 2, measurementInputTokens: 50, measurementOutputTokens: 5, measurementCostUsd: 0.5 })).toEqual({ tokens: 165, measuredTokens: 55, costUsd: 1.5, measuredCostUsd: 0.5 });
  });
  it('have no cost when a part of it is not known', () => {
    expect(runTotals({ ...run, estimatedCostUsd: null }).costUsd).toBeNull();
    expect(runTotals({ ...run, measurementRequests: 1 }).costUsd).toBeNull();
    expect(runTotals({ ...run, inputTokens: 0, outputTokens: 0, estimatedCostUsd: null }).costUsd).toBeNull();
  });
  it('of a run that only measured have the cost of the measurement, as on the server', () => {
    expect(runTotals({ ...run, inputTokens: 0, outputTokens: 0, estimatedCostUsd: null, measurementRequests: 1, measurementInputTokens: 6, measurementCostUsd: 2 })).toMatchObject({ tokens: 6, costUsd: 2 });
  });
  it('of a replay are those of the judge', () => {
    expect(runTotals({ ...run, inputTokens: 0, outputTokens: 0, estimatedCostUsd: 0.2, judgeInputTokens: 7, judgeOutputTokens: 3 })).toMatchObject({ tokens: 10, costUsd: 0.2 });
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
  const group = { inputTokens: 100, outputTokens: 20, measurementInputTokens: 60, measurementOutputTokens: 5, measurementCostUsd: 0.25 };
  it('divide tokens into parts that add up to all', () => {
    expect(tokenParts([group, group])).toEqual([80, 30, 130]);
    expect(tokenParts([])).toEqual([0, 0, 0]);
  });
  it('do not turn an unknown cost of measurements into zero', () => {
    expect(measuredCost([group, { measurementCostUsd: null }])).toBe(0.25);
    expect(measuredCost([{ measurementCostUsd: null }])).toBeNull();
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
