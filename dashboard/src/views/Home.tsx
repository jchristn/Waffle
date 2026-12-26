import { useCallback } from 'react';
import { Link } from 'react-router-dom';
import Badge from '../components/Badge.tsx';
import CopyButton from '../components/CopyButton.tsx';
import Icon from '../components/Icon.tsx';
import PageHeader from '../components/PageHeader.tsx';
import { Empty, ErrorState, Loading, Notice } from '../components/States.tsx';
import CostTile, { useSumNote, useTokenColumns } from '../components/CostTile.tsx';
import Tile from '../components/Tile.tsx';
import BarList from '../charts/BarList.tsx';
import ColumnChart from '../charts/ColumnChart.tsx';
import type { Page, Run } from '../api/types.ts';
import { useSession } from '../context/SessionContext.tsx';
import { useLiveReload } from '../hooks/useLive.ts';
import { useRemote, type Remote } from '../hooks/useRemote.ts';
import { formatAxisDay, formatBytes, formatCompact, formatDate, formatDateTime, formatNumber, formatOf, formatRelativeTime } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';
import { tokenParts } from '../utils/runNumbers.ts';
import { ScoreCell } from './Runs.tsx';

export interface ServiceLink { name: string; url: string; signIn?: string }

/** Links from /config.json. Only http and https addresses become links. */
export function readServices(value: unknown): ServiceLink[] {
  const list = value !== null && typeof value === 'object' ? (value as { services?: unknown }).services : null;
  if (!Array.isArray(list)) return [];
  return list.flatMap((entry: unknown): ServiceLink[] => {
    const e = (entry ?? {}) as Record<string, unknown>;
    if (typeof e.name !== 'string' || typeof e.url !== 'string') return [];
    try { if (!/^https?:$/.test(new URL(e.url).protocol)) return []; } catch { return []; }
    return [{ name: e.name.slice(0, 64), url: e.url, signIn: typeof e.signIn === 'string' ? e.signIn : undefined }];
  }).slice(0, 12);
}

const DAYS = 14;

export default function Home() {
  const { t, label } = useText();
  const { api, can } = useSession();
  const since = new Date(new Date().setUTCHours(0, 0, 0, 0) - (DAYS - 1) * 86400000).toISOString();
  const active = useRemote(useCallback(async (s: AbortSignal) => {
    const pages = await Promise.all((['running', 'paused', 'waitingForRunner', 'queued'] as const).map((state) => api.list('runs', { state, maxResults: 10 }, s)));
    return { runs: pages.flatMap((p) => p.objects), total: pages.reduce((n, p) => n + p.totalRecords, 0) };
  }, [api]), 30000);
  const recent = useRemote(useCallback((s: AbortSignal) => api.list('runs', { state: 'completed', maxResults: 8, ordering: 'startedDescending' }, s), [api]), 60000);
  const problems = useRemote(useCallback((s: AbortSignal) => Promise.all((['failed', 'incomplete'] as const).map((state) => api.list('runs', { state, maxResults: 5, createdAfterUtc: since }, s))), [api, since]), 60000);
  const usage = useRemote(useCallback((s: AbortSignal) => api.list('analytics/usage', { groupBy: 'day', maxResults: 100, createdAfterUtc: since }, s), [api, since]), 60000);
  const errors = useRemote(useCallback((s: AbortSignal) => api.list('analytics/errors', { maxResults: 5, createdAfterUtc: since }, s), [api, since]), 60000);
  const reload = () => { active.reload(); recent.reload(); problems.reload(); };
  useLiveReload(['run.created', 'run.stateChanged', 'run.deleted'], reload);

  const days = Array.from({ length: DAYS }, (_, i) => new Date(Date.parse(since) + i * 86400000).toISOString().slice(0, 10));
  const byDay = new Map(usage.data?.objects.map((g) => [g.key.slice(0, 10), g]));
  const sum = (pick: (g: { runs: number; inputTokens: number; outputTokens: number }) => number) => (usage.data ? usage.data.objects.reduce((n, g) => n + pick(g), 0) : null);
  const [, , measured, judged] = tokenParts(usage.data?.objects ?? []);
  const tokens = useTokenColumns(usage.data?.objects ?? []);
  const sumNote = useSumNote();
  const bad = problems.data?.flatMap((p) => p.objects) ?? [];
  const badTotal = problems.data?.reduce((n, p) => n + p.totalRecords, 0) ?? null;

  return (
    <>
      <PageHeader page="home">{can('tenantAdministrator') && <Link className="btn btn-primary" to="/runs/new"><Icon name="plus" />{t('nav.newRun')}</Link>}</PageHeader>
      <div className="tiles">
        <Tile label={t('home.active')} value={active.data ? formatNumber(active.data.total) : '-'} to="/runs?state=running" />
        <Tile label={t('home.runs', { count: DAYS })} value={formatCompact(sum((g) => g.runs))} to="/runs" />
        <Tile label={t('home.tokens', { count: DAYS })} value={formatCompact(sum((g) => g.inputTokens + g.outputTokens))} note={sumNote(measured, judged, formatCompact, judged > 0 ? (sum((g) => g.inputTokens + g.outputTokens) ?? 0) - judged : null) || undefined} to="/analytics/usage" />
        <CostTile label={t('home.cost', { count: DAYS })} groups={usage.data?.objects ?? null} to="/analytics/usage" />
        <Tile label={t('home.problems', { count: DAYS })} value={formatNumber(badTotal)} to="/runs?state=failed" />
      </div>
      <div className="grid-2">
        <RunCard title={t('home.activeRuns')} state={active} rows={active.data?.runs.slice(0, 8)} empty={t('home.noActive')} progress />
        <RunCard title={t('home.recent')} state={recent} rows={recent.data?.objects} empty={t('home.noRecent')} />
      </div>
      <div className="grid-2">
        <ColumnChart
          title={t('home.usage')} note={t('home.usageNote')} xName={t('chart.day')} format={(v) => formatCompact(v)} formatFull={(v) => formatNumber(v)}
          parts={tokens.parts}
          data={days.map((d) => { const g = byDay.get(d); return { key: d, label: formatDate(`${d}T12:00:00Z`), axis: formatAxisDay(`${d}T12:00:00Z`), values: tokens.values(g ? [g] : []) }; })}
        />
        <RunCard title={t('home.failures')} state={problems} rows={problems.data ? bad.slice(0, 6) : undefined} empty={t('home.noFailures')} />
      </div>
      {errors.data && errors.data.objects.length > 0 && <BarList title={t('home.errors')} nameHead={label('field', 'errorClass')} valueHead={label('field', 'trials')} format={(v) => formatNumber(v)} rows={errors.data.objects.map((e) => ({ key: `${e.errorClass} ${e.model ?? ''}`, name: `${label('errorClass', e.errorClass)}${e.model ? ` (${e.model})` : ''}`, value: e.count, details: [{ name: label('field', 'runs'), value: formatNumber(e.runs) }, { name: label('field', 'lastUtc'), value: formatDateTime(e.lastUtc) }], hint: e.example ?? undefined }))} />}
      <Health />
      <Services />
    </>
  );
}

function RunCard({ title, state, rows, empty, progress = false }: { title: string; state: Pick<Remote<unknown>, 'error' | 'reload'>; rows?: readonly Run[]; empty: string; progress?: boolean }) {
  const { t } = useText();
  return (
    <section className="panel">
      <h2>{title}</h2>
      {state.error && !rows ? <ErrorState error={state.error} onRetry={state.reload} /> : !rows ? <Loading /> : rows.length === 0 ? <Empty title={empty} icon="run" /> : (
        <ul className="run-list">
          {rows.map((r) => (
            <li key={r.id}>
              <Link to={`/runs/${r.id}`}><strong className="wrap-anywhere">{r.name}</strong><span className="muted small wrap-anywhere">{r.model ?? r.subjectName}, {formatRelativeTime(r.startedUtc ?? r.createdUtc)}</span></Link>
              {progress ? <span className="run-progress"><span className="meter" role="progressbar" aria-label={t('run.progress')} aria-valuemin={0} aria-valuemax={Math.max(1, r.trialCount)} aria-valuenow={r.completedTrials}><span style={{ width: `${r.trialCount > 0 ? (r.completedTrials / r.trialCount) * 100 : 0}%` }} /></span><span className="small num">{formatOf(r.completedTrials, r.trialCount)}</span></span> : <ScoreCell run={r} />}
              <Badge status={r.state} />
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

function Health() {
  const { t, label } = useText();
  const { api } = useSession();
  const { data, error } = useRemote(useCallback(async (s: AbortSignal) => {
    const [ready, info, runners] = await Promise.all([api.ready(s), api.serverInfo(s), api.list('runners', { maxResults: 1, state: 'online' }, s)]);
    return { ready, info, runners: (runners as Page<unknown>).totalRecords };
  }, [api]), 30000);
  return (
    <section className="panel">
      <div className="panel-head"><h2>{t('home.health')}</h2><Link to="/server">{t('nav.server')}</Link></div>
      {error && !data ? <ErrorState error={error} /> : !data ? <Loading /> : (
        <>
          <dl className="facts">
            <div><dt>{t('shell.server')}</dt><dd><Badge status={data.ready.status} /></dd></div>
            {Object.entries(data.ready.checks).filter(([name]) => name !== 'server').map(([name, v]) => <div key={name}><dt>{label('health', name)}</dt><dd><Badge status={v === 'ok' ? 'ok' : 'error'} text={v === 'ok' ? undefined : label('error', v)} /></dd></div>)}
            <div><dt>{t('home.runners')}</dt><dd><Link to="/runners?state=online">{formatNumber(data.runners)}</Link></dd></div>
            <div><dt>{label('field', 'queuedRuns')}</dt><dd>{formatNumber(data.info.queuedRuns)}</dd></div>
            {data.info.contentBytes > 0 && <div><dt>{label('field', 'contentBytes')}</dt><dd>{formatBytes(data.info.contentBytes)} / {formatBytes(data.info.contentLimitBytes)}</dd></div>}
          </dl>
          {data.info.contentWarning && <Notice tone="warning">{t('server.contentWarning')}</Notice>}
          {data.info.developmentKeys && <Notice tone="warning">{t('server.developmentKeys')}</Notice>}
        </>
      )}
    </section>
  );
}

function Services() {
  const { t } = useText();
  const { api } = useSession();
  const { data } = useRemote(useCallback(async (s: AbortSignal) => readServices(await api.siteConfig(s)), [api]));
  if (!data || data.length === 0) return null;
  return (
    <section className="panel" data-testid="services">
      <h2>{t('home.services')}</h2>
      <p className="muted">{t('home.servicesNote')}</p>
      <ul className="service-list">{data.map((x) => <li key={x.name}><a href={x.url} target="_blank" rel="noreferrer">{x.name}<Icon name="external" size={13} /></a><code className="ltr small">{x.url}</code>{x.signIn && <span className="row-tight small"><code className="ltr">{x.signIn}</code><CopyButton value={x.signIn} /></span>}</li>)}</ul>
    </section>
  );
}
