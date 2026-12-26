import type { Run } from '../api/types.ts';

/**
 * What a run has to show: `score` for dimension scores, `packs` for tasks only, `measured` for timings only, and `none` when it
 * ended before anything was graded or measured.
 */
export type ResultKind = 'score' | 'packs' | 'measured' | 'none';

export function resultKind(run: Pick<Run, 'overallScore' | 'packTrials' | 'completedPackTrials' | 'caseCount' | 'trialCount' | 'state'>): ResultKind {
  if (run.overallScore !== null) return 'score';
  if (run.completedPackTrials > 0) return 'packs';
  return run.trialCount === 0 && run.caseCount === 0 && run.packTrials === 0 && (run.state === 'completed' || run.state === 'incomplete') ? 'measured' : 'none';
}

/** Whether a run has task packs and no cases, so the results of its packs are its result. */
export function onlyPacks(run: Pick<Run, 'overallScore' | 'packTrials' | 'caseCount' | 'trialCount'>): boolean {
  return run.packTrials > 0 && run.caseCount === 0 && run.trialCount === 0 && run.overallScore === null;
}

/** The last quarter of the work that is done: 0, 25, 50 or 75. The end has its own message. */
export function quarter(done: number, total: number): number {
  if (!(total > 0) || !(done > 0)) return 0;
  return Math.min(75, Math.floor((done / total) * 4) * 25);
}
