import { useCallback, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import Badge from '../../components/Badge.tsx';
import { Empty, ErrorState, Loading, Notice } from '../../components/States.tsx';
import { TotalTiles } from '../../components/RunNotes.tsx';
import Tile from '../../components/Tile.tsx';
import Waterfall, { type Bar } from '../../charts/Waterfall.tsx';
import type { RunProgress } from '../../api/events.ts';
import type { Run, RunEvent } from '../../api/types.ts';
import { readAll } from '../../api/waffle.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useLive } from '../../hooks/useLive.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatCompact, formatCurrency, formatDuration, formatList, formatNumber, formatOf, formatPercent, formatRate, formatTime } from '../../i18n/formatters.ts';
import { labelFor, useText } from '../../i18n/useText.ts';
import { runEventText } from '../../utils/messages.ts';
import { onlyPacks } from '../../utils/runResult.ts';
import { counted } from './progress.ts';
import { isReplay, onlyMeasured } from '../../utils/runNumbers.ts';
import { isActive } from './runActions.tsx';
import RunResult from './RunResult.tsx';

const EVENT_LIMIT = 500;

/** Events by sequence without repeats, newest first, and never more than the limit. */
export function mergeEvents(old: readonly RunEvent[], added: readonly RunEvent[]): RunEvent[] {
  const all = new Map(old.map((e) => [e.id, e]));
  for (const e of added) all.set(e.id, e);
  return [...all.values()].sort((a, b) => b.sequence - a.sequence).slice(0, EVENT_LIMIT);
}

/** The settings that ended a step, by their names. */
function limitText(names: string): string {
  return formatList(names.split(',').map((x) => labelFor('settingName', x.trim())));
}

export function Live({ run }: { run: Run }) {
  const { t, label } = useText();
  const { api, link, epoch } = useSession();
  const [progress, setProgress] = useState<RunProgress | null>(null);
  // A run may have been paused for hours before this page opened, so the rate counts from the first report seen.
  const [from, setFrom] = useState<{ elapsedMs: number; outputTokens: number } | null>(null);
  const [live, setLive] = useState<RunEvent[]>([]);
  const stored = useRemote(useCallback((s: AbortSignal) => { void epoch; return api.runList(run.id, 'events', { maxResults: 200, ordering: 'positionDescending' }, s); }, [api, run.id, epoch]));
  const phases = useRemote(useCallback((s: AbortSignal) => { void epoch; void run.state; return api.runList(run.id, 'phases', { maxResults: 100 }, s); }, [api, run.id, epoch, run.state]), isActive(run) ? 5000 : 0);
  const reloadPhases = phases.reload;
  useLive((events) => {
    const mine = events.filter((e) => e.runId === run.id);
    const last = mine.filter((e) => e.type === 'run.progress').at(-1);
    if (last) {
      const next = last.data as unknown as RunProgress;
      setProgress(next);
      setFrom((old) => old ?? { elapsedMs: next.elapsedMs, outputTokens: next.outputTokens });
    }
    // A step is written when it starts, so the list needs no reload of the page to show it.
    if (mine.some((e) => e.type === 'run.results' && Array.isArray(e.data.kinds) && e.data.kinds.includes('phases'))) reloadPhases();
    const added = mine.filter((e) => e.type === 'run.event').map((e) => e.data as unknown as RunEvent);
    if (added.length > 0) setLive((old) => mergeEvents(old, added));
  });
  const events = useMemo(() => mergeEvents(stored.data?.objects ?? [], live), [stored.data, live]);
  const active = isActive(run);
  // The last report of a runner can be older than the end of its run, and then the record is right.
  const p: Omit<RunProgress, 'message'> = (active ? progress : null) ?? { phase: onlyPacks(run) ? 'packs' : active ? 'running' : 'done', totalTrials: run.trialCount, completedTrials: run.completedTrials, activeTrials: 0, errors: run.errorCount, inputTokens: run.inputTokens, outputTokens: run.outputTokens, requests: run.requests + run.measurementRequests, retries: run.retries, estimatedCostUsd: run.estimatedCostUsd, packTrials: run.packTrials, completedPackTrials: run.completedPackTrials, passedPackTrials: run.passedPackTrials, elapsedMs: run.durationMs ?? (run.startedUtc ? Date.now() - Date.parse(run.startedUtc) : 0) };
  const measured = !active && onlyMeasured(run);
  const { step, done, total } = measured ? { step: 'performance', done: run.measurementRequests, total: run.measurementRequests } : counted(p);
  const share = total > 0 ? done / total : 0;
  const rate = progress && from && active ? (p.elapsedMs > from.elapsedMs ? (p.outputTokens - from.outputTokens) / ((p.elapsedMs - from.elapsedMs) / 1000) : null) : !active && run.durationMs && !isReplay(run) && !measured ? p.outputTokens / (run.durationMs / 1000) : null;
  const phase = active && run.state !== 'running' ? label('status', run.state) : label('phase', active ? p.phase : 'done');
  const waiting = Math.max(0, p.totalTrials - p.completedTrials - p.activeTrials);
  return (
    <>
      {active && link !== 'live' && <Notice tone="warning">{t('live.disconnected')}</Notice>}
      {!active && <RunResult run={run} />}
      <section className="panel stack-sm">
        <div className="row spread"><strong>{phase}</strong>{total > 0 && <span className="num">{formatOf(done, total)} ({formatPercent(share, 0)})</span>}</div>
        <div className="meter meter-big" role="progressbar" aria-label={t('run.progress')} aria-valuemin={0} aria-valuemax={Math.max(1, total)} aria-valuenow={done}><span style={{ width: `${share * 100}%` }} /></div>
        {!active && run.notApplicableCount > 0 && <p className="muted small">{t('newRun.notApplicable', { count: run.notApplicableCount })}</p>}
      </section>
      <div className="tiles">
        {active && <Tile label={t('live.active')} value={formatNumber(p.activeTrials)} />}
        {active ? <Tile label={t('live.waiting')} value={formatNumber(waiting)} /> : waiting > 0 && <Tile label={label('status', 'notRun')} value={formatNumber(waiting)} />}
        <Tile label={label('field', 'errorCount')} value={formatNumber(p.errors)} to={`/runs/${run.id}/cases?t.status=error`} />
        <Tile label={label('field', 'retries')} value={formatNumber(p.retries)} />
        <Tile label={label('field', 'requests')} value={p.requests === 0 && p.outputTokens > 0 ? '-' : formatCompact(p.requests)} note={p.requests === 0 && p.outputTokens > 0 ? t('missing.notRecorded') : undefined} to={`/runs/${run.id}/requests`} />
        {active ? <Tile label={t('newRun.tokens')} value={formatCompact(p.inputTokens + p.outputTokens)} /> : <TotalTiles run={run} to={`/runs/${run.id}/usage`} />}
        <Tile label={t('live.rate')} value={rate === null ? '-' : formatRate(rate)} />
        {active && <Tile label={label('field', 'estimatedCostUsd')} value={formatCurrency(p.estimatedCostUsd)} note={p.estimatedCostUsd === null ? t('newRun.noPrices') : label('tokensSource', 'estimated')} />}
        <Tile label={t('live.elapsed')} value={formatDuration(p.elapsedMs)} />
      </div>
      <div className="grid-2">
        <section className="panel">
          <h2>{t('live.phases')}</h2>
          {phases.error && !phases.data ? <ErrorState error={phases.error} onRetry={phases.reload} /> : !phases.data ? <Loading /> : phases.data.objects.length === 0 ? <Empty title={active ? t('live.noPhases') : t('run.noneOfKind', { title: t('live.phases') })} /> : (
            <ul className="run-list">{phases.data.objects.map((x) => <li key={x.id}><span><strong>{label('phase', x.name)}</strong> <span className="muted small">{active && x.status === 'running' && x.name === step && total > 0 ? formatOf(done, total) : x.itemCount > 0 && formatOf(x.completedCount, x.itemCount)}{x.limitReached && <>{x.itemCount > 0 && ', '}{t('live.limit', { limit: limitText(x.limitReached) })}</>}</span></span><span className="num small">{formatDuration(x.durationMs)}</span><Badge status={x.status} /></li>)}</ul>
          )}
        </section>
        <section className="panel">
          <h2>{t('live.events')}</h2>
          {stored.error && events.length === 0 ? <ErrorState error={stored.error} onRetry={stored.reload} /> : events.length === 0 ? <Empty title={t('live.noEvents')} /> : (
            <ol className="event-list" tabIndex={0} aria-label={t('live.events')}>{events.map((e) => <li key={e.id}><time className="muted small num nowrap" dateTime={e.createdUtc}>{formatTime(e.createdUtc)}</time><Badge status={e.severity} /><span className="wrap-anywhere" dir="auto">{runEventText(e)}</span></li>)}</ol>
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
      ...trials.objects.map((x) => ({ id: x.id, kind: 'trial', name: `${x.caseKey} #${x.trialNumber}`, status: x.status, start: x.startOffsetMs, duration: x.durationMs, depth: 1, trialId: x.id })),
      ...(requests?.objects.map((x) => ({ id: x.id, kind: 'request', name: x.servedModel ?? x.requestedModel ?? labelFor('purpose', x.purpose), status: x.status, start: x.startOffsetMs, duration: x.durationMs, depth: 2, trialId: x.trialId })) ?? []),
      ...(tools?.objects.map((x) => ({ id: x.id, kind: 'toolCall', name: x.name, status: x.isError ? 'failed' : null, start: x.startOffsetMs, duration: x.durationMs, depth: 2, trialId: x.trialId })) ?? []),
      ...(commands?.objects.map((x) => ({ id: x.id, kind: 'command', name: x.executable, status: x.exitCode ? 'failed' : null, start: x.startOffsetMs, duration: x.durationMs, depth: 2, trialId: x.trialId })) ?? []),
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
      <div className="row" role="group" aria-label={t('timeline.show')}>{['phase', 'trial', 'request', 'toolCall', 'command'].map((k) => <label key={k} className="check"><input type="checkbox" checked={kinds.has(k)} onChange={(e) => setKinds((old) => { const next = new Set(old); if (e.target.checked) next.add(k); else next.delete(k); return next; })} /><span>{label('kind', k)}</span></label>)}</div>
      {data.hidden > 0 && <Notice tone="warning">{t('common.moreNotShown', { count: data.hidden })}</Notice>}
      <Waterfall title={t('run.tab.timeline')} bars={bars} selected={selected} onSelect={setSelected} maxHeight={560} />
      {chosen && (
        <section className="panel row spread">
          <span><strong dir="auto">{chosen.name}</strong> <span className="muted">{label('kind', chosen.kind)}, {formatDuration(chosen.duration)}</span></span>
          {chosen.trialId && <button type="button" className="btn" onClick={() => void navigate(`/runs/${run.id}/trials/${chosen.trialId ?? ''}${chosen.kind === 'trial' ? '' : `?at=${chosen.id}`}`)}>{t('request.openTrial')}</button>}
        </section>
      )}
    </>
  );
}
