import { useCallback, useMemo, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import Badge, { Tag } from '../components/Badge.tsx';
import { columnsFor, options, searchFilter, withCell, withTenant, yesNoFilter } from '../components/columns.tsx';
import DataTable from '../components/DataTable.tsx';
import Icon from '../components/Icon.tsx';
import PageHeader from '../components/PageHeader.tsx';
import { Notice } from '../components/States.tsx';
import UploadDialog from '../components/UploadDialog.tsx';
import type { Pack } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useLiveReload } from '../hooks/useLive.ts';
import { useTenantNames } from '../hooks/useTenantField.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { saveBlob } from '../utils/save.ts';
import PackForm from './packs/PackForm.tsx';
import PackPage from './packs/PackPage.tsx';
import { MAX_ARCHIVE } from './Suites.tsx';

export default function Packs() {
  const { id } = useParams();
  return id ? <PackPage key={id} id={id} /> : <PackList />;
}

function PackList() {
  const { t, label } = useText();
  const { api, can } = useSession();
  const { confirm, notify, notifyError } = useFeedback();
  const navigate = useNavigate();
  const [version, setVersion] = useState(0);
  const tenantNames = useTenantNames();
  const [uploading, setUploading] = useState(false);
  const [adding, setAdding] = useState(false);
  const [copying, setCopying] = useState<Pack | null>(null);
  const reload = useCallback(() => setVersion((n) => n + 1), []);
  useLiveReload(['pack.updated'], reload);
  const admin = can('tenantAdministrator');
  const open = (p: { id: string }) => void navigate(`/packs/${p.id}`);
  const remove = async (p: Pack) => {
    if (!(await confirm({ title: t('resource.deleteTitle', { name: p.name }), message: t('resource.deleteBody'), action: t('common.delete'), danger: true }))) return;
    try { await api.remove('packs', p.id); notify('success', t('resource.deleted', { name: p.name })); reload(); } catch (e) { notifyError(e); }
  };
  const columns = useMemo(() => {
    const all = columnsFor<Pack>('!name=name', 'taskCount', 'builtIn', 'valid', 'version', '-language', '-fileCount', '-sizeBytes', '-hash', '-createdUtc=created', 'description');
    const named = withCell(all, 'valid', (p) => <Badge status={p.valid ? 'valid' : 'invalid'} help={t('hint.suiteValid')} />);
    return withTenant(withCell(withCell(named, 'language', (p) => p.language, { label: t('packField.domain'), help: t('packHint.domain') }), 'builtIn', (p) => <Tag help={t(p.builtIn ? 'packHint.builtIn' : 'packHint.own')}>{t(p.builtIn ? 'testOrigin.builtIn' : 'testOrigin.own')}</Tag>, { label: label('field', 'origin'), help: t('packHint.origin') }), tenantNames);
  }, [t, label, tenantNames]);
  return (
    <>
      <PageHeader page="packs">{admin && <><button type="button" className="btn" {...hint(t('hint.uploadPack'), t('pack.upload'))} onClick={() => setUploading(true)}><Icon name="upload" />{t('pack.upload')}</button><button type="button" className="btn btn-primary" {...hint(t('packHint.new'), t('packText.new'))} onClick={() => setAdding(true)}><Icon name="plus" />{t('packText.new')}</button></>}</PageHeader>
      <Notice>{t('packText.runnerNote')}</Notice>
      <DataTable
        id="packs" version={version} load={useCallback((q, s) => api.list('packs', { origin: 'all', ...q }, s), [api])} rowId={(p) => p.id} rowName={(p) => p.name} onOpen={open} columns={columns}
        filters={[searchFilter(), { name: 'origin', label: label('field', 'origin'), help: t('packHint.origin'), type: 'select', choices: options('testOrigin', ['builtIn', 'own']) }, yesNoFilter('valid')]}
        actions={(p) => [
          { label: t('common.view'), hint: t('hint.openRecord'), icon: 'eye', onSelect: () => open(p) },
          ...(admin && !p.builtIn ? [{ label: t('common.edit'), hint: t('packHint.edit'), icon: 'edit' as const, onSelect: () => void navigate(`/packs/${p.id}/edit`) }] : []),
          ...(admin ? [{ label: t('tests.copy'), hint: t('packHint.copy'), icon: 'copy' as const, onSelect: () => setCopying(p) }] : []),
          { label: t('common.download'), hint: t('packHint.download'), icon: 'download', onSelect: () => void api.packArchive(p.id).then((b) => saveBlob(b, `${p.name}.zip`), notifyError) },
          ...(admin && !p.builtIn ? [{ label: t('common.delete'), hint: t('hint.deleteRecord'), icon: 'trash' as const, danger: true, onSelect: () => void remove(p) }] : []),
        ]}
        empty={{ title: t('resource.none', { page: t('nav.packs') }), body: t('about.packs'), icon: 'box' }}
      />
      {adding && <PackForm onClose={() => setAdding(false)} onDone={open} />}
      {copying && <PackForm copyOf={copying} onClose={() => setCopying(null)} onDone={open} />}
      {uploading && <UploadDialog title={t('pack.upload')} help={t('pack.uploadHelp')} accept=".zip,application/zip" maxBytes={MAX_ARCHIVE} withDescription onClose={() => setUploading(false)} onSend={async (file, name, description, tenantId) => { const p = await api.upload('packs', file, name, description, tenantId); setUploading(false); open(p); }} />}
    </>
  );
}
