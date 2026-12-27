import { useState } from 'react';
import type { Run, RunProgress } from '../../api/types.ts';
import Badge from '../../components/Badge.tsx';
import { useLive } from '../../hooks/useLive.ts';
import { formatDuration, formatNumber, formatOf, formatPercent } from '../../i18n/formatters.ts';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { onlyMeasured } from '../../utils/runNumbers.ts';
import { onlyPacks } from '../../utils/runResult.ts';
import { durationHint } from './exact.ts';
import { counted, type Counted } from './progress.ts';
import { isActive } from './runState.ts';
import type { Part } from './standing.ts';

export interface Progressing extends Counted { p: Omit<RunProgress, 'message'>; /** Done of total, 0 to 1. */ share: number }

/** How far a run is, from its live reports. The record has the progress for a page that opens now. */
export function useRunProgress(run: Run): Progressing {
  const [latest, setLatest] = useState<RunProgress | null>(null);
  useLive((events) => {
    const last = events.filter((e) => e.runId === run.id && e.type === 'run.progress').at(-1);
    if (last) setLatest(last.data as unknown as RunProgress);
  });
  const active = isActive(run);
  // The last report of a runner can be older than the end of its run, and then the record is right.
  const p: Omit<RunProgress, 'message'> = (active ? latest ?? run.progress : null) ?? { ...run, phase: onlyPacks(run) ? 'packs' : active ? 'running' : 'done', totalTrials: run.trialCount, activeTrials: 0, errors: run.errorCount, measurements: 0, totalMeasurements: 0, elapsedMs: run.durationMs ?? (run.startedUtc ? Date.now() - Date.parse(run.startedUtc) : 0) };
  const count: Counted = !active && onlyMeasured(run) ? { step: 'performance', done: run.measurementRequests, total: run.measurementRequests } : counted(p);
  return { ...count, p, share: count.total > 0 ? count.done / count.total : 0 };
}

/** The bar of a run: what is going on, and how much of it is done. */
export function RunProgressBar({ run, at: { p, step, done, total, share } }: { run: Run; at: Progressing }) {
  const { t, label } = useText();
  const active = isActive(run);
  const phase = active && run.state !== 'running' ? label('status', run.state) : label('phase', active ? p.phase : 'done');
  const about = hint(t(`hint.progress.${step}`), t('run.progress'));
  return (
    <>
      <div className="row spread" {...about}><strong>{phase}</strong>{total > 0 && <span className="num">{formatOf(done, total)} ({formatPercent(share, 0)})</span>}</div>
      <div className="meter meter-big" {...about} role="progressbar" aria-label={t('run.progress')} aria-valuemin={0} aria-valuemax={Math.max(1, total)} aria-valuenow={done}><span style={{ width: `${share * 100}%` }} /></div>
    </>
  );
}

/** The bar with the cases, what is running and the time, for the overview of a run that goes on. */
export function RunStanding({ run, at, cases }: { run: Run; at: Progressing; cases: Part | null }) {
  const { t, label } = useText();
  return (
    <section className="panel stack-sm" data-testid="run-standing">
      <RunProgressBar run={run} at={at} />
      <dl className="facts facts-pairs">
        {cases && <div {...hint(t('hint.casesDone'), t('run.casesDone'))}><dt>{t('run.casesDone')}</dt><dd className="num">{formatOf(cases.done, cases.planned)}</dd></div>}
        <div {...hint(t('hint.activeTrials'), t('live.active'))}><dt>{t('live.active')}</dt><dd className="num">{formatNumber(run.startedUtc === null ? 0 : at.p.activeTrials)}</dd></div>
        <div {...hint(t('hint.errorTrials'), label('field', 'errorCount'))}><dt>{label('field', 'errorCount')}</dt><dd className="num">{formatNumber(at.p.errors)}</dd></div>
        {run.startedUtc !== null && <div {...hint(durationHint(at.p.elapsedMs, t('hint.elapsed')), t('live.elapsed'))}><dt>{t('live.elapsed')}</dt><dd className="num">{formatDuration(at.p.elapsedMs)}</dd></div>}
      </dl>
    </section>
  );
}

/** How much of a dimension or sub-dimension is done, with a small meter. One that has not begun says so. */
export function PartProgress({ part, active, name }: { part: Part; active: boolean; name: string }) {
  const { t } = useText();
  if (part.planned < 1) return <span className="muted">-</span>;
  const text = formatOf(part.done, part.planned);
  return (
    <span className="part-progress" {...hint(t('hint.casesDone'), `${name}: ${text}`)}>
      <span className="num small nowrap">{text}</span>
      {part.waits ? <Badge status={active ? 'waiting' : 'notRun'} /> : <span className="meter" aria-hidden="true"><span style={{ width: `${(part.done / part.planned) * 100}%` }} /></span>}
    </span>
  );
}
