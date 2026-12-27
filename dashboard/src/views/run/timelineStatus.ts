import i18next from '../../i18n/index.ts';

const PROBLEMS: Readonly<Record<string, string>> = { timedOut: 'field.timedOut', malformed: 'field.malformed' };

/**
 * The name and status of a bar. The timeline of a trial has the kind of error in place of a status, such as `idleTimeout`:
 * such a bar failed, and its name says why.
 */
export function namedStatus(name: string, status: string | null): { name: string; status: string | null } {
  if (status === null || status === '') return { name, status: null };
  const problem = PROBLEMS[status] ?? (i18next.exists(`errorClass.${status}`) ? `errorClass.${status}` : null);
  return problem === null ? { name, status } : { name: `${name}: ${i18next.t(problem)}`, status: 'failed' };
}

/** When a trial began to work. The server stores when it was queued, and its duration leaves the queue out. */
export function trialStart(trial: { startOffsetMs: number | null; queueMs: number | null }): number | null {
  return trial.startOffsetMs === null ? null : trial.startOffsetMs + (trial.queueMs ?? 0);
}

/** A status of a case on the page, or null while its run has not scored it. Cases are scored when the run ends. */
export const isUnscored = (active: boolean, row: { status: string }): boolean => active && row.status === 'notRun';
