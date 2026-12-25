import { useCallback } from 'react';
import PageHeader from '../../components/PageHeader.tsx';
import { ErrorState, Loading } from '../../components/States.tsx';
import Tile from '../../components/Tile.tsx';
import BarList from '../../charts/BarList.tsx';
import ColumnChart from '../../charts/ColumnChart.tsx';
import type { UsageGroup } from '../../api/types.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useChoices } from '../../hooks/useChoices.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatCompact, formatCurrency, formatDate, formatNumber } from '../../i18n/formatters.ts';
import { useText } from '../../i18n/useText.ts';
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
  const priced = data?.model.some((g) => g.costUsd !== null) ?? false;
  // Long ranges are drawn by week. Days would be thinner than a pixel.
  const step = filter.days > 100 ? 7 : 1;
  const byDay = new Map(data?.day.map((g) => [g.key.slice(0, 10), g]));
  const slots = Array.from({ length: Math.ceil(filter.days / step) }, (_, i) => Array.from({ length: step }, (__, k) => new Date(filter.from + (i * step + k) * 86400000).toISOString().slice(0, 10)));
  const column = (values: (g: UsageGroup) => number[], parts: number) => slots.map((days) => {
    const total = Array.from({ length: parts }, () => 0);
    for (const d of days) { const g = byDay.get(d); if (g) values(g).forEach((v, k) => { total[k] = total[k]! + v; }); }
    return { key: days[0]!, label: step === 1 ? formatDate(`${days[0]!}T12:00:00Z`) : `${formatDate(`${days[0]!}T12:00:00Z`)} - ${formatDate(`${days.at(-1)!}T12:00:00Z`)}`, axis: days[0]!.slice(5), values: total };
  });
  return (
    <>
      <PageHeader page="usage" />
      <AnalyticsFilters filter={filter} selects={[{ name: 'subjectId', label: label('field', 'subjectId'), choices: subjects.map((s) => ({ value: s.id, label: s.name })) }]} />
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : (
        <>
          <div className="tiles">
            <Tile label={t('nav.runs')} value={formatNumber(sum((g) => g.runs))} to="/runs" />
            <Tile label={label('field', 'requests')} value={formatCompact(sum((g) => g.requests))} />
            <Tile label={label('field', 'inputTokens')} value={formatCompact(sum((g) => g.inputTokens))} />
            <Tile label={label('field', 'outputTokens')} value={formatCompact(sum((g) => g.outputTokens))} />
            <Tile label={label('field', 'estimatedCostUsd')} value={priced ? formatCurrency(sum((g) => g.costUsd ?? 0)) : '-'} note={t(priced ? 'usage.pricedOnly' : 'newRun.noPrices')} />
          </div>
          <ColumnChart title={t('usage.tokens')} xName={t('chart.day')} format={(v) => formatCompact(v)} parts={[{ name: label('field', 'inputTokens'), color: 'var(--series-1)' }, { name: label('field', 'outputTokens'), color: 'var(--series-2)' }]} data={column((g) => [g.inputTokens, g.outputTokens], 2)} />
          <div className="grid-2">
            <ColumnChart title={label('field', 'estimatedCostUsd')} xName={t('chart.day')} format={(v) => formatCurrency(v)} parts={[{ name: label('field', 'estimatedCostUsd'), color: 'var(--series-1)' }]} data={column((g) => [g.costUsd ?? 0], 1)} />
            <BarList title={t('usage.byModel')} nameHead={label('field', 'model')} valueHead={t('newRun.tokens')} format={(v) => formatCompact(v)} rows={[...data.model].sort((a, b) => b.inputTokens + b.outputTokens - a.inputTokens - a.outputTokens).slice(0, 20).map((g) => ({ key: g.key, name: g.key, value: g.inputTokens + g.outputTokens, detail: t('usage.detail', { requests: formatNumber(g.requests), cost: formatCurrency(g.costUsd) }) }))} />
          </div>
        </>
      )}
    </>
  );
}
