import { useCallback, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import Badge from '../../components/Badge.tsx';
import { Empty, ErrorState, Loading, Notice } from '../../components/States.tsx';
import { TotalTiles } from '../../components/RunNotes.tsx';
import Tile from '../../components/Tile.tsx';
import Waterfall, { type Bar } from '../../charts/Waterfall.tsx';
import type { Run, RunEvent, RunPhase, RunProgress } from '../../api/types.ts';
import { readAll } from '../../api/waffle.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useLive } from '../../hooks/useLive.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatCompact, formatDuration, formatList, formatNumber, formatOf, formatPercent, formatRate, formatTime, formatTimestamp } from '../../i18n/formatters.ts';
import { hint } from '../../i18n/hints.ts';
import { labelFor, useText } from '../../i18n/useText.ts';
import { runEventText } from '../../utils/messages.ts';
import { onlyPacks } from '../../utils/runResult.ts';
import { counted } from './progress.ts';
import { countHint, durationHint } from './exact.ts';
import { onlyMeasured, runTotals } from '../../utils/runNumbers.ts';
import { isActive } from './runActions.tsx';
import { namedStatus, trialStart } from './timelineStatus.ts';
import RunResult from './RunResult.tsx';

const EVENT_LIMIT = 500;

/** Events by sequence without repeats, newest first, and never more than the limit. */
export function mergeEvents(old: readonly RunEvent[], added: readonly RunEvent[]): RunEvent[] {
  const all = new Map(old.map((e) => [e.id, e]));
  for (const e of added) all.set(e.id, e);
  return [...all.values()].sort((a, b) => b.sequence - a.sequence).slice(0, EVENT_LIMIT);
}

/** One line for each step. A run that was continued has a row for every part in which a step ran: the last says how it stands, and the times add up. */
export function mergeSteps(rows: readonly RunPhase[]): RunPhase[] {
  const steps = new Map<string, RunPhase>();
  for (const x of [...rows].sort((a, b) => (a.startedUtc ?? '').localeCompare(b.startedUtc ?? ''))) {
    const old = steps.get(x.name);
    steps.set(x.name, old ? { ...x, durationMs: x.durationMs === null || old.durationMs === null ? null : old.durationMs + x.durationMs, itemCount: Math.max(old.itemCount, x.itemCount), completedCount: Math.max(old.completedCount, x.completedCount) } : x);
  }
  return [...steps.values()].sort((a, b) => a.position - b.position);
}

/** Output tokens of the cases in each second they ran, or null when either is not known. */
export function rateOf(outputTokens: number, durationMs: number | null): number | null {
  return durationMs !== null && durationMs > 0 && outputTokens > 0 ? outputTokens / (durationMs / 1000) : null;
}

/** The settings that ended a step, by their names. */
function limitText(names: string): string {
  return formatList(names.split(',').map((x) => labelFor('settingName', x.trim())));
}

export function Live({ run }: { run: Run }) {
  const { t, label } = useText();
  const { api, link, epoch } = useSession();
  const [latest, setLatest] = useState<RunProgress | null>(null);
  // A run may have been paused for hours before this page opened, so the rate counts from the first report seen, and only while cases run.
  const [cases, setCases] = useState<{ from: RunProgress; to: RunProgress } | null>(null);
  const [live, setLive] = useState<RunEvent[]>([]);
  const stored = useRemote(useCallback((s: AbortSignal) => { void epoch; return api.runList(run.id, 'events', { maxResults: 200, ordering: 'positionDescending' }, s); }, [api, run.id, epoch]));
  const phases = useRemote(useCallback((s: AbortSignal) => { void epoch; void run.state; return api.runList(run.id, 'phases', { maxResults: 100 }, s); }, [api, run.id, epoch, run.state]), isActive(run) ? 5000 : 0);
  const reloadPhases = phases.reload;
  useLive((events) => {
    const mine = events.filter((e) => e.runId === run.id);
    const last = mine.filter((e) => e.type === 'run.progress').at(-1);
    if (last) {
      const next = last.data as unknown as RunProgress;
      setLatest(next);
      if (counted(next).step === 'evaluate') setCases((old) => ({ from: old?.from ?? next, to: next }));
    }
    // A step is written when it starts, so the list needs no reload of the page to show it.
    if (mine.some((e) => e.type === 'run.results' && Array.isArray(e.data.kinds) && e.data.kinds.includes('phases'))) reloadPhases();
    const added = mine.filter((e) => e.type === 'run.event').map((e) => e.data as unknown as RunEvent);
    if (added.length > 0) setLive((old) => mergeEvents(old, added));
  });
  const events = useMemo(() => mergeEvents(stored.data?.objects ?? [], live), [stored.data, live]);
  const active = isActive(run);
  // The last report of a runner can be older than the end of its run, and then the record is right. The record has the progress for a page that opens now.
  const p: Omit<RunProgress, 'message'> = (active ? latest ?? run.progress : null) ?? { ...run, phase: onlyPacks(run) ? 'packs' : active ? 'running' : 'done', totalTrials: run.trialCount, activeTrials: 0, errors: run.errorCount, measurements: 0, totalMeasurements: 0, elapsedMs: run.durationMs ?? (run.startedUtc ? Date.now() - Date.parse(run.startedUtc) : 0) };
  // What the run used so far, in the same parts as at its end.
  const now: Run = active ? { ...run, inputTokens: p.inputTokens, outputTokens: p.outputTokens, requests: p.requests, estimatedCostUsd: p.estimatedCostUsd, judgeRequests: p.judgeRequests, judgeInputTokens: p.judgeInputTokens, judgeOutputTokens: p.judgeOutputTokens, judgeCostUsd: p.judgeCostUsd } : run;
  const sent = runTotals(now).requests;
  const measured = !active && onlyMeasured(run);
  const { step, done, total } = measured ? { step: 'performance', done: run.measurementRequests, total: run.measurementRequests } : counted(p);
  const share = total > 0 ? done / total : 0;
  const steps = useMemo(() => mergeSteps(phases.data?.objects ?? []), [phases.data]);
  const rate = active ? (cases ? rateOf(cases.to.outputTokens - cases.from.outputTokens, cases.to.elapsedMs - cases.from.elapsedMs) : null) : run.tokensPerSecond ?? null;
  const phase = active && run.state !== 'running' ? label('status', run.state) : label('phase', active ? p.phase : 'done');
  const waiting = Math.max(0, p.totalTrials - p.completedTrials - p.activeTrials);
  return (
    <>
      {active && link !== 'live' && <Notice tone="warning">{t('live.disconnected')}</Notice>}
      {!active && <RunResult run={run} />}
      <section className="panel stack-sm">
        <div className="row spread" {...hint(t(`hint.progress.${step}`), t('run.progress'))}><strong>{phase}</strong>{total > 0 && <span className="num">{formatOf(done, total)} ({formatPercent(share, 0)})</span>}</div>
        <div className="meter meter-big" {...hint(t(`hint.progress.${step}`), t('run.progress'))} role="progressbar" aria-label={t('run.progress')} aria-valuemin={0} aria-valuemax={Math.max(1, total)} aria-valuenow={done}><span style={{ width: `${share * 100}%` }} /></div>
        {!active && run.notApplicableCount > 0 && <p className="muted small" {...hint(t('hint.notApplicable'))}>{t('newRun.notApplicable', { count: run.notApplicableCount })}</p>}
      </section>
      <div className="tiles">
        {active && <Tile label={t('live.active')} hint={t('hint.activeTrials')} value={formatNumber(p.activeTrials)} />}
        {active ? <Tile label={t('live.waiting')} hint={t('hint.waitingTrials')} value={formatNumber(waiting)} /> : waiting > 0 && <Tile label={label('status', 'notRun')} hint={t('hint.notRunTrials')} value={formatNumber(waiting)} />}
        <Tile label={label('field', 'errorCount')} hint={t('hint.errorTrials')} value={formatNumber(p.errors)} to={`/runs/${run.id}/cases?t.status=error`} />
        <Tile label={label('field', 'retries')} hint={t('hint.runRetries')} value={formatNumber(p.retries)} />
        <Tile label={label('field', 'requests')} hint={countHint(sent, 'requests', t('hint.runRequests'))} value={sent === 0 && p.outputTokens > 0 ? '-' : formatCompact(sent)} note={sent === 0 && p.outputTokens > 0 ? t('missing.notRecorded') : p.retries > 0 ? t(active ? 'run.retriesIncluded' : 'run.caseRetriesIncluded', { count: p.retries, value: formatNumber(p.retries) }) : undefined} to={`/runs/${run.id}/requests`} />
        <TotalTiles run={now} to={`/runs/${run.id}/usage`} />
        <Tile label={label('field', 'tokensPerSecond')} hint={t(active ? 'hint.liveRate' : 'hint.runRate')} value={rate === null ? '-' : formatRate(rate)} note={rate === null ? undefined : t('run.rateNote')} />
        <Tile label={t('live.elapsed')} hint={durationHint(p.elapsedMs, t('hint.elapsed'))} value={formatDuration(p.elapsedMs)} />
      </div>
      <div className="grid-2">
        <section className="panel">
          <h2 {...hint(t('hint.steps'), t('live.phases'))}>{t('live.phases')}</h2>
          {phases.error && !phases.data ? <ErrorState error={phases.error} onRetry={phases.reload} /> : !phases.data ? <Loading /> : steps.length === 0 ? <Empty title={active ? t('live.noPhases') : t('run.noneOfKind', { title: t('live.phases') })} /> : (
            <ul className="run-list">{steps.map((x) => <li key={x.id}><span {...hint(label('phaseHelp', x.name), label('phase', x.name))}><strong>{label('phase', x.name)}</strong> <span className="muted small" {...hint(t('hint.stepDone'), label('phase', x.name))}>{active && x.status === 'running' && x.name === step && total > 0 ? formatOf(done, total) : x.itemCount > 0 && formatOf(x.completedCount, x.itemCount)}{x.limitReached && <>{x.itemCount > 0 && ', '}{t('live.limit', { limit: limitText(x.limitReached) })}</>}</span></span><span className="num small" {...hint(durationHint(x.durationMs, t('hint.stepDuration')), label('field', 'durationMs'))}>{formatDuration(x.durationMs)}</span><Badge status={x.status} /></li>)}</ul>
          )}
        </section>
        <section className="panel">
          <h2 {...hint(t('hint.events'), t('live.events'))}>{t('live.events')}</h2>
          {stored.error && events.length === 0 ? <ErrorState error={stored.error} onRetry={stored.reload} /> : events.length === 0 ? <Empty title={t('live.noEvents')} /> : (
            <ol className="event-list" tabIndex={0} aria-label={t('live.events')}>{events.map((e) => <li key={e.id}><time className="muted small num nowrap" dateTime={e.createdUtc} {...hint(t('hint.eventTime'), formatTimestamp(e.createdUtc))}>{formatTime(e.createdUtc)}</time><Badge status={e.severity} /><span className="wrap-anywhere" dir="auto">{runEventText(e)}</span></li>)}</ol>
          )}
        </section>
      </div>
    </>
  );
}

const TIMELINE_LIMIT = 5000;

/** Phases and trials on one clock. The bars of one trial are on its own page. */
export function Timeline({ run }: { run: Run }) {
  const { t, label } = useText();
  const { api } = useSession();
  const navigate = useNavigate();
  const [selected, setSelected] = useState<string | null>(null);
  const [kinds, setKinds] = useState<ReadonlySet<string>>(new Set(['phase', 'trial']));
  const { data, error, reload } = useRemote(useCallback(async (s: AbortSignal) => {
    const read = <K extends 'trials' | 'requests' | 'tool-calls' | 'commands'>(kind: K) => readAll((q) => api.runList(run.id, kind, q, s), TIMELINE_LIMIT);
    const [phases, trials, requests, tools, commands] = await Promise.all([
      api.runList(run.id, 'phases', { maxResults: 100 }, s), read('trials'),
      kinds.has('request') ? read('requests') : null, kinds.has('toolCall') ? read('tool-calls') : null, kinds.has('command') ? read('commands') : null,
    ]);
    const bars: (Bar & { trialId?: string | null })[] = [
      ...phases.objects.map((p) => ({ id: p.id, kind: 'phase', name: labelFor('phase', p.name), status: p.status, start: p.startOffsetMs, duration: p.durationMs })),
      ...trials.objects.map((x) => ({ id: x.id, kind: 'trial', name: `${x.caseKey} #${x.trialNumber}`, status: x.status, start: trialStart(x), duration: x.durationMs, depth: 1, trialId: x.id })),
      ...(requests?.objects.map((x) => ({ id: x.id, kind: 'request', name: x.servedModel ?? x.requestedModel ?? labelFor('purpose', x.purpose), status: x.status, start: x.startOffsetMs, duration: x.durationMs, depth: 2, trialId: x.trialId })) ?? []),
      ...(tools?.objects.map((x) => ({ id: x.id, kind: 'toolCall', ...namedStatus(x.name, x.malformed ? 'malformed' : x.isError ? 'failed' : null), start: x.startOffsetMs, duration: x.durationMs, depth: 2, trialId: x.trialId })) ?? []),
      ...(commands?.objects.map((x) => ({ id: x.id, kind: 'command', ...namedStatus(x.executable, x.timedOut ? 'timedOut' : x.exitCode ? 'failed' : null), start: x.startOffsetMs, duration: x.durationMs, depth: 2, trialId: x.trialId })) ?? []),
    ];
    const total = trials.total + (requests?.total ?? 0) + (tools?.total ?? 0) + (commands?.total ?? 0);
    const shown = bars.length - phases.objects.length;
    return { bars: [...bars.filter((b) => b.kind === 'phase'), ...bars.filter((b) => b.kind !== 'phase').sort((a, b) => (a.start ?? Infinity) - (b.start ?? Infinity))], hidden: total - shown };
  }, [api, run.id, kinds]));
  const bars = useMemo(() => data?.bars.filter((b) => kinds.has(b.kind)) ?? [], [data, kinds]);
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  const chosen = bars.find((b) => b.id === selected);
  return (
    <>
      <div className="row" role="group" aria-label={t('timeline.show')}>{['phase', 'trial', 'request', 'toolCall', 'command'].map((k) => <label key={k} className="check" {...hint(label('kindHelp', k), label('kind', k))}><input type="checkbox" checked={kinds.has(k)} onChange={(e) => setKinds((old) => { const next = new Set(old); if (e.target.checked) next.add(k); else next.delete(k); return next; })} /><span>{label('kind', k)}</span></label>)}</div>
      {data.hidden > 0 && <Notice tone="warning">{t('common.moreNotShown', { count: data.hidden })}</Notice>}
      <Waterfall title={t('run.tab.timeline')} bars={bars} selected={selected} onSelect={setSelected} maxHeight={560} />
      {chosen && (
        <section className="panel row spread">
          <span {...hint(durationHint(chosen.duration, t('hint.chosenBar')), chosen.name)}><strong dir="auto">{chosen.name}</strong> <span className="muted">{label('kind', chosen.kind)}, {formatDuration(chosen.duration)}</span></span>
          {chosen.trialId && <button type="button" className="btn" data-hint={t('hint.goTrial')} onClick={() => void navigate(`/runs/${run.id}/trials/${chosen.trialId ?? ''}${chosen.kind === 'trial' ? '' : `?at=${chosen.id}`}`)}>{t('request.openTrial')}</button>}
        </section>
      )}
    </>
  );
}
