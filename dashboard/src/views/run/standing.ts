import type { Run, RunCase, RunDimension, RunSubDimension } from '../../api/types.ts';
import { isActive } from './runState.ts';

/** Whether the scores of a run come from the trials that ended so far. Its report replaces them, and some runs end without one. */
export const isProvisional = (run: Pick<Run, 'state' | 'overallScore' | 'hasReport'>): boolean => isActive(run) || (run.overallScore === null && !run.hasReport);

/** Mean of the dimension scores that exist, as the overall score is at the end, or null when there is none yet. */
export function scoreSoFar(rows: readonly Pick<RunDimension, 'score'>[]): number | null {
  const scores = rows.flatMap((d) => (d.score === null ? [] : [d.score]));
  return scores.length === 0 ? null : scores.reduce((a, b) => a + b, 0) / scores.length;
}

export interface Part { done: number; planned: number; /** Nothing of it has ended or has a score. */ waits: boolean }

/** How much of a dimension or sub-dimension is done. */
export function partOf(row: Pick<RunSubDimension, 'score' | 'plannedCases' | 'completedCases'>): Part {
  const planned = Math.max(0, row.plannedCases), done = Math.min(Math.max(0, row.completedCases), planned);
  return { done, planned, waits: row.score === null && done === 0 };
}

/** The cases of all dimensions together, or null when no row says it. */
export function casesOf(rows: readonly Pick<RunDimension, 'plannedCases' | 'completedCases' | 'score'>[]): Part | null {
  const parts = rows.map(partOf);
  return parts.length === 0 ? null : { done: parts.reduce((n, p) => n + p.done, 0), planned: parts.reduce((n, p) => n + p.planned, 0), waits: parts.every((p) => p.waits) };
}

/** What a case is doing. One that was not run yet waits as long as its run goes on. */
export const caseStatus = (active: boolean, row: Pick<RunCase, 'status'>): string => (active && row.status === 'notRun' ? 'waiting' : row.status);

/** Values that count the trials that ended, and those that need all of them. */
const SO_FAR = ['score', 'errorCount', 'durationMs', 'inputTokens', 'outputTokens'], AT_END = ['passAll', 'passAny'];
export const CASE_RESULTS: readonly string[] = [...SO_FAR, ...AT_END];

/** What a value of a case waits for, its first trial or all of them, or null when it is there. */
export function pendingCase(active: boolean, row: Pick<RunCase, 'status' | 'completedTrials'>, field: string): 'first' | 'all' | null {
  if (!active || (row.status !== 'notRun' && row.status !== 'running')) return null;
  if (AT_END.includes(field)) return 'all';
  return SO_FAR.includes(field) && row.completedTrials < 1 ? 'first' : null;
}
