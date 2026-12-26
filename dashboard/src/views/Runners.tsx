import { useCallback, useState } from 'react';
import Badge from '../components/Badge.tsx';
import { choiceFilter, columnsFor, searchFilter, withCell, withTenant } from '../components/columns.tsx';
import DataTable from '../components/DataTable.tsx';
import Icon from '../components/Icon.tsx';
import Modal from '../components/Modal.tsx';
import PageHeader from '../components/PageHeader.tsx';
import RecordInspector, { RecordFields } from '../components/RecordInspector.tsx';
import RunnerSetup from '../components/RunnerSetup.tsx';
import { ResourceForm } from '../components/ResourcePage.tsx';
import type { Runner, RunnerEnrollment, RunnerEvent } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useLiveReload } from '../hooks/useLive.ts';
import { useRemote } from '../hooks/useRemote.ts';
import { splitTenant, useTenantField, useTenantNames } from '../hooks/useTenantField.ts';
import { useText } from '../i18n/useText.ts';

/** A connected runner reports every few seconds, which gives no event. */
const REFRESH_MS = 15000;

export default function Runners() {
  const { t, label } = useText();
  const { api, can } = useSession();
  const { confirm, notifyError } = useFeedback();
  const [version, setVersion] = useState(0);
  const [view, setView] = useState<Runner | null>(null);
  const [enrolling, setEnrolling] = useState(false);
  const [token, setToken] = useState<string | null>(null);
  const reload = useCallback(() => setVersion((n) => n + 1), []);
  useLiveReload(['runner.updated'], reload);
  const admin = can('tenantAdministrator');
  const tenantField = useTenantField();
  const tenantNames = useTenantNames();
  const { data: info } = useRemote(useCallback((s: AbortSignal) => (admin ? api.serverInfo(s) : Promise.resolve(null)), [api, admin]));
  const enroll = admin && <button type="button" className="btn btn-primary" onClick={() => setEnrolling(true)}><Icon name="plus" />{t('runner.enroll')}</button>;
  const revoke = async (r: Runner) => {
    if (!(await confirm({ title: t('runner.revokeTitle', { name: r.name }), message: t('runner.revokeBody'), action: t('runner.revoke'), danger: true }))) return;
    try { await api.revokeRunner(r.id); reload(); } catch (e) { notifyError(e); }
  };
  return (
    <>
      <PageHeader page="runners">{enroll}</PageHeader>
      <DataTable
        id="runners" version={version} refreshMs={REFRESH_MS} defaultSort="-createdUtc" load={useCallback((q, s) => api.list('runners', q, s), [api])} rowId={(r) => r.id} rowName={(r) => r.name} onOpen={setView}
        columns={withTenant(columnsFor<Runner>('!name=name', 'state', 'activeRuns', '-maxRuns', 'labels', 'capabilities', 'version', 'platform', 'lastSeenUtc', '-connectedUtc', 'createdUtc=created'), tenantNames)}
        filters={[searchFilter(), choiceFilter('state', 'status', ['online', 'offline', 'revoked'])]}
        actions={(r) => [{ label: t('common.view'), icon: 'eye', onSelect: () => setView(r) }, ...(admin ? [{ label: t('runner.revoke'), icon: 'close' as const, danger: true, disabled: r.state === 'revoked', onSelect: () => void revoke(r) }] : [])]}
        empty={{ title: t('resource.none', { page: t('nav.runners') }), body: t('about.runners'), action: enroll, icon: 'server' }}
      />
      {admin && <Enrollments version={version} />}
      {enrolling && (
        <ResourceForm
          title={t('runner.enroll')} source={null} action={t('runner.createToken')} onClose={() => setEnrolling(false)}
          specs={[
            ...(tenantField ? [tenantField] : []),
            { name: 'name', label: label('field', 'name'), type: 'text', format: 'name', required: true, maxLength: 128 },
            { name: 'expiresMinutes', label: t('runner.minutes'), type: 'number', integer: true, required: true, min: 1, max: 1440, initial: '60' },
            { name: 'labels', label: label('field', 'labels'), type: 'list', maxLength: 4000, help: t('form.listHelp') },
          ]}
          onSave={async (v) => { const { tenantId, rest } = splitTenant(v); const r = await api.enrollRunner(rest, tenantId); setEnrolling(false); setToken(r.token); }}
        />
      )}
      {token && <RunnerSetup token={token} version={info?.version ?? null} onClose={() => { setToken(null); reload(); }} />}
      {view && <Modal title={view.name} size="large" onClose={() => setView(null)}><RecordFields kind="Runner" record={view} /><Events id={view.id} /></Modal>}
    </>
  );
}

function Events({ id }: { id: string }) {
  const { t } = useText();
  const { api } = useSession();
  return (
    <DataTable
      id="runner-events" prefix="event." title={t('runner.events')} defaultSort="-createdUtc" load={useCallback((q, s) => api.runnerEvents(id, q, s), [api, id])} rowId={(e) => e.id} rowName={(e) => e.eventType}
      columns={columnsFor<RunnerEvent>('createdUtc=created', 'eventType', 'message')} empty={{ title: t('table.none') }}
    />
  );
}

/** Tokens that were given out, and which runner used each. The token itself is never shown again. */
function Enrollments({ version }: { version: number }) {
  const { t } = useText();
  const { api } = useSession();
  const [view, setView] = useState<RunnerEnrollment | null>(null);
  const state = (e: RunnerEnrollment) => (e.usedUtc ? 'used' : Date.parse(e.expiresUtc) <= Date.now() ? 'expired' : 'pending');
  return (
    <>
      <DataTable
        id="runner-enrollments" prefix="enrollment." version={version} title={t('runner.enrollments')} defaultSort="-createdUtc" load={useCallback((q, s) => api.runnerEnrollments(q, s), [api])} rowId={(e) => e.id} rowName={(e) => e.name} onOpen={setView}
        columns={withCell(columnsFor<RunnerEnrollment & { state?: string }>('!name', 'state', 'labels', 'expiresUtc', 'usedUtc', 'runnerId', 'createdUtc=created'), 'state', (e) => <Badge status={state(e)} />)}
        empty={{ title: t('resource.none', { page: t('runner.enrollments') }), body: t('runner.enrollmentsHelp') }}
      />
      {view && <RecordInspector kind="RunnerEnrollment" record={view} title={view.name} onClose={() => setView(null)} />}
    </>
  );
}
