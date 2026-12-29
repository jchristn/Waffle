import { useCallback, useMemo } from 'react';
import { useNavigate } from 'react-router-dom';
import PageHeader from '../../components/PageHeader.tsx';
import { Empty, ErrorState, Loading, Notice } from '../../components/States.tsx';
import { selectionText } from '../../components/FieldValue.tsx';
import LineChart from '../../charts/LineChart.tsx';
import ScorePlot from '../../charts/ScorePlot.tsx';
import { readAll } from '../../api/waffle.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useChoices } from '../../hooks/useChoices.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatAxisTime, formatDateTime, formatList, formatNumber, formatPercent } from '../../i18n/formatters.ts';
import { useText, type Translate } from '../../i18n/useText.ts';
import { AnalyticsFilters, useAnalyticsFilter } from './common.tsx';
import { useTestSets } from './testSets.ts';
import { groupDetails, MOST, modelSeries, newestRuns, scoreGroups, type ScoreGroup } from './scores.ts';

const NAMED = 3;
const modelOf = (p: { model: string | null }): string => p.model ?? '-';

/** What the runs of a group were asked to measure. Long selections are shortened, and equal names get what tells their groups apart. */
function groupNames(groups: readonly ScoreGroup[], t: Translate): string[] {
  const names = groups.map((g) => {
    const parts = g.selection.map(selectionText);
    return parts.length === 0 ? t('analytics.unknownSelection') : `${formatList(parts.slice(0, NAMED))}${parts.length > NAMED ? ` +${formatNumber(parts.length - NAMED)}` : ''}`;
  });
  return groupDetails(groups, names).map((d, i) => {
    const count = groups[i]!.points.length;
    const name = [
      names[i]!, ...(d?.withoutJudge ? [t('analytics.withoutJudge')] : []), ...(d?.unfinished ? [t('analytics.unfinished')] : []),
      ...(d && d.behaviors !== null ? [t('analytics.behaviors', { value: formatNumber(d.behaviors) })] : []), ...(d?.newestUtc ? [t('analytics.newest', { date: formatDateTime(d.newestUtc) })] : []),
    ].join(' \u00b7 ');
    return t('analytics.group', { name, count, value: formatNumber(count) });
  });
}

export default function Quality() {
  const { t, label } = useText();
  const { api } = useSession();
  const navigate = useNavigate();
  const filter = useAnalyticsFilter(90);
  const sets = useTestSets(filter), { tests } = sets;
  const subjects = useChoices('subjects');
  const dimensions = useChoices('dimensions');
  const { createdAfterUtc, subjectId, model } = filter.query;
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => readAll((q) => api.list('analytics/scores', { ...q, createdAfterUtc, subjectId, model, tests }, s), 10000), [api, createdAfterUtc, subjectId, model, tests]));
  const dimension = filter.value('dimension') || 'overall';
  const points = useMemo(() => data?.objects ?? [], [data]);
  const groups = useMemo(() => scoreGroups(points, dimension), [points, dimension]);
  const group = groups.find((g) => g.hash === filter.value('group')) ?? groups[0];
  const series = useMemo(() => modelSeries(group?.points ?? [], points, (p) => [{ name: label('field', 'runId'), value: p.runName }, { name: label('field', 'cases'), value: formatNumber(p.cases) }]), [group, points, label]);
  const names = groupNames(groups, t);
  const others = groups.reduce((n, g) => n + (g === group ? 0 : g.points.length), 0);
  const models = [...new Set(points.map((p) => p.model ?? '-'))].sort();
  const inGroup = new Set((group?.points ?? []).map((p) => modelOf(p)));
  const newest = newestRuns(points, 3, new Set(group?.points.map((p) => p.runId)));
  const times = series.flatMap((s) => s.points.map((p) => p.x));
  const span = times.length > 1 ? Math.max(...times) - Math.min(...times) : filter.days * 86400000;
  const at = (x: number) => (group?.points ?? []).filter((p) => Date.parse(p.atUtc) === x);
  return (
    <>
      <PageHeader page="quality" />
      <AnalyticsFilters filter={filter} selects={[
        ...sets.selects,
        { name: 'dimension', label: label('field', 'dimension'), hint: t('hint.qualityDimension'), any: label('dimension', 'overall'), choices: dimensions.map((d) => ({ value: d.id, label: label('dimension', d.id) })) },
        { name: 'subjectId', label: label('field', 'subjectId'), hint: t('hint.filterSubject'), choices: subjects.map((s) => ({ value: s.id, label: s.name })) },
        { name: 'model', label: label('field', 'model'), hint: t('hint.filterModel'), choices: [...new Set([...models, filter.value('model')])].filter((m) => m !== '' && m !== '-').map((m) => ({ value: m, label: m })) },
        ...(groups.length > 1 ? [{ name: 'group', label: label('field', 'selection'), hint: t('hint.qualityGroup'), any: names[0], value: group === groups[0] ? '' : group!.hash, choices: groups.slice(1).map((g, i) => ({ value: g.hash, label: names[i + 1]! })) }] : []),
      ]} />
      {sets.elsewhere > 0 && <Notice>{t('testSets.elsewhere', { count: sets.elsewhere })}</Notice>}
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : points.length === 0 ? <Empty title={t('analytics.none')} icon="star">{t('analytics.noneHelp')}</Empty> : (
        <>
          {data.total > data.objects.length && <Notice tone="warning">{t('common.moreNotShown', { count: data.total - data.objects.length })}</Notice>}
          {others > 0 && <Notice>{t('analytics.otherRuns', { count: others, value: formatNumber(others) })}</Notice>}
          {inGroup.size > MOST && <Notice>{t('analytics.modelsCut', { count: MOST })}</Notice>}
          <LineChart title={t('analytics.scoreOverTime', { name: label('dimension', dimension) })} help={t('hint.scoreOverTime')} note={t('analytics.scoreNote')} xName={label('field', 'startedUtc')} range={[0, 1]} series={series} formatX={(x) => formatDateTime(x)} formatXAxis={(x) => formatAxisTime(x, span)} formatY={(y) => formatPercent(y, 0)} formatFull={(y) => formatPercent(y)} height={300} onPick={(x) => { const p = at(x)[0]; if (p) void navigate(`/runs/${p.runId}`); }} />
          <ScorePlot title={t('analytics.latest')} help={t('hint.latestScores')} note={t('analytics.latestNote')} series={newest.map(modelOf)} slots={newest.map((p) => series.find((l) => l.name === modelOf(p))?.slot ?? 0)} rows={[...new Set(points.map((p) => p.dimension))].filter((d) => d !== 'overall').map((d) => ({ key: d, name: label('dimension', d), entries: newest.map((n) => points.find((p) => p.runId === n.runId && p.dimension === d) ?? null), onPick: () => filter.set('dimension', d) })).filter((r) => r.entries.some((e) => e !== null))} />
        </>
      )}
    </>
  );
}
