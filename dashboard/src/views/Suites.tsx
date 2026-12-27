import { useCallback, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import Badge from '../components/Badge.tsx';
import { choiceFilter, columnsFor, searchFilter, textFilter, withCell, withTenant, yesNoFilter } from '../components/columns.tsx';
import CodeViewer from '../components/CodeViewer.tsx';
import DataTable from '../components/DataTable.tsx';
import FileBrowser from '../components/FileBrowser.tsx';
import Icon from '../components/Icon.tsx';
import Modal from '../components/Modal.tsx';
import PageHeader from '../components/PageHeader.tsx';
import RecordInspector, { RecordFields } from '../components/RecordInspector.tsx';
import { ResourceForm } from '../components/ResourcePage.tsx';
import { ErrorState, Loading, Notice } from '../components/States.tsx';
import UploadDialog from '../components/UploadDialog.tsx';
import type { Suite, TemplateInfo, TemplatePreviewResponse, ValidationResponse } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useLiveReload } from '../hooks/useLive.ts';
import { useRemote } from '../hooks/useRemote.ts';
import { useTenantNames } from '../hooks/useTenantField.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { Validation } from './ProfileEditor.tsx';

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
      <PageHeader page="suites">{admin && <button type="button" className="btn btn-primary" {...hint(t('hint.uploadSuite'), t('suite.upload'))} onClick={() => setUploading(true)}><Icon name="upload" />{t('suite.upload')}</button>}</PageHeader>
      <DataTable
        id="suites" version={version} title={t('suite.stored')} about={t('hint.storedSuites')} defaultSort="-createdUtc" load={useCallback((q, s) => api.list('suites', q, s), [api])} rowId={(s) => s.id} rowName={(s) => s.name} onOpen={open}
        columns={withTenant(withCell(columnsFor<Suite>('!name=name', 'description', 'builtIn', 'valid', 'suiteCount', 'templateCount', '-dimensions', '-fileCount', '-sizeBytes', '-hash', 'createdUtc=created'), 'valid', (s) => <Badge status={s.valid ? 'valid' : 'invalid'} help={t('hint.suiteValid')} />), tenantNames)}
        filters={[searchFilter(), yesNoFilter('builtIn'), yesNoFilter('valid')]}
        actions={(s) => [{ label: t('common.view'), hint: t('hint.openRecord'), icon: 'eye', onSelect: () => open(s) }, ...(admin && !s.builtIn ? [{ label: t('common.delete'), hint: t('hint.deleteRecord'), icon: 'close' as const, danger: true, onSelect: () => void remove(s) }] : [])]}
        empty={{ title: t('resource.none', { page: t('nav.suites') }), body: t('about.suites'), icon: 'book' }}
      />
      <Templates title={t('suite.templates')} />
      {uploading && <UploadDialog title={t('suite.upload')} help={t('suite.uploadHelp')} accept=".zip,application/zip" maxBytes={MAX_ARCHIVE} withDescription onClose={() => setUploading(false)} onSend={async (file, name, description, tenantId) => { const s = await api.upload('suites', file, name, description, tenantId); setUploading(false); open(s); }} />}
    </>
  );
}

/** Templates of the built-in suites, or of one stored suite. */
function Templates({ title, suiteId }: { title: string; suiteId?: string }) {
  const { t, label } = useText();
  const { api } = useSession();
  const [preview, setPreview] = useState<TemplateInfo | null>(null);
  const [view, setView] = useState<TemplateInfo | null>(null);
  return (
    <>
      <DataTable
        id="templates" prefix="t." title={title} about={t('hint.templates')} load={useCallback((q, s) => api.list('templates', { ...q, suiteId }, s), [api, suiteId])} rowId={(x) => x.id} rowName={(x) => x.id} onOpen={setPreview}
        columns={withCell(columnsFor<TemplateInfo>('!id', 'dimension', 'subDimension', 'kind', 'suite', '-suiteVersion', '-source', '-graders', '-requires', '-generator', 'description'), 'id', (x) => x.id, { label: t('suite.template'), help: t('hint.templateId') })}
        filters={[searchFilter(), textFilter('dimension'), textFilter('subDimension'), choiceFilter('kind', 'kind', ['trap', 'control', 'standard'])]}
        actions={(x) => [{ label: t('suite.preview'), hint: t('hint.previewTemplate'), icon: 'play', onSelect: () => setPreview(x) }, { label: t('common.view'), hint: t('hint.viewRecord'), icon: 'eye', onSelect: () => setView(x) }]}
        empty={{ title: t('table.none') }}
      />
      {preview && <Preview template={preview} suiteId={suiteId} onClose={() => setPreview(null)} />}
      {view && <RecordInspector kind="TemplateInfo" record={view} title={`${view.id} (${label('dimension', view.dimension)})`} onClose={() => setView(null)} />}
    </>
  );
}

/** Generated cases, exactly as a run with this seed would ask them. */
function Preview({ template, suiteId, onClose }: { template: TemplateInfo; suiteId?: string; onClose: () => void }) {
  const { t, label } = useText();
  const { api } = useSession();
  const [result, setResult] = useState<TemplatePreviewResponse | null>(null);
  if (!result) {
    return (
      <ResourceForm
        title={t('suite.previewTitle', { name: template.id })} source={null} action={t('suite.generate')} onClose={onClose}
        specs={[
          { name: 'seed', label: label('field', 'seed'), type: 'number', integer: true, required: true, min: 0, max: 2147483647, initial: '1', help: t('suite.seedHelp') },
          { name: 'variants', label: label('settingName', 'variants'), type: 'number', integer: true, required: true, min: 1, max: 20, initial: '3', hint: t('hint.previewVariants') },
        ]}
        onSave={async (v) => setResult(await api.previewTemplate(template.id, { ...v, suiteIds: suiteId ? [suiteId] : [] }))}
      />
    );
  }
  return (
    <Modal title={t('suite.previewTitle', { name: template.id })} size="large" about={t('hint.previewDialog')} onClose={onClose} footer={<button type="button" className="btn" {...hint(t('hint.previewAgain'), t('suite.again'))} onClick={() => setResult(null)}>{t('suite.again')}</button>}>
      {result.cases.map((c) => (
        <section key={c.caseId} className="stack-sm">
          <h3 className="ltr" {...hint(t('hint.previewCase'), c.caseId)}>{c.caseId}</h3>
          {c.system && <CodeViewer title={label('messageRole', 'system')} text={c.system} />}
          {c.prompts.map((p, i) => <CodeViewer key={i} title={label('messageRole', 'user')} text={p} />)}
          {c.reference && <CodeViewer title={t('suite.reference')} text={c.reference} />}
        </section>
      ))}
    </Modal>
  );
}

function SuitePage({ id }: { id: string }) {
  const { t } = useText();
  const { api } = useSession();
  const { notifyError } = useFeedback();
  const [check, setCheck] = useState<ValidationResponse | null>(null);
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.get('suites', id, s), [api, id]));
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  return (
    <>
      <PageHeader title={data.name} summary={<p dir="auto">{data.description}</p>} crumbs={[{ label: t('nav.suites'), to: '/suites' }]}>
        <button type="button" className="btn" {...hint(t('hint.validateStored'), t('profile.validate'))} onClick={() => void api.validateStored('suites', id).then(setCheck, notifyError)}><Icon name="check" />{t('profile.validate')}</button>
      </PageHeader>
      {check && <Validation result={check} />}
      {/* The check above repeats these errors. */}
      {!data.valid && !check && <Notice tone="danger">{data.errors.map((e) => <div key={e} dir="auto">{e}</div>)}</Notice>}
      <details className="panel"><summary {...hint(t('hint.suiteDetails'), t('common.details'))}>{t('common.details')}</summary><RecordFields kind="Suite" record={data} /></details>
      <FileBrowser kind="suites" id={id} />
      {/* A suite with errors has no templates to load, and its errors stand above. */}
      {data.valid ? <Templates title={t('suite.ownTemplates')} suiteId={data.builtIn ? undefined : id} /> : <p className="muted">{t('suite.noTemplates')}</p>}
    </>
  );
}
