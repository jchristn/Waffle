import type { Run, UsageGroup } from '../api/types.ts';

type Counted = Pick<Run, 'inputTokens' | 'outputTokens' | 'estimatedCostUsd' | 'measurementRequests' | 'measurementInputTokens' | 'measurementOutputTokens' | 'measurementCostUsd' | 'judgeInputTokens' | 'judgeOutputTokens'>;

/** Whether a run only measured performance, so it has no cases, trials or score to speak of. */
export const onlyMeasured = (run: Pick<Run, 'caseCount' | 'trialCount' | 'measurementRequests'> & Partial<Pick<Run, 'packTrials'>>): boolean => run.caseCount === 0 && run.trialCount === 0 && !run.packTrials && run.measurementRequests > 0;

/** Whether stored conversations were judged again, so nothing was sent to the model. */
export const isReplay = (run: Pick<Run, 'source'>): boolean => run.source === 'replay';

/** Everything a run used, with the part of its performance step. A cost is null when a part of it is not known. */
export function runTotals(run: Counted): { tokens: number; measuredTokens: number; costUsd: number | null; measuredCostUsd: number | null } {
  const measuredTokens = run.measurementInputTokens + run.measurementOutputTokens;
  const measured = run.measurementRequests > 0;
  const caseTokens = run.inputTokens + run.outputTokens + (run.judgeInputTokens ?? 0) + (run.judgeOutputTokens ?? 0);
  // The server counts the same way for the order of a list. See TotalCostUsd of a run.
  const unknown = (run.estimatedCostUsd === null && (caseTokens > 0 || run.measurementCostUsd === null)) || (measured && run.measurementCostUsd === null);
  return {
    tokens: caseTokens + measuredTokens,
    measuredTokens,
    costUsd: unknown ? null : (run.estimatedCostUsd ?? 0) + (run.measurementCostUsd ?? 0),
    measuredCostUsd: measured ? run.measurementCostUsd : null,
  };
}

/** The tokens of several groups in the parts of a chart: input and output of the cases, then those of measurements. */
export function tokenParts(groups: readonly Pick<UsageGroup, 'inputTokens' | 'outputTokens' | 'measurementInputTokens' | 'measurementOutputTokens'>[]): [number, number, number] {
  return groups.reduce<[number, number, number]>(([i, o, m], g) => [i + g.inputTokens - g.measurementInputTokens, o + g.outputTokens - g.measurementOutputTokens, m + g.measurementInputTokens + g.measurementOutputTokens], [0, 0, 0]);
}

/** The known cost of measurements in several groups, or null when none is known. */
export function measuredCost(groups: readonly Pick<UsageGroup, 'measurementCostUsd'>[]): number | null {
  const list = groups.map((g) => g.measurementCostUsd).filter((x): x is number => x !== null);
  return list.length === 0 ? null : list.reduce((a, b) => a + b, 0);
}
