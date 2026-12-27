import { useCallback } from 'react';
import { withCell, columnsFor } from '../../components/columns.tsx';
import DataTable from '../../components/DataTable.tsx';
import PageHeader from '../../components/PageHeader.tsx';
import { ErrorState, Loading } from '../../components/States.tsx';
import BarList from '../../charts/BarList.tsx';
import type { LatencyGroup } from '../../api/types.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useChoices } from '../../hooks/useChoices.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatDuration, formatNumber } from '../../i18n/formatters.ts';
import { useText } from '../../i18n/useText.ts';
import { AnalyticsFilters, useAnalyticsFilter } from './common.tsx';

export default function Latency() {
  const { t, label } = useText();
  const { api } = useSession();
  const filter = useAnalyticsFilter(30);
  const subjects = useChoices('subjects');
  const { createdAfterUtc, subjectId } = filter.query;
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.list('analytics/latency', { createdAfterUtc, subjectId, maxResults: 100 }, s), [api, createdAfterUtc, subjectId]));
  const rows = [...(data?.objects ?? [])].sort((a, b) => (b.medianMs ?? 0) - (a.medianMs ?? 0));
  const about: Record<string, string> = { source: t('hint.latencySource'), count: t('hint.latencyCount'), minimumMs: t('hint.latencyMinimum'), medianMs: t('hint.latencyMedian'), meanMs: t('hint.latencyMean'), p95Ms: t('hint.latencyP95'), maximumMs: t('hint.latencyMaximum') };
  const chart = (key: 'medianMs' | 'p95Ms') => <BarList title={t(`analytics.${key}`)} help={about[key]} note={key === 'p95Ms' ? t('analytics.p95Note') : undefined} nameHead={label('field', 'model')} valueHead={label('field', key)} format={(v) => formatDuration(v)} rows={rows.filter((g) => g[key] !== null).slice(0, 20).map((g) => ({ key: `${g.key} ${g.source}`, name: `${g.key} (${label('latencySource', g.source)})`, value: g[key]!, details: [...(['minimumMs', 'medianMs', 'meanMs', 'p95Ms', 'maximumMs'] as const).filter((k) => k !== key && g[k] !== null).map((k) => ({ name: label('field', k), value: formatDuration(g[k]) })), { name: label('field', 'count'), value: formatNumber(g.count) }] }))} />;
  return (
    <>
      <PageHeader page="performance" />
      <AnalyticsFilters filter={filter} selects={[{ name: 'subjectId', label: label('field', 'subjectId'), hint: t('hint.filterSubject'), choices: subjects.map((s) => ({ value: s.id, label: s.name })) }]} />
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : <div className="charts">{chart('medianMs')}{chart('p95Ms')}</div>}
      <DataTable
        id="latency" title={t('analytics.latency')} about={t('hint.latencyTable')} load={useCallback((q, s) => api.list('analytics/latency', { ...q, createdAfterUtc, subjectId }, s), [api, createdAfterUtc, subjectId])} rowId={(g) => `${g.key} ${g.source}`} rowName={(g) => g.key}
        columns={withCell(withCell(columnsFor<LatencyGroup>('!key', 'source', 'count', 'minimumMs', 'medianMs', 'meanMs', 'p95Ms', 'maximumMs'), 'key', (g) => g.key, { label: label('field', 'model') }), 'source', (g) => label('latencySource', g.source)).map((c) => ({ ...c, help: about[c.key] ?? c.help }))}
        empty={{ title: t('analytics.none'), body: t('analytics.noneHelp'), icon: 'gauge' }}
      />
    </>
  );
}
