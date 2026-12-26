import type { Run, UsageGroup } from '../api/types.ts';

type Counted = Pick<Run, 'inputTokens' | 'outputTokens' | 'requests' | 'estimatedCostUsd' | 'measurementRequests' | 'measurementInputTokens' | 'measurementOutputTokens' | 'measurementCostUsd' | 'packRequests' | 'packInputTokens' | 'packOutputTokens' | 'packCostUsd'
  | 'judgeRequests' | 'judgeInputTokens' | 'judgeOutputTokens' | 'judgeCostUsd' | 'earlierRequests' | 'earlierInputTokens' | 'earlierOutputTokens' | 'earlierCostUsd'>
  & Partial<Pick<Run, 'earlierJudgeRequests' | 'earlierJudgeInputTokens' | 'earlierJudgeOutputTokens' | 'earlierCostWithoutJudgeUsd'>>;

/** What the parts of the usage of a run are for. `earlier` is what was used before the run started over. */
export type UsagePart = 'cases' | 'measurements' | 'packs' | 'judge' | 'earlier';
export interface Amounts { requests: number; tokens: number; costUsd: number | null }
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

/** What a run used without the judge, or null when it had no judge to leave out. A judge without prices does not hide this cost. */
function withoutJudge(run: Counted, parts: readonly PartNumbers[]): Amounts | null {
  const judged = (run.earlierJudgeRequests ?? 0) + run.judgeRequests + (run.judgeInputTokens ?? 0) + (run.judgeOutputTokens ?? 0);
  if (judged === 0) return null;
  const earlier = run.earlierCostWithoutJudgeUsd;
  const own = parts.filter((x) => x.part !== 'judge').map((x) => (x.part !== 'earlier' ? x : {
    part: x.part, requests: x.requests - (run.earlierJudgeRequests ?? 0), tokens: x.tokens - (run.earlierJudgeInputTokens ?? 0) - (run.earlierJudgeOutputTokens ?? 0), costUsd: earlier === undefined ? x.costUsd : earlier,
  }));
  return { requests: own.reduce((n, x) => n + x.requests, 0), tokens: own.reduce((n, x) => n + x.tokens, 0), costUsd: costOf(own) };
}

/** The cost of several parts together. Null when one that used something has none, or none is known. */
function costOf(parts: readonly PartNumbers[]): number | null {
  const costs = parts.flatMap((x) => (x.costUsd === null ? [] : [x.costUsd]));
  return parts.some(unpriced) || costs.length === 0 ? null : costs.reduce((a, b) => a + b, 0);
}

/** Everything a run used, and the same without the judge. The cost is null when that of a part is not known, and then `unknown` names the parts. */
export function runTotals(run: Counted): Amounts & { parts: PartNumbers[]; unknown: UsagePart[]; without: Amounts | null } {
  const parts = runParts(run);
  const unknown = parts.filter(unpriced).map((x) => x.part);
  return { tokens: parts.reduce((n, x) => n + x.tokens, 0), requests: parts.reduce((n, x) => n + x.requests, 0), costUsd: costOf(parts), parts, unknown, without: withoutJudge(run, parts) };
}

type Group = Pick<UsageGroup, 'inputTokens' | 'outputTokens' | 'measurementInputTokens' | 'measurementOutputTokens' | 'judgeInputTokens' | 'judgeOutputTokens'>;

/** The tokens of several groups in the parts of a chart: input and output of the model, then those of measurements and of judges. */
export function tokenParts(groups: readonly Group[]): [number, number, number, number] {
  return groups.reduce<[number, number, number, number]>(([i, o, m, j], g) => [i + g.inputTokens - g.measurementInputTokens - g.judgeInputTokens, o + g.outputTokens - g.measurementOutputTokens - g.judgeOutputTokens, m + g.measurementInputTokens + g.measurementOutputTokens, j + g.judgeInputTokens + g.judgeOutputTokens], [0, 0, 0, 0]);
}

/** The known cost of one part in several groups, or null when none is known. */
export function partCost<K extends 'measurementCostUsd' | 'judgeCostUsd' | 'costWithoutJudgeUsd'>(groups: readonly Pick<UsageGroup, K>[], part: K): number | null {
  const list = groups.map((g) => g[part]).filter((x): x is UsageGroup[K] & number => x !== null);
  return list.length === 0 ? null : list.reduce<number>((a, b) => a + b, 0);
}
