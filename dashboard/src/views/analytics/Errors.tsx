import { useCallback, useState } from 'react';
import { columnsFor, withCell } from '../../components/columns.tsx';
import DataTable from '../../components/DataTable.tsx';
import PageHeader from '../../components/PageHeader.tsx';
import RecordInspector from '../../components/RecordInspector.tsx';
import { ErrorState, Loading } from '../../components/States.tsx';
import BarList from '../../charts/BarList.tsx';
import type { ErrorGroup } from '../../api/types.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useChoices } from '../../hooks/useChoices.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatNumber } from '../../i18n/formatters.ts';
import { useText } from '../../i18n/useText.ts';
import { AnalyticsFilters, useAnalyticsFilter } from './common.tsx';

export default function Errors() {
  const { t, label } = useText();
  const { api } = useSession();
  const filter = useAnalyticsFilter(30);
  const subjects = useChoices('subjects');
  const dimensions = useChoices('dimensions');
  const [view, setView] = useState<ErrorGroup | null>(null);
  const { createdAfterUtc, subjectId, dimension } = filter.query;
  const load = useCallback((q: object, s: AbortSignal) => api.list('analytics/errors', { ...q, createdAfterUtc, subjectId, dimension }, s), [api, createdAfterUtc, subjectId, dimension]);
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => load({ maxResults: 1000 }, s), [load]));
  const classes = [...new Set((data?.objects ?? []).map((g) => g.errorClass))].map((c) => ({ key: c, count: data!.objects.filter((g) => g.errorClass === c).reduce((n, g) => n + g.count, 0), models: data!.objects.filter((g) => g.errorClass === c) })).sort((a, b) => b.count - a.count);
  const about: Record<string, string> = { count: t('hint.errorsCount'), runs: t('hint.errorsRuns'), lastUtc: t('hint.errorsLast'), example: t('hint.errorsExample') };
  return (
    <>
      <PageHeader page="errors" />
      <AnalyticsFilters filter={filter} selects={[
        { name: 'subjectId', label: label('field', 'subjectId'), hint: t('hint.filterSubject'), choices: subjects.map((s) => ({ value: s.id, label: s.name })) },
        { name: 'dimension', label: label('field', 'dimension'), hint: t('hint.filterDimension'), choices: dimensions.map((d) => ({ value: d.id, label: label('dimension', d.id) })) },
      ]} />
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : <BarList title={t('home.errors')} help={t('hint.errorsChart')} nameHead={label('field', 'errorClass')} valueHead={label('field', 'trials')} format={(v) => formatNumber(v)} rows={classes.slice(0, 20).map((c) => ({ key: c.key, name: label('errorClass', c.key), value: c.count, details: c.models.slice(0, 5).map((g) => ({ name: g.model ?? label('field', 'model'), value: formatNumber(g.count) })), hint: c.models[0]?.example ?? undefined }))} />}
      <DataTable
        id="errors" title={t('analytics.errorGroups')} about={t('hint.errorsTable')} load={load} rowId={(g) => `${g.errorClass} ${g.model ?? ''}`} rowName={(g) => g.errorClass} onOpen={setView}
        columns={withCell(columnsFor<ErrorGroup>('!errorClass', 'model', 'count', 'runs', 'lastUtc', 'example'), 'errorClass', (g) => label('errorClass', g.errorClass)).map((c) => ({ ...c, help: about[c.key] ?? c.help }))}
        empty={{ title: t('home.noFailures'), icon: 'check' }}
      />
      {view && <RecordInspector kind="ErrorGroup" record={view} title={label('errorClass', view.errorClass)} onClose={() => setView(null)} />}
    </>
  );
}
