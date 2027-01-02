import { useCallback, useState, type ReactNode } from 'react';
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router-dom';
import { choiceFilter, columnsFor, options, percentFilter, searchFilter, textFilter, timeFilters, withCell, withTenant, yesNoFilter } from '../components/columns.tsx';
import Badge from '../components/Badge.tsx';
import DataTable from '../components/DataTable.tsx';
import Icon from '../components/Icon.tsx';
import PageHeader from '../components/PageHeader.tsx';
import UploadDialog from '../components/UploadDialog.tsx';
import type { Query } from '../api/query.ts';
import type { Run, RunProgress, RunState } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useLive, useLiveReload } from '../hooks/useLive.ts';
import { formatCompactCount, formatCurrency, formatDateTime, formatOf, formatPercent } from '../i18n/formatters.ts';
import { useTenantNames } from '../hooks/useTenantField.ts';
import { hint } from '../i18n/hints.ts';
import { labelFor, useText } from '../i18n/useText.ts';
import { usePartNotes } from '../components/RunNotes.tsx';
import { compareProblem, exportProblem, olderFirst } from '../utils/compareRuns.ts';
import { runTotals } from '../utils/runNumbers.ts';
import { noScoreKey, onlyPacks } from '../utils/runResult.ts';
import { costHint, countHint, ratioHint } from './run/exact.ts';
import { counted } from './run/progress.ts';
import { isActive, useRunActions } from './run/runActions.tsx';
import { DoneCell, RanCell } from './run/WhatRan.tsx';

export const RUN_STATES: readonly RunState[] = ['queued', 'waitingForRunner', 'running', 'pausing', 'paused', 'cancelling', 'completed', 'incomplete', 'failed', 'cancelled'];
/** Several states at once. The server takes them as `stateGroup`, the filter for the state offers them above the single ones. */
const STATE_GROUPS: readonly string[] = ['open', 'unsuccessful'];

/** The question for the server: a choice that stands for several states has a name of its own there. */
export function runQuery({ state, ...rest }: Query): Query {
  return state === undefined ? rest : typeof state === 'string' && STATE_GROUPS.includes(state) ? { ...rest, stateGroup: state } : { ...rest, state };
}

/** The list of runs. A link may name a group of states as the server does, and it then stands in the filter for the state. */
export default function Runs() {
  const [params] = useSearchParams();
  const group = params.get('stateGroup');
  if (group === null) return <RunList />;
  const next = new URLSearchParams(params);
  next.delete('stateGroup');
  if (group !== '') next.set('state', group);
  return <Navigate to={{ search: next.toString() }} replace />;
}

/** The limits of time in the address, each with a button that takes it away. On a phone the filters are closed. */
function TimeLimits() {
  const { t } = useText();
  const [params, setParams] = useSearchParams();
  const limits = ([['createdAfterUtc', 'table.after'], ['createdBeforeUtc', 'table.before']] as const).flatMap(([name, key]) => { const value = params.get(name); return value && !Number.isNaN(Date.parse(value)) ? [{ name, text: `${t(key)}: ${formatDateTime(value)}` }] : []; });
  const clear = (name: string) => setParams((old) => { const next = new URLSearchParams(old); next.delete(name); next.delete('page'); return next; }, { replace: true });
  return limits.length === 0 ? null : <div className="row" data-testid="time-limits">{limits.map((x) => <button key={x.name} type="button" className="btn btn-small" {...hint(t('hint.clearTimeLimit'), x.text)} onClick={() => clear(x.name)}><Icon name="close" size={13} /><span className="sr-only">{t('table.clearFilters')}: </span>{x.text}</button>)}</div>;
}

function RunList() {
  const { t } = useText();
  const { api, can } = useSession();
  const { notify } = useFeedback();
  const navigate = useNavigate();
  const [version, setVersion] = useState(0);
  const [importing, setImporting] = useState(false);
  const reload = useCallback(() => setVersion((n) => n + 1), []);
  useLiveReload(['run.created', 'run.updated', 'run.stateChanged', 'run.deleted'], reload);
  // An active run reports how far it is about twice a second, and its record follows less often.
  const [progress, setProgress] = useState<ReadonlyMap<string, RunProgress>>(new Map());
  useLive((events) => { const mine = events.filter((e) => e.type === 'run.progress' && e.runId); if (mine.length > 0) setProgress((old) => new Map([...old, ...mine.map((e) => [e.runId!, e.data as unknown as RunProgress] as const)])); });
  const { actions, dialogs, exportRuns, removeRuns } = useRunActions(reload);
  const admin = can('tenantAdministrator');
  const notes = usePartNotes();
  const start = admin && <Link className="btn btn-primary" to="/runs/new" data-hint={t('hint.newRun')}><Icon name="plus" />{t('nav.newRun')}</Link>;
  // The table fits a window of 1280 pixels, also with the tenants. Everything else is on the page of the run and in the menu for columns.
  let columns = columnsFor<Run>('!name=name', 'state=active', 'overallScore=score', 'model', '-hardware', '-provider', '-subjectName', '-selection', '-completedTrials', '-errorCount', 'durationMs=duration', '-tokensPerSecond', '-totalTokens=tokens', '-inputTokens', '-outputTokens', '-totalCostUsd=cost', '-source', '-executorName', '-configurationHash', '-labels', '-pinned', 'startedUtc=started', '-createdUtc=created');
  // The totals are what the list sorts by. Their parts are named, because the pages of the run show them apart.
  const withPart = (total: ReactNode, part: string) => (part === '' ? total : <span className="with-part">{total}<br /><span className="muted small">{part}</span></span>);
  columns = withCell(columns, 'totalTokens', (r) => { const total = runTotals(r); return withPart(<span {...hint(countHint(total.tokens, 'tokens', t('hint.totalTokens')), t('newRun.tokens'))}>{formatCompactCount(total.tokens, 'tokens')}</span>, total.parts.length > 1 ? notes.tokens(total) : ''); }, { label: t('newRun.tokens'), help: t('hint.totalTokens'), numeric: true });
  columns = withCell(columns, 'totalCostUsd', (r) => { const total = runTotals(r); return withPart(<span {...hint(costHint(total.costUsd, t('hint.totalCost')), labelFor('field', 'totalCostUsd'))}>{formatCurrency(total.costUsd)}</span>, total.parts.length > 1 ? notes.cost(total) : ''); }, { help: t('hint.totalCost'), numeric: true });
  columns = withCell(columns, 'overallScore', (r) => <ScoreCell run={r} stacked />);
  columns = withCell(columns, 'state', (r) => <StateCell run={r} progress={progress.get(r.id) ?? r.progress} />);
  columns = withCell(columns, 'selection', (r) => <RanCell run={r} />, { label: t('run.whatRan'), help: t('hint.whatRan') });
  columns = withCell(columns, 'completedTrials', (r) => <DoneCell run={r} />, { label: t('run.trials'), help: t('hint.doneOfPlanned'), numeric: true });
  columns = withTenant(columns, useTenantNames());
  return (
    <>
      <PageHeader page="runs">{admin && <button type="button" className="btn" data-hint={t('hint.importReport')} onClick={() => setImporting(true)}><Icon name="upload" />{t('run.import')}</button>}{start}</PageHeader>
      <TimeLimits />
      <DataTable
        id="runs" version={version} defaultSort="-state" load={useCallback((q, s) => api.list('runs', runQuery(q), s), [api])} rowId={(r) => r.id} rowName={(r) => r.name} onOpen={(r) => void navigate(`/runs/${r.id}`)} columns={columns}
        filters={[searchFilter(), { ...choiceFilter('state', 'status', RUN_STATES), help: t('hint.stateFilter'), choices: [...STATE_GROUPS.map((x) => ({ value: x, label: labelFor('stateGroup', x) })), ...options('status', RUN_STATES)] }, textFilter('model'), textFilter('provider'), textFilter('hardware'), choiceFilter('source', 'source', ['server', 'import', 'replay']), { ...choiceFilter('step', 'step', ['behavior', 'performance', 'packs']), label: t('run.whatRan'), help: t('hint.runStepFilter') }, { ...percentFilter('minOverallScore'), help: t('hint.minScore') }, { ...percentFilter('maxOverallScore'), help: t('hint.maxScore') }, yesNoFilter('complete'), yesNoFilter('pinned'), { ...textFilter('labelName'), help: t('hint.labelName') }, { ...textFilter('labelValue'), help: t('hint.labelValue') }, textFilter('configurationHash'), ...timeFilters()]}
        actions={(r) => [{ label: t('common.view'), hint: t('hint.openRun'), icon: 'eye', onSelect: () => void navigate(`/runs/${r.id}`) }, ...actions(r)]}
        bulk={[
          { label: t('run.action.compare'), hint: t('hint.compareRuns'), icon: 'compare', problem: compareProblem, onSelect: (rows) => { const [older, newer] = olderFirst(rows); void navigate(`/compare?new=1&baselineRunId=${older?.id ?? ''}&candidateRunId=${newer?.id ?? ''}`); } },
          ...(admin ? [{ label: t('run.action.export'), hint: t('hint.exportRuns'), icon: 'download' as const, max: 100, problem: exportProblem, onSelect: (rows: Run[], done: () => void) => exportRuns(rows, done) }, { label: t('common.delete'), hint: t('hint.deleteRuns'), icon: 'close' as const, danger: true, onSelect: (rows: Run[], done: () => void) => void removeRuns(rows, done) }] : []),
        ]}
        empty={{ title: t('resource.none', { page: t('nav.runs') }), body: t('about.runs'), action: start, icon: 'run' }}
      />
      {dialogs}
      {importing && <UploadDialog title={t('run.import')} help={t('run.importHelp')} accept=".json,application/json" maxBytes={256 * 1024 * 1024} withDescription={false} onClose={() => setImporting(false)} onSend={async (file, name, _description, tenantId) => { await api.importReport(file, name, tenantId); setImporting(false); notify('success', t('run.importStarted')); void navigate('/jobs'); }} />}
    </>
  );
}

/** State of a run, and below it how much of an active one is done. */
function StateCell({ run, progress }: { run: Run; progress: RunProgress | null }) {
  const { t } = useText();
  if (!isActive(run)) return <Badge status={run.state} />;
  const { step, done, total } = counted(progress ?? { phase: onlyPacks(run) ? 'packs' : 'running', totalTrials: run.trialCount, completedTrials: run.completedTrials, measurements: 0, totalMeasurements: 0, packTrials: run.packTrials, completedPackTrials: run.completedPackTrials });
  return <span className="with-part"><Badge status={run.state} />{total > 0 && <><br /><span className="muted small num nowrap" {...hint(t(`hint.progress.${step}`), t('run.progress'))}>{formatOf(done, total)}</span></>}</span>;
}

/** Overall score with its interval. A dash means no graded trial, which is not a score of zero. */
export function ScoreCell({ run, stacked = false }: { run: Run; /** The interval below the score, where width is short. */ stacked?: boolean }) {
  const { t } = useText();
  if (run.overallScore === null) return <span className="muted" data-hint={t(noScoreKey(run))}>-</span>;
  const range = run.overallLow !== null && run.overallHigh !== null ? `${formatPercent(run.overallLow)} - ${formatPercent(run.overallHigh)}` : '';
  return <span className="nowrap" {...hint(ratioHint(run.overallScore, [t('hint.overallScore'), ...(range === '' ? [] : [t('hint.overallInterval')])].join('\n')), t('run.overall'))}><b>{formatPercent(run.overallScore)}</b>{stacked ? <br /> : ' '}<span className="muted small ltr">{range}</span></span>;
}
