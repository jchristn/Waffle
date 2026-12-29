import { useCallback, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import ActionMenu from '../../components/ActionMenu.tsx';
import Badge, { Tag } from '../../components/Badge.tsx';
import { CopyableId } from '../../components/CopyButton.tsx';
import ForeignTenant from '../../components/ForeignTenant.tsx';
import Icon from '../../components/Icon.tsx';
import PageHeader from '../../components/PageHeader.tsx';
import { Empty, ErrorState, Loading, Notice } from '../../components/States.tsx';
import TabLinks from '../../components/TabLinks.tsx';
import type { Run } from '../../api/types.ts';
import ChangedTests from './ChangedTests.tsx';
import { useSession } from '../../context/SessionContext.tsx';
import { useLive } from '../../hooks/useLive.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatDateTime, formatTimestamp } from '../../i18n/formatters.ts';
import { fieldHelp, hint } from '../../i18n/hints.ts';
import { labelFor, useText } from '../../i18n/useText.ts';
import { sentenceText } from '../../utils/messages.ts';
import RunAnnouncer from './RunAnnouncer.tsx';
import { onlyMeasured } from '../../utils/runNumbers.ts';
import { noScoreKey } from '../../utils/runResult.ts';
import ExplainScore from './ExplainScore.tsx';
import { isActive, resumeText, useRunActions } from './runActions.tsx';
import { Cases, Configuration, Environment, JudgeTab, Overview, Performance, Raw, Requests, Tasks, Tools, UsageTab } from './RunTabs.tsx';
import { Live, Timeline } from './RunLive.tsx';

export const RUN_TABS = ['overview', 'live', 'cases', 'timeline', 'requests', 'tools', 'performance', 'tasks', 'judge', 'usage', 'configuration', 'environment', 'raw'] as const;
export type RunTab = (typeof RUN_TABS)[number];

/** Why a run stopped or failed, from its stable code. */
function errorOf(run: Run): string {
  return run.errorCode ? labelFor('error', run.errorCode) : (run.errorMessage ?? '');
}

export default function RunPage() {
  const { id = '', tab } = useParams();
  const { t, label } = useText();
  const { api, can, epoch } = useSession();
  const admin = can('tenantAdministrator');
  const navigate = useNavigate();
  const [explain, setExplain] = useState(false);
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => { void epoch; return api.get('runs', id, s); }, [api, id, epoch]));
  const [fresh, setFresh] = useState<Run | null>(null);
  useLive((events) => {
    // Run events carry the whole record, so the page needs no extra request.
    const last = events.filter((e) => e.runId === id && (e.type === 'run.updated' || e.type === 'run.stateChanged')).at(-1);
    // Whether the run can continue depends on more than the record, so it is asked again when the state or a runner changes.
    if (last?.type === 'run.stateChanged' || (data?.resume && events.some((e) => e.type === 'runner.updated'))) reload();
    if (last && typeof last.data.id === 'string' && typeof last.data.state === 'string') setFresh(last.data as unknown as Run);
  });
  const { actions, dialogs } = useRunActions(reload, () => void navigate('/runs'));
  if (error && !data) return error.status === 404 ? <Empty title={t('run.notFound')} icon="search" action={<Link className="btn" to="/runs" data-hint={t('hint.allRuns')}>{t('nav.runs')}</Link>} /> : <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  const run = fresh && fresh.id === data.id && Date.parse(fresh.updatedUtc) > Date.parse(data.updatedUtc) ? fresh : data;
  // A run that only measured has its results on the performance tab, so it opens there.
  const first: RunTab = onlyMeasured(run) ? 'performance' : 'overview';
  const current = RUN_TABS.find((x) => x === (tab ?? first));
  const direct = actions(run).filter((a) => ['pause', 'play', 'stop'].includes(a.icon ?? ''));
  return (
    <>
      <RunAnnouncer key={run.id} run={run} />
      <PageHeader
        title={run.name} crumbs={[{ label: t('nav.runs'), to: '/runs' }]}
        summary={<div className="row"><Badge status={run.state} />{run.model && <Tag mono help={fieldHelp('model')}>{run.model}</Tag>}{run.pinned && <Tag help={t('hint.pinnedRun')}>{label('field', 'pinned')}</Tag>}{run.source !== 'server' && <Tag help={t(run.source === 'import' ? 'hint.sourceImport' : 'hint.sourceReplay')}>{label('source', run.source)}</Tag>}{run.factoryTests === 'changed' && run.changedTests.length > 0 && <ChangedTests tests={run.changedTests} />}<span {...hint(t(run.startedUtc ? 'hint.startedAt' : 'hint.createdAt'), formatTimestamp(run.startedUtc ?? run.createdUtc))}>{formatDateTime(run.startedUtc ?? run.createdUtc)}</span><CopyableId value={run.id} short /><ForeignTenant tenantId={run.tenantId} /></div>}
      >
        {direct.map((a) => <button key={a.label} type="button" className={a.danger ? 'btn btn-danger' : 'btn'} {...hint(a.reason ?? a.hint, a.label)} disabled={a.disabled} aria-describedby={a.reason ? 'run-resume' : undefined} onClick={a.onSelect}>{a.icon && <Icon name={a.icon} />}{a.label}</button>)}
        <button type="button" className="btn" {...hint(run.overallScore === null ? t(noScoreKey(run)) : t('hint.explain'), t('explain.title'))} disabled={run.overallScore === null} onClick={() => setExplain(true)}><Icon name="info" />{t('explain.title')}</button>
        <ActionMenu name={run.name} actions={actions(run).filter((a) => !direct.includes(a) && !direct.some((d) => d.label === a.label))} />
      </PageHeader>
      {!isActive(run) && (run.errorCode || run.errorMessage) && <Notice tone="danger"><strong>{errorOf(run)}</strong>{run.errorMessage && run.errorCode && <div dir="auto" className="small">{run.errorMessage}</div>}</Notice>}
      {run.source !== 'import' && resumeText(run) !== '' && admin && <div id="run-resume"><Notice tone={run.resume?.startsOver ? 'warning' : 'info'}>{resumeText(run)}</Notice></div>}
      {!isActive(run) && run.incompleteReason && <Notice tone="warning"><strong>{t('run.incomplete')}</strong> <span dir="auto">{sentenceText(run.incompleteReason, run.messages)}</span></Notice>}
      {!run.telemetryComplete && <Notice tone="warning">{run.droppedRecords > 0 ? t('run.telemetryGap', { count: run.droppedRecords }) : t('run.telemetryIncomplete')}</Notice>}
      {run.contentExpiredUtc && <Notice>{t('payload.expired', { date: formatDateTime(run.contentExpiredUtc) })}</Notice>}
      <TabLinks name={t('run.sections')} active={current ?? ''} tabs={RUN_TABS.map((x) => ({ key: x, to: `/runs/${run.id}${x === first ? '' : `/${x}`}`, label: t(`run.tab.${x}`), hint: t(`runTabHelp.${x}`) }))} />
      <div className="stack run-tabs" key={current}>
        {current === 'overview' && <Overview run={run} onExplain={() => setExplain(true)} />}
        {current === 'live' && <Live run={run} />}
        {current === 'cases' && <Cases run={run} />}
        {current === 'timeline' && <Timeline run={run} />}
        {current === 'requests' && <Requests run={run} />}
        {current === 'tools' && <Tools run={run} />}
        {current === 'performance' && <Performance run={run} />}
        {current === 'tasks' && <Tasks run={run} />}
        {current === 'judge' && <JudgeTab run={run} />}
        {current === 'usage' && <UsageTab run={run} />}
        {current === 'configuration' && <Configuration run={run} />}
        {current === 'environment' && <Environment run={run} />}
        {current === 'raw' && <Raw run={run} />}
        {!current && <Empty title={t('notFound.title')} icon="search" action={<Link className="btn" to={`/runs/${run.id}`} data-hint={t('runTabHelp.overview')}>{t('run.tab.overview')}</Link>} />}
      </div>
      {explain && <ExplainScore run={run} onClose={() => setExplain(false)} />}
      {dialogs}
    </>
  );
}
