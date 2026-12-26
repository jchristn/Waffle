import type { RunProgress } from '../../api/events.ts';

/** What the bar counts now, and under which step. */
export interface Counted { step: 'evaluate' | 'performance' | 'packs'; done: number; total: number }

/** The cases are done when the measurements begin, and those when the packs begin, so the bar counts what is going on. */
export function counted(p: Pick<RunProgress, 'phase' | 'totalTrials' | 'completedTrials' | 'measurements' | 'totalMeasurements' | 'packTrials' | 'completedPackTrials'>): Counted {
  const of = (step: Counted['step'], done = 0, total = 0): Counted => ({ step, done: Math.max(0, Math.min(done, total)), total: Math.max(0, total) });
  if (p.phase === 'packs' && (p.packTrials ?? 0) > 0) return of('packs', p.completedPackTrials, p.packTrials);
  if (p.phase === 'performance' && (p.totalMeasurements ?? 0) > 0) return of('performance', p.measurements, p.totalMeasurements);
  return of('evaluate', p.completedTrials, p.totalTrials);
}
