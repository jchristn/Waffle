import { useCallback } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import Icon from '../../components/Icon.tsx';
import LocalTable, { type LocalColumn } from '../../components/LocalTable.tsx';
import PageHeader from '../../components/PageHeader.tsx';
import { Empty, ErrorState, Loading, Notice } from '../../components/States.tsx';
import ScorePlot from '../../charts/ScorePlot.tsx';
import { tipText, useTip, type TipContent, type TipRow } from '../../charts/Tip.tsx';
import { heat } from '../../charts/heat.ts';
import type { LeaderboardEntry, LeaderboardScore } from '../../api/types.ts';
import { readAll } from '../../api/waffle.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useChoices } from '../../hooks/useChoices.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatDateTime, formatList, formatNumber, formatPercent, formatRate } from '../../i18n/formatters.ts';
import { hint, valueHelp } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { AnalyticsFilters, useAnalyticsFilter } from './common.tsx';
import { measure } from './measures.ts';
import { BestTiles, HostsNotice, MeasureBars, QualityCharts, SideBySide, SpeedCharts, UseCharts, Weigh, WeighCharts } from './ModelCharts.tsx';
import { closeRace, countedDimensions, entryKey, entryName, notCounted, scoreOf, shownDimensions } from './leaderboard.ts';

/** Rows of the plot. The table has every model. */
const PLOTTED = 25;

/** Groups of charts. The first one also has the table. */
const VIEWS = ['overview', 'quality', 'speed', 'use', 'weigh', 'side'] as const;

/** Name with the place in front. */
const placed = (e: LeaderboardEntry): string => (e.rank === null ? entryName(e) : `${formatNumber(e.rank)}. ${entryName(e)}`);

const intervalOf = (s: { low: number | null; high: number | null }): string | null => (s.low !== null && s.high !== null ? `${formatPercent(s.low)} - ${formatPercent(s.high)}` : null);

export default function Leaderboard() {
  const { t, label } = useText();
  const { api, can } = useSession();
  const navigate = useNavigate();
  const { on, tip } = useTip();
  const filter = useAnalyticsFilter(365);
  const subjects = useChoices('subjects');
  const dimensions = useChoices('dimensions');
  const { createdAfterUtc, subjectId, model, dimension } = filter.query;
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => readAll((q) => api.list('analytics/leaderboard', { ...q, createdAfterUtc, subjectId, dimension }, s), 1000), [api, createdAfterUtc, subjectId, dimension]));
  const profiled = useRemote(useCallback((s: AbortSignal) => api.list('analytics/models', { createdAfterUtc, subjectId, dimension, maxResults: 100 }, s), [api, createdAfterUtc, subjectId, dimension]));
  const view = VIEWS.find((v) => v === filter.value('view')) ?? 'overview';
  const all = data?.objects ?? [];
  // The ranks are those among all models, so the choice of one only hides the others.
  const entries = all.filter((e) => !model || e.model === model);
  const ranked = entries.filter((e) => e.rank !== null);
  // Numbers of a model without a rank come from fewer tests, so they are not drawn next to the others.
  const profiles = (profiled.data?.objects ?? []).filter((p) => p.rank !== null && (!model || p.model === model));
  const others = entries.filter((e) => e.rank === null);
  const counted = countedDimensions(all);
  const names = (list: readonly string[]) => formatList(list.map((d) => label('dimension', d)));
  const chosen = dimension ? label('dimension', String(dimension)) : null;

  const details = (e: LeaderboardEntry): TipRow[] => [
    { name: label('field', 'cases'), value: formatNumber(e.cases) },
    { name: label('field', 'runs'), value: formatNumber(e.runs) },
    ...(e.tokensPerSecond === null ? [] : [{ name: label('field', 'tokensPerSecond'), value: formatRate(e.tokensPerSecond) }]),
    { name: label('field', 'lastUtc'), value: formatDateTime(e.lastUtc) },
  ];
  const readout = (e: LeaderboardEntry, d: LeaderboardScore): TipContent => {
    const interval = intervalOf(d);
    const reason = notCounted(d);
    return {
      title: `${entryName(e)}, ${label('dimension', d.dimension)}`,
      rows: [
        { name: label('field', 'score'), value: formatPercent(d.score), color: heat(d.score) },
        ...(interval ? [{ name: t('chart.interval'), value: interval }] : []),
        ...(d.confidence ? [{ name: label('field', 'confidence'), value: label('confidence', d.confidence) }] : []),
        { name: label('field', 'cases'), value: formatNumber(d.cases) },
        { name: label('field', 'subDimensions'), value: formatNumber(d.subDimensions) },
        { name: label('field', 'judgeModel'), value: d.judgeModel ?? label('confidence', 'none') },
        { name: label('field', 'runId'), value: d.runName },
        { name: label('field', 'startedUtc'), value: formatDateTime(d.atUtc) },
      ],
      note: reason ? t(`leaderboard.${reason}`) : undefined,
    };
  };
  const cell = (e: LeaderboardEntry, id: string) => {
    const d = scoreOf(e, id);
    if (!d) return <span className="muted">-</span>;
    const content = readout(e, d);
    return <Link className={`heat-cell${d.ranked ? '' : ' heat-apart'}`} to={`/runs/${d.runId}/cases?dimension=${encodeURIComponent(id)}`} aria-description={tipText(content)} {...on(content)}>{formatPercent(d.score, 0)}</Link>;
  };
  const columns: LocalColumn<LeaderboardEntry>[] = [
    { key: 'model', label: label('field', 'model'), help: t('hint.leaderboardName'), pinned: true, sortBy: entryName, render: (e) => <strong>{placed(e)}</strong> },
    { key: 'score', label: label('field', 'score'), help: chosen ? t('hint.leaderboardScoreOf', { name: chosen }) : `${t('hint.leaderboardScore')}\n${t('hint.leaderboardInterval')}`, numeric: true, sortBy: (e) => e.score, render: (e) => <strong>{formatPercent(e.score)}</strong> },
    ...shownDimensions(all).map((id) => ({ key: `dimension ${id}`, label: label('dimension', id), help: `${valueHelp('dimension', id)} ${t('leaderboard.tableNote')}`.trim(), numeric: true, sortBy: (e: LeaderboardEntry) => scoreOf(e, id)?.score ?? null, style: (e: LeaderboardEntry) => { const d = scoreOf(e, id); return d ? { background: heat(d.score) } : undefined; }, render: (e: LeaderboardEntry) => cell(e, id) })),
    { key: 'tokensPerSecond', label: label('field', 'tokensPerSecond'), help: t('hint.measure.speed'), numeric: true, sortBy: (e) => e.tokensPerSecond, render: (e) => (e.tokensPerSecond === null ? '-' : formatRate(e.tokensPerSecond)) },
    { key: 'runs', label: label('field', 'runs'), help: t('hint.leaderboardRuns'), numeric: true, sortBy: (e) => e.runs, render: (e) => formatNumber(e.runs) },
    { key: 'lastUtc', label: label('field', 'lastUtc'), help: t('hint.leaderboardLast'), sortBy: (e) => Date.parse(e.lastUtc), render: (e) => formatDateTime(e.lastUtc) },
  ];
  return (
    <>
      <PageHeader page="leaderboard">{can('tenantAdministrator') && <Link className="btn btn-primary" to="/runs/new" {...hint(t('hint.newRun'), t('nav.newRun'))}><Icon name="plus" />{t('nav.newRun')}</Link>}</PageHeader>
      <AnalyticsFilters filter={filter} selects={[
        { name: 'dimension', label: label('field', 'dimension'), hint: t('hint.leaderboardDimension'), any: t('leaderboard.shared'), choices: dimensions.map((d) => ({ value: d.id, label: label('dimension', d.id) })) },
        { name: 'subjectId', label: label('field', 'subjectId'), hint: t('hint.filterSubject'), choices: subjects.map((s) => ({ value: s.id, label: s.name })) },
        { name: 'model', label: label('field', 'model'), hint: t('hint.leaderboardModel'), choices: [...new Set(all.map((e) => e.model))].sort().map((m) => ({ value: m, label: m })) },
      ]} />
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : entries.length === 0 ? <Empty title={t('analytics.none')} icon="star">{t('analytics.noneHelp')}</Empty> : (
        <>
          {data.total > all.length && <Notice tone="warning">{t('common.moreNotShown', { count: data.total - all.length })}</Notice>}
          {all.length === 1 && <Notice>{t('leaderboard.one')}</Notice>}
          {closeRace(ranked) && <Notice>{t('leaderboard.close')}</Notice>}
          <div className="segmented view-switch" role="group" aria-label={t('charts.views')}>{VIEWS.map((v) => <button key={v} type="button" {...hint(t(`hint.view.${v}`), t(`charts.view.${v}`))} aria-pressed={view === v} onClick={() => filter.set('view', v === 'overview' ? '' : v)}>{t(`charts.view.${v}`)}</button>)}</div>
          {view === 'overview' && <HostsNotice profiles={profiles} />}
          {view === 'overview' && <BestTiles profiles={profiles} />}
          {view === 'overview' && ranked.length > 0 && <ScorePlot
            title={chosen ? t('leaderboard.rankingBy', { name: chosen }) : t('leaderboard.ranking')}
            help={chosen ? t('hint.rankingOf', { name: chosen }) : `${t('hint.leaderboard.ranking')}\n${t('hint.leaderboardInterval')}`} note={chosen ? undefined : t('leaderboard.mean', { names: names(counted) })}
            rows={ranked.slice(0, PLOTTED).map((e) => ({ key: entryKey(e), name: placed(e), entries: [{ score: e.score, low: e.low, high: e.high }], details: details(e), onPick: () => void navigate(`/runs/${(e.dimensions.find((d) => d.ranked) ?? e.dimensions[0]!).runId}`) }))}
          />}
          {profiled.error && !profiled.data ? <ErrorState error={profiled.error} onRetry={profiled.reload} /> : !profiled.data ? <Loading /> : profiles.length === 0 ? view !== 'overview' && <Notice>{t('charts.noRank')}</Notice>
            : view === 'quality' ? <QualityCharts profiles={profiles} entries={ranked} />
            : view === 'speed' ? <SpeedCharts profiles={profiles} />
            : view === 'use' ? <UseCharts profiles={profiles} />
            : view === 'weigh' ? <WeighCharts profiles={profiles} value={filter.value} set={filter.set} />
            : view === 'side' ? <SideBySide key={profiles.map(entryKey).join()} profiles={profiles} entries={ranked} />
            : (
              <>
                <div className="charts"><MeasureBars profiles={profiles} of="speed" /><MeasureBars profiles={profiles} of="answer" /><MeasureBars profiles={profiles} of="tokensPerSolved" /><MeasureBars profiles={profiles} of="solved" /></div>
                {profiles.some((p) => p.tokensPerSecond !== null) && <Weigh profiles={profiles} x={measure('speed')} y={measure('score')} />}
              </>
            )}
          {view === 'overview' && <section className="table-card" aria-label={t('leaderboard.table')}>
            <div className="table-title"><h2 {...hint(t('hint.leaderboard.table'), t('leaderboard.table'))}>{t('leaderboard.table')}</h2></div>
            <p className="muted small">{t('leaderboard.tableNote')}{all.some((e) => e.dimensions.some((d) => !d.ranked)) && ` ${t('leaderboard.starred')}`}</p>
            <LocalTable label={t('leaderboard.table')} rows={entries} rowId={entryKey} columns={columns} tableClass="heat" defaultSort="-score" />
          </section>}
          {others.length > 0 && <section className="panel stack-sm"><h2 {...hint(t('hint.leaderboard.unranked'), t('leaderboard.unranked'))}>{t('leaderboard.unranked')}</h2><ul className="plain small">{others.map((e) => <li key={entryKey(e)}><strong>{entryName(e)}</strong>: {t('leaderboard.missing', { names: names(e.missingDimensions) })}</li>)}</ul></section>}
          {tip}
        </>
      )}
    </>
  );
}
