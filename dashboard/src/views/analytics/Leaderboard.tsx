import { useCallback, type ReactNode } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import Icon from '../../components/Icon.tsx';
import LocalTable, { type LocalColumn } from '../../components/LocalTable.tsx';
import PageHeader from '../../components/PageHeader.tsx';
import Badge from '../../components/Badge.tsx';
import { Empty, ErrorState, Loading, Notice } from '../../components/States.tsx';
import ScorePlot from '../../charts/ScorePlot.tsx';
import { tipText, useTip, type TipContent, type TipRow } from '../../charts/Tip.tsx';
import { heat } from '../../charts/heat.ts';
import type { LeaderboardEntry, LeaderboardScore } from '../../api/types.ts';
import { readAll } from '../../api/waffle.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useChoices } from '../../hooks/useChoices.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatCount, formatDateTime, formatList, formatNumber, formatPercent, formatRate } from '../../i18n/formatters.ts';
import { hint, valueHelp } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { sentenceText } from '../../utils/messages.ts';
import { AnalyticsFilters, useAnalyticsFilter } from './common.tsx';
import { useTestSets } from './testSets.ts';
import { measure } from './measures.ts';
import { BestTiles, HostsNotice, MeasureBars, QualityCharts, SideBySide, SpeedCharts, UseCharts, Weigh, WeighCharts } from './ModelCharts.tsx';
import { behaviorDimensions, countedDimensions, countedSuites, entryKey, entryName, leaders, notCounted, pairsOf, placedName, poolsOf, rankText, scoreOf, shownDimensions, suitesText, type Pair } from './leaderboard.ts';

/** Rows of the plot. The table has every model. */
const PLOTTED = 25;

/** Groups of charts. The first one also has the table. */
const VIEWS = ['overview', 'quality', 'speed', 'use', 'weigh', 'side', 'pairs', 'setup'] as const;

const intervalOf = (s: { low: number | null; high: number | null }): string | null => (s.low !== null && s.high !== null ? `${formatPercent(s.low)} - ${formatPercent(s.high)}` : null);

export default function Leaderboard() {
  const { t, label } = useText();
  const { api, can } = useSession();
  const navigate = useNavigate();
  const { on, tip } = useTip();
  const filter = useAnalyticsFilter(365);
  const sets = useTestSets(filter), { tests } = sets;
  const subjects = useChoices('subjects');
  const dimensions = useChoices('dimensions');
  const { createdAfterUtc, subjectId, model, dimension, hardware } = filter.query;
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => readAll((q) => api.list('analytics/leaderboard', { ...q, createdAfterUtc, subjectId, dimension, hardware, tests }, s), 1000), [api, createdAfterUtc, subjectId, dimension, hardware, tests]));
  const profiled = useRemote(useCallback((s: AbortSignal) => api.list('analytics/models', { createdAfterUtc, subjectId, dimension, hardware, tests, maxResults: 100 }, s), [api, createdAfterUtc, subjectId, dimension, hardware, tests]));
  const view = VIEWS.find((v) => v === filter.value('view')) ?? 'overview';
  const all = data?.objects ?? [];
  // The ranks are those among all models, so the choice of one only hides the others.
  const matching = all.filter((e) => !model || e.model === model);
  // Scores of different pools cover different dimensions, so only one pool is shown at a time.
  const pools = poolsOf(matching);
  const pool = pools.find((p) => String(p.pool) === filter.value('pool')) ?? pools[0];
  const ranked = pool?.entries ?? [];
  const others = matching.filter((e) => e.rankFrom === null);
  const entries = [...ranked, ...others];
  // Numbers of a model without a rank come from other tests, so they are not drawn next to the others.
  const profiles = (profiled.data?.objects ?? []).filter((p) => p.rankFrom !== null && p.pool === pool?.pool && (!model || p.model === model));
  const counted = countedDimensions(ranked);
  const first = model ? [] : leaders(ranked);
  const notMeasured = [...new Set(ranked.flatMap((e) => e.notMeasured))].sort();
  const smallest = ranked[0]?.smallestDifference ?? null;
  const points = (v: number) => t('leaderboard.points', { value: formatNumber(v * 100, 1) });
  const placed = (e: LeaderboardEntry) => placedName(e, t);
  const names = (list: readonly string[]) => formatList(list.map((d) => label('dimension', d)));
  const chosen = dimension ? label('dimension', String(dimension)) : null;

  const details = (e: LeaderboardEntry): TipRow[] => [
    { name: t('leaderboard.rank'), value: rankText(e, t) ?? '-' },
    { name: label('field', 'cases'), value: formatNumber(e.cases) },
    { name: label('field', 'runs'), value: formatNumber(e.runs) },
    ...(e.casesTooLong > 0 ? [{ name: label('field', 'casesTooLong'), value: formatNumber(e.casesTooLong) }] : []),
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
    if (!d) return e.notMeasured.includes(id) ? <span className="muted small" {...hint(t('hint.notMeasured'), t('leaderboard.notMeasured'))}>{t('leaderboard.notMeasured')}</span> : <span className="muted">-</span>;
    const content = readout(e, d);
    return <Link className={`heat-cell${d.ranked || !d.capability ? '' : ' heat-apart'}`} to={`/runs/${d.runId}/cases?dimension=${encodeURIComponent(id)}`} aria-description={tipText(content)} {...on(content)}>{formatPercent(d.score, 0)}</Link>;
  };
  const scoreColumn = (id: string): LocalColumn<LeaderboardEntry> => ({ key: `dimension ${id}`, label: label('dimension', id), help: `${valueHelp('dimension', id)} ${t('leaderboard.tableNote')}`.trim(), numeric: true, sortBy: (e) => scoreOf(e, id)?.score ?? null, style: (e) => { const d = scoreOf(e, id); return d ? { background: heat(d.score) } : undefined; }, render: (e) => cell(e, id) });
  const nameColumn: LocalColumn<LeaderboardEntry> = { key: 'model', label: label('field', 'model'), help: t('hint.leaderboardName'), pinned: true, sortBy: entryName, render: (e) => <strong>{entryName(e)}</strong> };
  const rankColumn: LocalColumn<LeaderboardEntry> = { key: 'rank', label: t('leaderboard.rank'), help: t('hint.leaderboardRank'), sortBy: (e) => e.rankFrom, render: (e) => rankText(e, t) ?? <span className="muted">{t('leaderboard.noRank')}</span> };
  const columns: LocalColumn<LeaderboardEntry>[] = [
    nameColumn, rankColumn,
    { key: 'groups', label: label('field', 'groups'), help: t('fieldHelp.groups'), hidden: true, sortBy: (e) => e.groups[0] ?? null, render: (e) => (e.groups.length > 0 ? formatList(e.groups.map((g) => formatNumber(g)), 'unit') : '-') },
    { key: 'score', label: label('field', 'score'), help: chosen ? t('hint.leaderboardScoreOf', { name: chosen }) : t('hint.leaderboardScore'), numeric: true, sortBy: (e) => e.score, render: (e) => <strong>{formatPercent(e.score)}</strong> },
    ...shownDimensions(entries).map(scoreColumn),
    { key: 'tokensPerSecond', label: label('field', 'tokensPerSecond'), help: t('hint.measure.speed'), numeric: true, sortBy: (e) => e.tokensPerSecond, render: (e) => (e.tokensPerSecond === null ? '-' : formatRate(e.tokensPerSecond)) },
    { key: 'runs', label: label('field', 'runs'), help: t('hint.leaderboardRuns'), numeric: true, sortBy: (e) => e.runs, render: (e) => formatNumber(e.runs) },
    { key: 'lastUtc', label: label('field', 'lastUtc'), help: t('hint.leaderboardLast'), sortBy: (e) => Date.parse(e.lastUtc), render: (e) => formatDateTime(e.lastUtc) },
  ];
  const tokens = (v: number | null) => (v === null ? t('leaderboard.untold') : formatCount(v, 'tokens'));
  const usual = (v: number | string | null) => (v === null ? t('leaderboard.default') : typeof v === 'number' ? formatNumber(v, 3) : v);
  const setupColumn = (name: string, render: LocalColumn<LeaderboardEntry>['render'], sortBy?: LocalColumn<LeaderboardEntry>['sortBy'], extra: Partial<LocalColumn<LeaderboardEntry>> = {}): LocalColumn<LeaderboardEntry> => ({ key: name, label: label('field', name), help: t(`fieldHelp.${name}`), render, sortBy, ...extra });
  const setupColumns: LocalColumn<LeaderboardEntry>[] = [
    nameColumn, rankColumn,
    setupColumn('hardware', (e) => e.setup.hardware ?? t('leaderboard.untold'), (e) => e.setup.hardware),
    setupColumn('quantization', (e) => e.setup.quantization ?? t('leaderboard.untold'), (e) => e.setup.quantization),
    setupColumn('parameterSize', (e) => e.setup.parameterSize ?? t('leaderboard.untold'), (e) => e.setup.parameterSize),
    setupColumn('contextTokens', (e) => tokens(e.setup.contextTokens), (e) => e.setup.contextTokens, { numeric: true }),
    setupColumn('casesTooLong', (e) => formatNumber(e.casesTooLong), (e) => e.casesTooLong, { numeric: true }),
    setupColumn('maxContextTokens', (e) => tokens(e.setup.maxContextTokens), (e) => e.setup.maxContextTokens, { numeric: true, hidden: true }),
    setupColumn('temperature', (e) => usual(e.setup.temperature), (e) => e.setup.temperature, { numeric: true }),
    setupColumn('topP', (e) => usual(e.setup.topP), (e) => e.setup.topP, { numeric: true, hidden: true }),
    setupColumn('reasoningEffort', (e) => usual(e.setup.reasoningEffort), (e) => e.setup.reasoningEffort, { hidden: true }),
    setupColumn('maxTokens', (e) => usual(e.setup.maxTokens), (e) => e.setup.maxTokens, { numeric: true, hidden: true, help: t('hint.setupMaxTokens') }),
    setupColumn('maxToolIterations', (e) => (e.setup.maxToolIterations === null ? t('leaderboard.untold') : formatNumber(e.setup.maxToolIterations)), (e) => e.setup.maxToolIterations, { numeric: true, hidden: true }),
    setupColumn('trials', (e) => formatNumber(e.setup.trials), (e) => e.setup.trials, { numeric: true, help: t('hint.setupTrials') }),
    setupColumn('cases', (e) => formatNumber(e.cases), (e) => e.cases, { numeric: true, help: t('hint.setupCases') }),
    setupColumn('seed', (e) => (e.setup.seed === null ? t('leaderboard.untold') : String(e.setup.seed)), (e) => e.setup.seed, { numeric: true }),
    setupColumn('suiteVersions', (e) => <span className="wrap-anywhere" {...hint(`${suitesText(e.setup)}\n${t('fieldHelp.suiteVersions')}`.trim(), label('field', 'suiteVersions'))}>{countedSuites(e) || t('leaderboard.untold')}</span>),
    { key: 'runId', label: label('field', 'runId'), help: t('hint.setupRun'), render: (e) => <Link to={`/runs/${e.runId}`} {...hint(t('hint.openRun'), label('field', 'runId'))}>{t('leaderboard.openRun')}</Link> },
  ];
  const pairColumns: LocalColumn<Pair>[] = [
    { key: 'first', label: t('leaderboard.first'), help: t('hint.pairFirst'), pinned: true, sortBy: (p) => entryName(p.first), render: (p) => <strong>{entryName(p.first)}</strong> },
    { key: 'second', label: t('leaderboard.second'), help: t('hint.pairSecond'), pinned: true, sortBy: (p) => entryName(p.second), render: (p) => entryName(p.second) },
    { key: 'difference', label: label('field', 'difference'), help: t('fieldHelp.difference'), numeric: true, sortBy: (p) => p.comparison.difference, render: (p) => points(p.comparison.difference) },
    { key: 'standardError', label: label('field', 'standardError'), help: t('fieldHelp.standardError'), numeric: true, sortBy: (p) => p.comparison.standardError, render: (p) => points(p.comparison.standardError) },
    { key: 'pValue', label: label('field', 'pValue'), help: t('fieldHelp.pValue'), numeric: true, sortBy: (p) => p.comparison.pValue, render: (p) => (p.comparison.pValue < 0.001 ? t('leaderboard.below', { value: formatNumber(0.001, 3) }) : formatNumber(p.comparison.pValue, 3)) },
    { key: 'separable', label: label('field', 'separable'), help: t('fieldHelp.separable'), sortBy: (p) => (p.comparison.separable ? 1 : 0), render: (p) => <Badge tone={p.comparison.separable ? 'info' : 'neutral'} text={t(p.comparison.separable ? 'leaderboard.apart' : 'leaderboard.same')} help={t('fieldHelp.separable')} /> },
  ];
  const card = (title: string, about: string, note: string, table: ReactNode) => <section className="table-card" aria-label={title}><div className="table-title"><h2 {...hint(about, title)}>{title}</h2></div><p className="muted small">{note}</p>{table}</section>;
  const behavior = behaviorDimensions(entries);
  return (
    <>
      <PageHeader page="leaderboard">{can('tenantAdministrator') && <Link className="btn btn-primary" to="/runs/new" {...hint(t('hint.newRun'), t('nav.newRun'))}><Icon name="plus" />{t('nav.newRun')}</Link>}</PageHeader>
      <AnalyticsFilters filter={filter} selects={[
        ...sets.selects,
        { name: 'dimension', label: label('field', 'dimension'), hint: t('hint.leaderboardDimension'), any: t('leaderboard.shared'), choices: dimensions.map((d) => ({ value: d.id, label: label('dimension', d.id) })) },
        { name: 'subjectId', label: label('field', 'subjectId'), hint: t('hint.filterSubject'), choices: subjects.map((s) => ({ value: s.id, label: s.name })) },
        { name: 'model', label: label('field', 'model'), hint: t('hint.leaderboardModel'), choices: [...new Set(all.map((e) => e.model))].sort().map((m) => ({ value: m, label: m })) },
        { name: 'hardware', label: label('field', 'hardware'), hint: t('hint.leaderboardHardware'), choices: [...new Set([...all.map((e) => e.setup.hardware), hardware])].filter((h): h is string => typeof h === 'string' && h !== '').sort().map((h) => ({ value: h, label: h })) },
        ...(pools.length > 1 ? [{ name: 'pool', label: label('field', 'pool'), hint: t('fieldHelp.pool'), any: t('leaderboard.pool', { number: formatNumber(pools[0]!.pool), value: formatNumber(pools[0]!.entries.length) }), choices: pools.slice(1).map((p) => ({ value: String(p.pool), label: t('leaderboard.pool', { number: formatNumber(p.pool), value: formatNumber(p.entries.length) }) })) }] : []),
      ]} />
      {sets.elsewhere > 0 && <Notice>{t('testSets.elsewhere', { count: sets.elsewhere })}</Notice>}
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : matching.length === 0 ? <Empty title={t('analytics.none')} icon="star">{t('analytics.noneHelp')}</Empty> : (
        <>
          {data.total > all.length && <Notice tone="warning">{t('common.moreNotShown', { count: data.total - all.length })}</Notice>}
          {all.length === 1 && <Notice>{t('leaderboard.one')}</Notice>}
          <Notice>{t('leaderboard.limits')}{smallest !== null && ` ${t('leaderboard.smallest', { points: points(smallest) })}`}</Notice>
          {first.length > 1 && <Notice>{t('leaderboard.shareFirst', { names: formatList(first.map(entryName)) })}</Notice>}
          {notMeasured.length > 0 && <Notice>{t('leaderboard.poolLacks', { names: names(notMeasured) })}</Notice>}
          {ranked.length === 0 && <Notice tone="warning">{t('charts.noRank')}</Notice>}
          <div className="segmented view-switch" role="group" aria-label={t('charts.views')}>{VIEWS.map((v) => <button key={v} type="button" {...hint(t(`hint.view.${v}`), t(`charts.view.${v}`))} aria-pressed={view === v} onClick={() => filter.set('view', v === 'overview' ? '' : v)}>{t(`charts.view.${v}`)}</button>)}</div>
          {view === 'overview' && <HostsNotice profiles={profiles} />}
          {view === 'overview' && <BestTiles profiles={profiles} />}
          {view === 'overview' && ranked.length > 0 && <ScorePlot
            title={chosen ? t('leaderboard.rankingBy', { name: chosen }) : t('leaderboard.ranking')}
            help={chosen ? t('hint.rankingOf', { name: chosen }) : t('hint.leaderboard.ranking')} note={chosen ? undefined : t('leaderboard.mean', { names: names(counted) })}
            rows={ranked.slice(0, PLOTTED).map((e) => ({ key: entryKey(e), name: placed(e), entries: [{ score: e.score, low: e.low, high: e.high }], details: details(e), onPick: () => void navigate(`/runs/${(e.dimensions.find((d) => d.ranked) ?? e.dimensions[0]!).runId}`) }))}
          />}
          {profiled.error && !profiled.data ? <ErrorState error={profiled.error} onRetry={profiled.reload} /> : !profiled.data ? <Loading /> : view === 'pairs' || view === 'setup' || profiles.length === 0 ? null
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
          {view === 'overview' && card(t('leaderboard.table'), t('hint.leaderboard.table'), `${t('leaderboard.tableNote')}${entries.some((e) => e.dimensions.some((d) => !d.ranked && d.capability)) ? ` ${t('leaderboard.starred')}` : ''}`,
            <LocalTable label={t('leaderboard.table')} rows={entries} rowId={entryKey} columns={columns} tableClass="heat" defaultSort="rank" />)}
          {view === 'overview' && behavior.length > 0 && card(t('leaderboard.behavior'), t('hint.leaderboard.behavior'), t('leaderboard.behaviorNote'),
            <LocalTable label={t('leaderboard.behavior')} rows={entries.filter((e) => behavior.some((id) => scoreOf(e, id)))} rowId={entryKey} columns={[nameColumn, ...behavior.map(scoreColumn)]} tableClass="heat" />)}
          {view === 'pairs' && ranked.length > 0 && card(t('leaderboard.pairs'), t('hint.leaderboard.pairs'), t('leaderboard.pairsNote'),
            <LocalTable id="leaderboardPairs" label={t('leaderboard.pairs')} rows={pairsOf(ranked)} rowId={(p) => p.key} columns={pairColumns} />)}
          {view === 'setup' && card(t('leaderboard.setup'), t('hint.leaderboard.setup'), t('leaderboard.setupNote'),
            <LocalTable id="leaderboardSetup" label={t('leaderboard.setup')} rows={entries} rowId={entryKey} columns={setupColumns} />)}
          {others.length > 0 && <section className="panel stack-sm"><h2 {...hint(t('hint.leaderboard.unranked'), t('leaderboard.unranked'))}>{t('leaderboard.unranked')}</h2><ul className="plain small">{others.map((e) => <li key={entryKey(e)}><Link to={`/runs/${e.runId}`} {...hint(t('hint.openRun'), entryName(e))}><strong><bdi>{entryName(e)}</bdi></strong></Link><ul>{e.reasons.map((x) => <li key={x.text}>{sentenceText(x.text, e.reasons)}</li>)}</ul></li>)}</ul></section>}
          {tip}
        </>
      )}
    </>
  );
}
