import type { Trial } from '../api/types.ts';

/** The parts of the time of a trial, in the order in which they first happen. Together they are `totalMs`. */
export const TIME_PARTS = ['queueMs', 'setupMs', 'requestWaitMs', 'retryWaitMs', 'firstOutputWaitMs', 'generatingMs', 'responseMs', 'toolMs', 'gradingMs', 'cleanupMs', 'otherMs'] as const;
export type TimePart = (typeof TIME_PARTS)[number];

export interface TrialTime {
  /** The whole time, or null when only the duration of the conversation is known, as in an imported report. */
  total: number | null;
  /** Parts that took time. */
  parts: { name: TimePart; ms: number }[];
  /** Parts that happened, or may have, without a known time. Parts that do not apply are not among them. */
  unknown: TimePart[];
}

const known = (value: number | null | undefined): value is number => typeof value === 'number' && Number.isFinite(value) && value >= 0;

/** Where the time of a trial went. Nothing is guessed: a part without a time is named instead of shown as zero. */
export function trialTime(trial: Pick<Trial, TimePart | 'totalMs' | 'missing'>): TrialTime {
  if (!known(trial.totalMs)) return { total: null, parts: [], unknown: [] };
  const reasons = trial.missing ?? {};
  return {
    total: trial.totalMs,
    parts: TIME_PARTS.flatMap((name) => { const ms = trial[name]; return known(ms) && ms > 0 ? [{ name, ms }] : []; }),
    unknown: TIME_PARTS.filter((name) => !known(trial[name]) && reasons[name] !== undefined && reasons[name] !== 'notApplicable'),
  };
}
