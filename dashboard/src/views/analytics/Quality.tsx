import { useCallback, useMemo } from 'react';
import { useNavigate } from 'react-router-dom';
import PageHeader from '../../components/PageHeader.tsx';
import { Empty, ErrorState, Loading, Notice } from '../../components/States.tsx';
import LineChart, { type LineSeries } from '../../charts/LineChart.tsx';
import ScorePlot from '../../charts/ScorePlot.tsx';
import type { ScorePoint } from '../../api/types.ts';
import { readAll } from '../../api/waffle.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useChoices } from '../../hooks/useChoices.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatAxisTime, formatDateTime, formatPercent } from '../../i18n/formatters.ts';
import { useText } from '../../i18n/useText.ts';
import { AnalyticsFilters, useAnalyticsFilter } from './common.tsx';

const MOST = 8;

/** Models in alphabetical order, so a model keeps its color when the range changes. */
export function modelSeries(points: readonly ScorePoint[], dimension: string): LineSeries[] {
  const models = [...new Set(points.map((p) => p.model ?? '-'))].sort();
  return models.slice(0, MOST).map((m, slot) => ({ name: m, slot, points: points.filter((p) => p.dimension === dimension && (p.model ?? '-') === m).map((p) => ({ x: Date.parse(p.atUtc), y: p.score, low: p.low, high: p.high })).sort((a, b) => a.x - b.x) })).filter((s) => s.points.length > 0);
}

export default function Quality() {
  const { t, label } = useText();
  const { api } = useSession();
  const navigate = useNavigate();
  const filter = useAnalyticsFilter(90);
  const subjects = useChoices('subjects');
  const dimensions = useChoices('dimensions');
  const { createdAfterUtc, subjectId, model } = filter.query;
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => readAll((q) => api.list('analytics/scores', { ...q, createdAfterUtc, subjectId, model }, s), 10000), [api, createdAfterUtc, subjectId, model]));
  const dimension = filter.value('dimension') || 'overall';
  const points = useMemo(() => data?.objects ?? [], [data]);
  const series = useMemo(() => modelSeries(points, dimension), [points, dimension]);
  const models = [...new Set(points.map((p) => p.model ?? '-'))].sort();
  // The newest run of each model, for a comparison by dimension.
  const newest = models.slice(0, 3).map((m) => points.filter((p) => (p.model ?? '-') === m).sort((a, b) => b.atUtc.localeCompare(a.atUtc))[0]);
  const at = (x: number) => points.filter((p) => p.dimension === dimension && Date.parse(p.atUtc) === x);
  return (
    <>
      <PageHeader page="quality" />
      <AnalyticsFilters filter={filter} selects={[
        { name: 'dimension', label: label('field', 'dimension'), any: label('dimension', 'overall'), choices: dimensions.map((d) => ({ value: d.id, label: label('dimension', d.id) })) },
        { name: 'subjectId', label: label('field', 'subjectId'), choices: subjects.map((s) => ({ value: s.id, label: s.name })) },
        { name: 'model', label: label('field', 'model'), choices: [...new Set([...models, filter.value('model')])].filter((m) => m !== '' && m !== '-').map((m) => ({ value: m, label: m })) },
      ]} />
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : points.length === 0 ? <Empty title={t('analytics.none')} icon="star">{t('analytics.noneHelp')}</Empty> : (
        <>
          {data.total > data.objects.length && <Notice tone="warning">{t('common.moreNotShown', { count: data.total - data.objects.length })}</Notice>}
          {models.length > MOST && <Notice>{t('analytics.modelsCut', { count: MOST })}</Notice>}
          <LineChart title={t('analytics.scoreOverTime', { name: label('dimension', dimension) })} note={t('analytics.scoreNote')} xName={label('field', 'startedUtc')} range={[0, 1]} series={series} formatX={(x) => formatDateTime(x)} formatXAxis={(x) => formatAxisTime(x, filter.days * 86400000)} formatY={(y) => formatPercent(y, 0)} height={300} onPick={(x) => { const p = at(x)[0]; if (p) void navigate(`/runs/${p.runId}`); }} />
          <ScorePlot title={t('analytics.latest')} note={t('analytics.latestNote')} series={newest.map((p) => p?.model ?? '-')} rows={[...new Set(points.map((p) => p.dimension))].filter((d) => d !== 'overall').map((d) => ({ key: d, name: label('dimension', d), entries: newest.map((n) => points.find((p) => p.runId === n?.runId && p.dimension === d) ?? null), onPick: () => filter.set('dimension', d) }))} />
        </>
      )}
    </>
  );
}
