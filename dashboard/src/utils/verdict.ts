import type { Trial } from '../api/types.ts';

/**
 * The status of a trial for people. A graded trial passed when every required check did, which is a full score. This is
 * the rule of the library for the outcome of a trial.
 */
export function trialStatus(trial: Pick<Trial, 'status' | 'score'>): string {
  if (trial.status !== 'graded') return trial.status;
  return (trial.score ?? 0) >= 1 - 1e-12 ? 'passed' : 'failed';
}
