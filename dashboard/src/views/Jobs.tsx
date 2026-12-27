import { useCallback, useState } from 'react';
import { choiceFilter, columnsFor, withCell, withTenant } from '../components/columns.tsx';
import DataTable from '../components/DataTable.tsx';
import Icon from '../components/Icon.tsx';
import PageHeader from '../components/PageHeader.tsx';
import RecordInspector from '../components/RecordInspector.tsx';
import type { Job } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { downloadExport } from '../hooks/useExports.tsx';
import { useLiveReload } from '../hooks/useLive.ts';
import { useTenantNames } from '../hooks/useTenantField.ts';
import { formatNumber, formatOf } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';

export default function Jobs() {
  const { t, label } = useText();
  const { api, can } = useSession();
  const { notifyError } = useFeedback();
  const [view, setView] = useState<Job | null>(null);
  const tenantNames = useTenantNames();
  const [version, setVersion] = useState(0);
  const reload = () => setVersion((n) => n + 1);
  useLiveReload(['job.updated'], reload);
  const act = async (work: () => Promise<unknown>) => { try { await work(); reload(); } catch (e) { notifyError(e); } };
  const admin = can('tenantAdministrator');
  const download = (j: Job) => act(() => downloadExport(api, j));
  // The file is the reason to be here, so it is one press away and not in the menu of the row.
  const file = (j: Job) => (admin && j.kind === 'export' && j.state === 'completed' ? <button type="button" className="btn btn-small" data-hint={t('hint.jobDownload')} aria-label={`${t('common.download')}: ${j.fileName ?? j.id}`} onClick={() => void download(j)}><Icon name="download" size={13} /><span className="wrap-anywhere">{j.fileName ?? t('common.download')}</span></button> : <span className="clip" data-hint={j.fileName ?? undefined}><bdi>{j.fileName ?? '-'}</bdi></span>);
  return (
    <>
      <PageHeader page="jobs" />
      <DataTable
        id="jobs" version={version} defaultSort="-createdUtc" load={useCallback((q, s) => api.list('jobs', q, s), [api])} rowId={(j) => j.id} rowName={(j) => label('kind', j.kind)} onOpen={setView}
        columns={withTenant(withCell(withCell(columnsFor<Job>('createdUtc=created', 'kind', 'state', 'progressDone', 'fileName', 'errorMessage', '-attempts', '-runId', '-startedUtc', '-completedUtc'), 'progressDone', (j) => (j.progressTotal ? formatOf(j.progressDone, j.progressTotal) : formatNumber(j.progressDone)), { label: t('job.progress'), help: t('hint.jobProgress') }), 'fileName', file), tenantNames)}
        filters={[choiceFilter('kind', 'kind', ['import', 'export']), choiceFilter('state', 'status', ['queued', 'running', 'completed', 'failed', 'cancelled'])]}
        actions={(j) => [
          { label: t('common.view'), hint: t('hint.jobView'), icon: 'eye', onSelect: () => setView(j) },
          ...(admin && j.kind === 'export' && j.state === 'completed' ? [{ label: t('common.download'), hint: t('hint.jobDownload'), icon: 'download' as const, onSelect: () => void download(j) }] : []),
          ...(admin && (j.state === 'queued' || j.state === 'running') ? [{ label: t('common.cancel'), hint: t('hint.jobCancel'), icon: 'stop' as const, onSelect: () => void act(() => api.jobAction(j.id, 'cancel')) }] : []),
          ...(admin && (j.state === 'failed' || j.state === 'cancelled') ? [{ label: t('common.retry'), hint: t('hint.jobRetry'), icon: 'refresh' as const, onSelect: () => void act(() => api.jobAction(j.id, 'retry')) }] : []),
        ]}
        empty={{ title: t('resource.none', { page: t('nav.jobs') }), body: t('about.jobs'), icon: 'clock' }}
      />
      {view && <RecordInspector kind="Job" record={view} title={label('kind', view.kind)} onClose={() => setView(null)} />}
    </>
  );
}
