import { useCallback, useMemo, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import Badge from '../components/Badge.tsx';
import { columnsFor, searchFilter, withCell, withTenant, yesNoFilter } from '../components/columns.tsx';
import DataTable from '../components/DataTable.tsx';
import type { FieldSpec } from '../components/Form.tsx';
import Icon from '../components/Icon.tsx';
import PageHeader from '../components/PageHeader.tsx';
import { RecordFields } from '../components/RecordInspector.tsx';
import { ResourceForm } from '../components/ResourcePage.tsx';
import { ErrorState, Loading, Notice } from '../components/States.tsx';
import UploadDialog from '../components/UploadDialog.tsx';
import type { Suite, ValidationResponse } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useLiveReload } from '../hooks/useLive.ts';
import { useRemote } from '../hooks/useRemote.ts';
import { splitTenant, useTenantField, useTenantNames } from '../hooks/useTenantField.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { Validation } from './ProfileEditor.tsx';
import TestTable from './tests/TestTable.tsx';

export const MAX_ARCHIVE = 64 * 1024 * 1024;

export default function Suites() {
  const { id } = useParams();
  return id ? <SuitePage id={id} /> : <SuiteList />;
}

function SuiteList() {
  const { t } = useText();
  const { api, can } = useSession();
  const { confirm, notify, notifyError } = useFeedback();
  const navigate = useNavigate();
  const [version, setVersion] = useState(0);
  const tenantNames = useTenantNames();
  const [uploading, setUploading] = useState(false);
  const [adding, setAdding] = useState(false);
  const reload = useCallback(() => setVersion((n) => n + 1), []);
  useLiveReload(['suite.updated'], reload);
  const admin = can('tenantAdministrator');
  const remove = async (s: Suite) => {
    if (!(await confirm({ title: t('resource.deleteTitle', { name: s.name }), message: t('resource.deleteBody'), action: t('common.delete'), danger: true }))) return;
    try { await api.remove('suites', s.id); notify('success', t('resource.deleted', { name: s.name })); reload(); } catch (e) { notifyError(e); }
  };
  const open = (s: { id: string }) => void navigate(`/suites/${s.id}`);
  return (
    <>
      <PageHeader page="suites">{admin && <><button type="button" className="btn" {...hint(t('hint.uploadSuite'), t('suite.upload'))} onClick={() => setUploading(true)}><Icon name="upload" />{t('suite.upload')}</button><button type="button" className="btn btn-primary" {...hint(t('testHint.newSuite'), t('tests.newSuite'))} onClick={() => setAdding(true)}><Icon name="plus" />{t('tests.newSuite')}</button></>}</PageHeader>
      <DataTable
        id="suites" version={version} title={t('suite.stored')} about={t('hint.storedSuites')} defaultSort="-createdUtc" load={useCallback((q, s) => api.list('suites', q, s), [api])} rowId={(s) => s.id} rowName={(s) => s.name} onOpen={open}
        columns={withTenant(withCell(columnsFor<Suite>('!name=name', 'description', 'builtIn', 'valid', 'suiteCount', 'templateCount', '-dimensions', '-fileCount', '-sizeBytes', '-hash', 'createdUtc=created'), 'valid', (s) => <Badge status={s.valid ? 'valid' : 'invalid'} help={t('hint.suiteValid')} />), tenantNames)}
        filters={[searchFilter(), yesNoFilter('builtIn'), yesNoFilter('valid')]}
        actions={(s) => [{ label: t('common.view'), hint: t('hint.openRecord'), icon: 'eye', onSelect: () => open(s) }, ...(admin && !s.builtIn ? [{ label: t('common.delete'), hint: t('hint.deleteRecord'), icon: 'close' as const, danger: true, onSelect: () => void remove(s) }] : [])]}
        empty={{ title: t('resource.none', { page: t('nav.suites') }), body: t('about.suites'), icon: 'book' }}
      />
      {adding && <SuiteForm suite={null} onClose={() => setAdding(false)} onDone={(s) => { setAdding(false); open(s); }} />}
      {uploading && <UploadDialog title={t('suite.upload')} help={t('suite.uploadHelp')} accept=".zip,application/zip" maxBytes={MAX_ARCHIVE} withDescription onClose={() => setUploading(false)} onSend={async (file, name, description, tenantId) => { const s = await api.upload('suites', file, name, description, tenantId); setUploading(false); open(s); }} />}
    </>
  );
}

/** Name and description of a new or a stored suite. */
function SuiteForm({ suite, onDone, onClose }: { suite: Suite | null; onDone: (s: Suite) => void; onClose: () => void }) {
  const { t, label } = useText();
  const { api } = useSession();
  const { notify } = useFeedback();
  const tenant = useTenantField();
  const specs = useMemo<FieldSpec[]>(() => [
    ...(tenant && !suite ? [tenant] : []),
    { name: 'name', label: label('field', 'name'), type: 'text', format: 'name', required: true, maxLength: 128, wide: true, hint: t('testHint.suiteName') },
    { name: 'description', label: label('field', 'description'), type: 'textarea', maxLength: 1024, rows: 3, hint: t('testHint.suiteDescription') },
  ], [tenant, suite, t, label]);
  return (
    <ResourceForm
      title={t(suite ? 'tests.editSuite' : 'tests.newSuite')} source={suite as unknown as Record<string, unknown> | null} specs={specs} onClose={onClose}
      onSave={async (values) => {
        const { tenantId, rest } = splitTenant(values);
        // An empty description clears the old one. Null would keep it.
        const body = { name: String(rest.name), description: String(rest.description ?? '') };
        const saved = suite ? await api.update('suites', suite.id, body) : await api.create('suites', { ...body, files: [] }, tenantId);
        notify('success', t('resource.saved'));
        onDone(saved);
      }}
    />
  );
}

function SuitePage({ id }: { id: string }) {
  const { t } = useText();
  const { api, can } = useSession();
  const { notifyError } = useFeedback();
  const [check, setCheck] = useState<ValidationResponse | null>(null);
  const [editing, setEditing] = useState(false);
  const [version, setVersion] = useState(0);
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.get('suites', id, s), [api, id]));
  const again = useCallback(() => { reload(); setVersion((n) => n + 1); }, [reload]);
  useLiveReload(['suite.updated'], again);
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  const own = can('tenantAdministrator') && !data.builtIn;
  return (
    <>
      <PageHeader title={data.name} summary={data.description && <p dir="auto">{data.description}</p>} crumbs={[{ label: t('nav.suites'), to: '/suites' }]}>
        <button type="button" className="btn" {...hint(t('hint.validateStored'), t('profile.validate'))} onClick={() => void api.validateStored('suites', id).then(setCheck, notifyError)}><Icon name="check" />{t('profile.validate')}</button>
        {own && <button type="button" className="btn" {...hint(t('testHint.editSuite'), t('tests.editSuite'))} onClick={() => setEditing(true)}><Icon name="edit" />{t('tests.editSuite')}</button>}
        {own && <Link className="btn btn-primary" to={`/tests/new?suiteId=${id}`} {...hint(t('testHint.new'), t('tests.new'))}><Icon name="plus" />{t('tests.new')}</Link>}
      </PageHeader>
      {check && <Validation result={check} />}
      {/* The check above repeats these errors. */}
      {!data.valid && !check && <Notice tone="danger">{data.errors.map((e) => <div key={e} dir="auto">{e}</div>)}</Notice>}
      <TestTable suiteId={id} title={t('tests.inSuite')} about={t('testHint.inSuite')} version={version} onChanged={again} />
      <details className="panel"><summary {...hint(t('hint.suiteDetails'), t('common.details'))}>{t('common.details')}</summary><RecordFields kind="Suite" record={data} /></details>
      {editing && <SuiteForm suite={data} onClose={() => setEditing(false)} onDone={() => { setEditing(false); again(); }} />}
    </>
  );
}
