import { useCallback, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import Badge from '../components/Badge.tsx';
import { columnsFor, searchFilter, textFilter, withCell, withTenant, yesNoFilter } from '../components/columns.tsx';
import DataTable from '../components/DataTable.tsx';
import FileBrowser from '../components/FileBrowser.tsx';
import Icon from '../components/Icon.tsx';
import PageHeader from '../components/PageHeader.tsx';
import { RecordFields } from '../components/RecordInspector.tsx';
import { ErrorState, Loading, Notice } from '../components/States.tsx';
import UploadDialog from '../components/UploadDialog.tsx';
import type { Pack, ValidationResponse } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useLiveReload } from '../hooks/useLive.ts';
import { useRemote } from '../hooks/useRemote.ts';
import { useTenantNames } from '../hooks/useTenantField.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { Validation } from './ProfileEditor.tsx';
import { MAX_ARCHIVE } from './Suites.tsx';

export default function Packs() {
  const { id } = useParams();
  return id ? <PackPage id={id} /> : <PackList />;
}

function PackList() {
  const { t } = useText();
  const { api, can } = useSession();
  const { confirm, notify, notifyError } = useFeedback();
  const navigate = useNavigate();
  const [version, setVersion] = useState(0);
  const tenantNames = useTenantNames();
  const [uploading, setUploading] = useState(false);
  const reload = useCallback(() => setVersion((n) => n + 1), []);
  useLiveReload(['pack.updated'], reload);
  const admin = can('tenantAdministrator');
  const open = (p: { id: string }) => void navigate(`/packs/${p.id}`);
  const remove = async (p: Pack) => {
    if (!(await confirm({ title: t('resource.deleteTitle', { name: p.name }), message: t('resource.deleteBody'), action: t('common.delete'), danger: true }))) return;
    try { await api.remove('packs', p.id); notify('success', t('resource.deleted', { name: p.name })); reload(); } catch (e) { notifyError(e); }
  };
  const upload = admin && <button type="button" className="btn btn-primary" {...hint(t('hint.uploadPack'), t('pack.upload'))} onClick={() => setUploading(true)}><Icon name="upload" />{t('pack.upload')}</button>;
  return (
    <>
      <PageHeader page="packs">{upload}</PageHeader>
      <Notice>{t('pack.runnerNote')}</Notice>
      <DataTable
        id="packs" version={version} defaultSort="-createdUtc" load={useCallback((q, s) => api.list('packs', q, s), [api])} rowId={(p) => p.id} rowName={(p) => p.name} onOpen={open}
        columns={withTenant(withCell(columnsFor<Pack>('!name=name', 'description', 'version', 'language', 'taskCount', 'valid', '-fileCount', '-sizeBytes', '-hash', 'createdUtc=created'), 'valid', (p) => <Badge status={p.valid ? 'valid' : 'invalid'} help={t('hint.suiteValid')} />), tenantNames)}
        filters={[searchFilter(), textFilter('language'), yesNoFilter('valid')]}
        actions={(p) => [{ label: t('common.view'), hint: t('hint.openRecord'), icon: 'eye', onSelect: () => open(p) }, ...(admin ? [{ label: t('common.delete'), hint: t('hint.deleteRecord'), icon: 'close' as const, danger: true, onSelect: () => void remove(p) }] : [])]}
        empty={{ title: t('resource.none', { page: t('nav.packs') }), body: t('about.packs'), action: upload, icon: 'box' }}
      />
      {uploading && <UploadDialog title={t('pack.upload')} help={t('pack.uploadHelp')} accept=".zip,application/zip" maxBytes={MAX_ARCHIVE} withDescription onClose={() => setUploading(false)} onSend={async (file, name, description, tenantId) => { const p = await api.upload('packs', file, name, description, tenantId); setUploading(false); open(p); }} />}
    </>
  );
}

function PackPage({ id }: { id: string }) {
  const { t } = useText();
  const { api } = useSession();
  const { notifyError } = useFeedback();
  const [check, setCheck] = useState<ValidationResponse | null>(null);
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.get('packs', id, s), [api, id]));
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  return (
    <>
      <PageHeader title={data.name} summary={<p dir="auto">{data.description}</p>} crumbs={[{ label: t('nav.packs'), to: '/packs' }]}>
        <button type="button" className="btn" {...hint(t('hint.validateStored'), t('profile.validate'))} onClick={() => void api.validateStored('packs', id).then(setCheck, notifyError)}><Icon name="check" />{t('profile.validate')}</button>
      </PageHeader>
      {check && <Validation result={check} />}
      {!data.valid && <Notice tone="danger">{data.errors.map((e) => <div key={e} dir="auto">{e}</div>)}</Notice>}
      <section className="panel"><RecordFields kind="Pack" record={data} /></section>
      <FileBrowser kind="packs" id={id} />
    </>
  );
}
