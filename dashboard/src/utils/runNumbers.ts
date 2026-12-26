import type { Run, UsageGroup } from '../api/types.ts';

type Counted = Pick<Run, 'inputTokens' | 'outputTokens' | 'requests' | 'estimatedCostUsd' | 'measurementRequests' | 'measurementInputTokens' | 'measurementOutputTokens' | 'measurementCostUsd' | 'packRequests' | 'packInputTokens' | 'packOutputTokens' | 'packCostUsd'
  | 'judgeRequests' | 'judgeInputTokens' | 'judgeOutputTokens' | 'judgeCostUsd' | 'earlierRequests' | 'earlierInputTokens' | 'earlierOutputTokens' | 'earlierCostUsd'>;

/** What the parts of the usage of a run are for. `earlier` is what was used before the run started over. */
export type UsagePart = 'cases' | 'measurements' | 'packs' | 'judge' | 'earlier';
export interface PartNumbers { part: UsagePart; requests: number; tokens: number; costUsd: number | null }

/** Whether a run only measured performance, so it has no cases, trials or score to speak of. */
export const onlyMeasured = (run: Pick<Run, 'caseCount' | 'trialCount' | 'measurementRequests'> & Partial<Pick<Run, 'packTrials'>>): boolean => run.caseCount === 0 && run.trialCount === 0 && !run.packTrials && run.measurementRequests > 0;

/** Whether stored conversations were judged again, so nothing was sent to the model. */
export const isReplay = (run: Pick<Run, 'source'>): boolean => run.source === 'replay';

/** The parts of what a run used, without those that did nothing. A judge whose use nobody measured is not free, so its cost is unknown. */
export function runParts(run: Counted): PartNumbers[] {
  const parts: PartNumbers[] = [
    { part: 'cases', requests: run.requests, tokens: run.inputTokens + run.outputTokens, costUsd: run.estimatedCostUsd },
    { part: 'measurements', requests: run.measurementRequests, tokens: run.measurementInputTokens + run.measurementOutputTokens, costUsd: run.measurementCostUsd },
    { part: 'packs', requests: run.packRequests, tokens: run.packInputTokens + run.packOutputTokens, costUsd: run.packCostUsd },
    { part: 'judge', requests: run.judgeRequests, tokens: (run.judgeInputTokens ?? 0) + (run.judgeOutputTokens ?? 0), costUsd: run.judgeCostUsd },
    { part: 'earlier', requests: run.earlierRequests, tokens: run.earlierInputTokens + run.earlierOutputTokens, costUsd: run.earlierCostUsd },
  ];
  return parts.filter((x) => x.requests > 0 || x.tokens > 0 || (x.costUsd ?? 0) > 0);
}

/** Whether a part used something that has no known cost. The server decides the same way, see TotalCostUsd of a run. */
const unpriced = (x: PartNumbers): boolean => x.costUsd === null && (x.tokens > 0 || x.part === 'measurements' || x.part === 'judge');

/** Everything a run used. The cost is null when that of a part is not known, and then `unknown` names the parts. */
export function runTotals(run: Counted): { tokens: number; requests: number; costUsd: number | null; parts: PartNumbers[]; unknown: UsagePart[] } {
  const parts = runParts(run);
  const unknown = parts.filter(unpriced).map((x) => x.part);
  const costs = parts.flatMap((x) => (x.costUsd === null ? [] : [x.costUsd]));
  return { tokens: parts.reduce((n, x) => n + x.tokens, 0), requests: parts.reduce((n, x) => n + x.requests, 0), costUsd: unknown.length > 0 || costs.length === 0 ? null : costs.reduce((a, b) => a + b, 0), parts, unknown };
}

type Group = Pick<UsageGroup, 'inputTokens' | 'outputTokens' | 'measurementInputTokens' | 'measurementOutputTokens' | 'judgeInputTokens' | 'judgeOutputTokens'>;

/** The tokens of several groups in the parts of a chart: input and output of the model, then those of measurements and of judges. */
export function tokenParts(groups: readonly Group[]): [number, number, number, number] {
  return groups.reduce<[number, number, number, number]>(([i, o, m, j], g) => [i + g.inputTokens - g.measurementInputTokens - g.judgeInputTokens, o + g.outputTokens - g.measurementOutputTokens - g.judgeOutputTokens, m + g.measurementInputTokens + g.measurementOutputTokens, j + g.judgeInputTokens + g.judgeOutputTokens], [0, 0, 0, 0]);
}

/** The known cost of one part in several groups, or null when none is known. */
export function partCost<K extends 'measurementCostUsd' | 'judgeCostUsd'>(groups: readonly Pick<UsageGroup, K>[], part: K): number | null {
  const list = groups.map((g) => g[part]).filter((x): x is UsageGroup[K] & number => x !== null);
  return list.length === 0 ? null : list.reduce<number>((a, b) => a + b, 0);
}
