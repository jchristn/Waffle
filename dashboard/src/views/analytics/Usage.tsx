import { useCallback } from 'react';
import PageHeader from '../../components/PageHeader.tsx';
import { ErrorState, Loading } from '../../components/States.tsx';
import CostTile, { useCostNote, useSumNote, useTokenColumns } from '../../components/CostTile.tsx';
import Tile from '../../components/Tile.tsx';
import BarList from '../../charts/BarList.tsx';
import ColumnChart from '../../charts/ColumnChart.tsx';
import type { UsageGroup } from '../../api/types.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useChoices } from '../../hooks/useChoices.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatCompact, formatCompactCount, formatCount, formatCurrency, formatDate, formatNumber } from '../../i18n/formatters.ts';
import { useText } from '../../i18n/useText.ts';
import { totalCost } from '../../utils/cost.ts';
import { partCost } from '../../utils/runNumbers.ts';
import { AnalyticsFilters, useAnalyticsFilter } from './common.tsx';

export default function Usage() {
  const { t, label } = useText();
  const { api } = useSession();
  const filter = useAnalyticsFilter(30);
  const subjects = useChoices('subjects');
  const { createdAfterUtc, subjectId } = filter.query;
  const { data, error, reload } = useRemote(useCallback(async (s: AbortSignal) => {
    const [day, model] = await Promise.all((['day', 'model'] as const).map((groupBy) => api.list('analytics/usage', { createdAfterUtc, subjectId, groupBy, maxResults: 1000 }, s)));
    return { day: day!.objects, model: model!.objects };
  }, [api, createdAfterUtc, subjectId]));
  const sum = (pick: (g: UsageGroup) => number) => data?.model.reduce((n, g) => n + pick(g), 0) ?? null;
  const costNote = useCostNote();
  const tokens = useTokenColumns(data?.model ?? []);
  const sumNote = useSumNote();
  const tile = (name: string, unit: 'tokens' | 'requests', help: string, all: (g: UsageGroup) => number, measured: (g: UsageGroup) => number, judged: (g: UsageGroup) => number) => {
    const parts = (format: (n: number) => string) => sumNote(sum(measured), sum(judged), format, sum(judged) ? sum((g) => all(g) - judged(g)) : null);
    return <Tile label={name} hint={[formatCount(sum(all), unit), parts((n) => formatCount(n, unit)), help].filter((x) => x !== '').join('\n')} value={unit === 'tokens' ? formatCompactCount(sum(all), unit) : formatCompact(sum(all))} note={parts((n) => formatCompactCount(n, unit)) || undefined} />;
  };
  // The cost of a day in its parts. Without prices there is none to divide.
  const costNames = ([['measurementCostUsd', t('newRun.measurements'), 'var(--series-3)'], ['judgeCostUsd', t('purpose.judge'), 'var(--series-4)']] as const).filter(([part]) => (partCost(data?.model ?? [], part) ?? 0) > 0);
  const costs = (groups: readonly UsageGroup[]) => { const all = totalCost(groups).value; const parts = costNames.map(([part]) => partCost(groups, part)); return [all === null ? null : Math.max(0, all - parts.reduce<number>((n, x) => n + (x ?? 0), 0)), ...parts]; };
  // Long ranges are drawn by week. Days would be thinner than a pixel.
  const step = filter.days > 100 ? 7 : 1;
  const byDay = new Map(data?.day.map((g) => [g.key.slice(0, 10), g]));
  const slots = Array.from({ length: Math.ceil(filter.days / step) }, (_, i) => Array.from({ length: step }, (__, k) => new Date(filter.from + (i * step + k) * 86400000).toISOString().slice(0, 10)));
  const column = (values: (groups: readonly UsageGroup[]) => (number | null)[]) => slots.map((days) => ({ key: days[0]!, label: step === 1 ? formatDate(`${days[0]!}T12:00:00Z`) : `${formatDate(`${days[0]!}T12:00:00Z`)} - ${formatDate(`${days.at(-1)!}T12:00:00Z`)}`, axis: days[0]!.slice(5), values: values(days.flatMap((d) => byDay.get(d) ?? [])) }));
  return (
    <>
      <PageHeader page="usage" />
      <AnalyticsFilters filter={filter} selects={[{ name: 'subjectId', label: label('field', 'subjectId'), hint: t('hint.filterSubject'), choices: subjects.map((s) => ({ value: s.id, label: s.name })) }]} />
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : (
        <>
          <div className="tiles">
            <Tile label={t('nav.runs')} hint={t('hint.usageRuns')} value={formatNumber(sum((g) => g.runs))} to="/runs" />
            {tile(label('field', 'requests'), 'requests', t('hint.usageRequests'), (g) => g.requests, (g) => g.measurementRequests, (g) => g.judgeRequests)}
            {tile(label('field', 'inputTokens'), 'tokens', t('hint.usageInput'), (g) => g.inputTokens, (g) => g.measurementInputTokens, (g) => g.judgeInputTokens)}
            {tile(label('field', 'outputTokens'), 'tokens', t('hint.usageOutput'), (g) => g.outputTokens, (g) => g.measurementOutputTokens, (g) => g.judgeOutputTokens)}
            <CostTile label={label('field', 'estimatedCostUsd')} groups={data.model} />
          </div>
          <ColumnChart title={t('usage.tokens')} help={t('hint.usage.tokens')} note={t('usage.dayNote')} xName={t('chart.day')} format={(v) => formatCompact(v)} formatFull={(v) => formatCount(v, 'tokens')} parts={tokens.parts} data={column(tokens.values)} />
          <div className="charts">
            <ColumnChart title={label('field', 'estimatedCostUsd')} help={t('hint.usageCost')} note={`${t('usage.dayNote')} ${t('usage.costNote', { note: costNote(data.day) })}`} xName={t('chart.day')} format={(v) => formatCurrency(v)} parts={[{ name: costNames.length > 0 ? t('purpose.subject') : label('field', 'estimatedCostUsd'), color: 'var(--series-1)' }, ...costNames.map(([, name, color]) => ({ name, color }))]} data={column(costs)} />
            <BarList title={t('usage.byModel')} help={t('hint.usage.byModel')} nameHead={label('field', 'model')} valueHead={t('newRun.tokens')} format={(v) => formatCompactCount(v, 'tokens')} formatFull={(v) => formatCount(v, 'tokens')} rows={[...data.model].sort((a, b) => b.inputTokens + b.outputTokens - a.inputTokens - a.outputTokens).slice(0, 20).map((g) => ({ key: g.key, name: g.key, value: g.inputTokens + g.outputTokens, details: [{ name: label('field', 'inputTokens'), value: formatCount(g.inputTokens, 'tokens') }, { name: label('field', 'outputTokens'), value: formatCount(g.outputTokens, 'tokens') }, { name: label('field', 'requests'), value: formatNumber(g.requests) }, { name: label('field', 'costUsd'), value: formatCurrency(g.costUsd) }], hint: costNote([g]) }))} />
          </div>
        </>
      )}
    </>
  );
}
