import type { Run, RunState } from '../../api/types.ts';

const ACTIVE: ReadonlySet<RunState> = new Set<RunState>(['queued', 'waitingForRunner', 'running', 'pausing', 'paused', 'cancelling']);

/** Whether a run has not ended. */
export const isActive = (run: Pick<Run, 'state'>): boolean => ACTIVE.has(run.state);

/** Whether a run has not begun, so nothing about its usage or result is missing. */
export const isWaiting = (run: Pick<Run, 'state' | 'startedUtc'>): boolean => isActive(run) && run.startedUtc === null;
