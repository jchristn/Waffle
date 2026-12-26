import { useCallback, useState, type ReactNode } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { choiceFilter, columnsFor, percentFilter, searchFilter, textFilter, timeFilters, withCell, withTenant, yesNoFilter } from '../components/columns.tsx';
import DataTable from '../components/DataTable.tsx';
import Icon from '../components/Icon.tsx';
import PageHeader from '../components/PageHeader.tsx';
import UploadDialog from '../components/UploadDialog.tsx';
import type { Run, RunState } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useLiveReload } from '../hooks/useLive.ts';
import { formatCompact, formatCurrency, formatPercent } from '../i18n/formatters.ts';
import { useTenantNames } from '../hooks/useTenantField.ts';
import { useText } from '../i18n/useText.ts';
import { compareProblem, exportProblem, olderFirst } from '../utils/compareRuns.ts';
import { runTotals } from '../utils/runNumbers.ts';
import { useRunActions } from './run/runActions.tsx';
import { DoneCell, RanCell } from './run/WhatRan.tsx';

export const RUN_STATES: readonly RunState[] = ['queued', 'waitingForRunner', 'running', 'pausing', 'paused', 'cancelling', 'completed', 'incomplete', 'failed', 'cancelled'];

export default function Runs() {
  const { t } = useText();
  const { api, can } = useSession();
  const { notify } = useFeedback();
  const navigate = useNavigate();
  const [version, setVersion] = useState(0);
  const [importing, setImporting] = useState(false);
  const reload = useCallback(() => setVersion((n) => n + 1), []);
  useLiveReload(['run.created', 'run.updated', 'run.stateChanged', 'run.deleted'], reload);
  const { actions, dialogs, exportRuns, removeRuns } = useRunActions(reload);
  const admin = can('tenantAdministrator');
  const start = admin && <Link className="btn btn-primary" to="/runs/new"><Icon name="plus" />{t('nav.newRun')}</Link>;
  let columns = columnsFor<Run>('!name=name', 'state=active', 'overallScore=score', 'model', '-provider', '-subjectName', 'selection', 'completedTrials', 'errorCount', 'durationMs=duration', 'totalTokens=tokens', '-inputTokens', '-outputTokens', 'totalCostUsd=cost', '-source', '-executorName', '-configurationHash', '-labels', '-pinned', 'startedUtc=started', '-createdUtc=created');
  // The totals are what the list sorts by. The part of measurements is named, because the pages of the run show it apart.
  const withPart = (total: ReactNode, part: string | null) => (part === null ? total : <span className="with-part">{total}<br /><span className="muted small">{t('usage.ofMeasurements', { value: part })}</span></span>);
  columns = withCell(columns, 'totalTokens', (r) => { const { tokens, measuredTokens } = runTotals(r); return withPart(formatCompact(tokens), measuredTokens > 0 && measuredTokens < tokens ? formatCompact(measuredTokens) : null); }, { label: t('newRun.tokens'), numeric: true });
  columns = withCell(columns, 'totalCostUsd', (r) => { const { costUsd, measuredCostUsd } = runTotals(r); return withPart(formatCurrency(costUsd), costUsd !== null && measuredCostUsd && measuredCostUsd < costUsd ? formatCurrency(measuredCostUsd) : null); }, { numeric: true });
  columns = withCell(columns, 'overallScore', (r) => <ScoreCell run={r} />);
  columns = withCell(columns, 'selection', (r) => <RanCell run={r} />, { label: t('run.whatRan') });
  columns = withCell(columns, 'completedTrials', (r) => <DoneCell run={r} />, { label: t('run.trials'), numeric: true });
  columns = withTenant(columns, useTenantNames());
  return (
    <>
      <PageHeader page="runs">{admin && <button type="button" className="btn" onClick={() => setImporting(true)}><Icon name="upload" />{t('run.import')}</button>}{start}</PageHeader>
      <DataTable
        id="runs" version={version} defaultSort="-state" load={useCallback((q, s) => api.list('runs', q, s), [api])} rowId={(r) => r.id} rowName={(r) => r.name} onOpen={(r) => void navigate(`/runs/${r.id}`)} columns={columns}
        filters={[searchFilter(), choiceFilter('state', 'status', RUN_STATES), textFilter('model'), textFilter('provider'), choiceFilter('source', 'source', ['server', 'import', 'replay']), { ...choiceFilter('step', 'step', ['behavior', 'performance', 'packs']), label: t('run.whatRan') }, percentFilter('minOverallScore'), percentFilter('maxOverallScore'), yesNoFilter('complete'), yesNoFilter('pinned'), textFilter('labelName'), textFilter('labelValue'), textFilter('configurationHash'), ...timeFilters()]}
        actions={(r) => [{ label: t('common.view'), icon: 'eye', onSelect: () => void navigate(`/runs/${r.id}`) }, ...actions(r)]}
        bulk={[
          { label: t('run.action.compare'), icon: 'compare', problem: compareProblem, onSelect: (rows) => { const [older, newer] = olderFirst(rows); void navigate(`/compare?new=1&baselineRunId=${older?.id ?? ''}&candidateRunId=${newer?.id ?? ''}`); } },
          ...(admin ? [{ label: t('run.action.export'), icon: 'download' as const, max: 100, problem: exportProblem, onSelect: (rows: Run[], done: () => void) => exportRuns(rows, done) }, { label: t('common.delete'), icon: 'close' as const, danger: true, onSelect: (rows: Run[], done: () => void) => void removeRuns(rows, done) }] : []),
        ]}
        empty={{ title: t('resource.none', { page: t('nav.runs') }), body: t('about.runs'), action: start, icon: 'run' }}
      />
      {dialogs}
      {importing && <UploadDialog title={t('run.import')} help={t('run.importHelp')} accept=".json,application/json" maxBytes={256 * 1024 * 1024} withDescription={false} onClose={() => setImporting(false)} onSend={async (file, name, _description, tenantId) => { await api.importReport(file, name, tenantId); setImporting(false); notify('success', t('run.importStarted')); void navigate('/jobs'); }} />}
    </>
  );
}

/** Overall score with its interval. A dash means no graded trial, which is not a score of zero. */
export function ScoreCell({ run }: { run: Run }) {
  const { t } = useText();
  if (run.overallScore === null) return <span className="muted" title={t('run.noScore')}>-</span>;
  const range = run.overallLow !== null && run.overallHigh !== null ? `${formatPercent(run.overallLow)} - ${formatPercent(run.overallHigh)}` : '';
  return <span className="nowrap"><b>{formatPercent(run.overallScore)}</b> <span className="muted small ltr">{range}</span></span>;
}
