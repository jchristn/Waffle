import { useState } from 'react';
import Badge from '../components/Badge.tsx';
import { choiceFilter, columnsFor, searchFilter, textFilter, withCell, yesNoFilter } from '../components/columns.tsx';
import Modal from '../components/Modal.tsx';
import ResourcePage from '../components/ResourcePage.tsx';
import { TestResult } from '../components/SetupWizard.tsx';
import { Loading } from '../components/States.tsx';
import type { Subject, SubjectTestResponse } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useChoices } from '../hooks/useChoices.ts';
import { useInContainer } from '../hooks/useInContainer.ts';
import { useText } from '../i18n/useText.ts';
import { formatRelativeTime } from '../i18n/formatters.ts';
import { endpointFields, PROVIDERS, subjectRequest } from './subjectFields.ts';

export default function Subjects() {
  const { t } = useText();
  const { api, can } = useSession();
  const { notifyError } = useFeedback();
  const admin = can('tenantAdministrator');
  const inContainer = useInContainer();
  const secrets = useChoices('secrets', admin);
  const [test, setTest] = useState<{ subject: Subject; result: SubjectTestResponse | null } | null>(null);
  const [models, setModels] = useState<{ subject: Subject; ids: string[] | null } | null>(null);

  const run = async (subject: Subject, reload: () => void) => {
    setTest({ subject, result: null });
    try { setTest({ subject, result: await api.testSubject(subject.id) }); reload(); } catch (e) { setTest(null); notifyError(e); }
  };
  const showModels = async (subject: Subject) => {
    setModels({ subject, ids: null });
    try { setModels({ subject, ids: (await api.subjectModels(subject.id)).objects.map((m) => m.id) }); } catch (e) { setModels(null); notifyError(e); }
  };
  const columns = withCell(
    columnsFor<Subject>('!name=name', 'access', 'provider', 'model', '-endpoint', '-harness', '-command', 'lastTestSucceeded', 'active', '-timeoutSeconds', '-inputPricePerMillionTokens', '-outputPricePerMillionTokens', '-labels', '-updatedUtc', 'createdUtc=created'),
    'lastTestSucceeded',
    (s) => (s.lastTestUtc ? <span className="row-tight nowrap"><Badge status={s.lastTestSucceeded ? 'passed' : 'failed'} /><span className="muted small">{formatRelativeTime(s.lastTestUtc)}</span></span> : <span className="muted">{t('subject.neverTested')}</span>),
    { help: t('hint.lastTest') },
  );
  return (
    <>
      <ResourcePage
        kind="subjects" record="Subject" page="subjects" icon="model" columns={columns} name={(s) => s.name}
        filters={[searchFilter(), choiceFilter('access', 'access', ['api', 'harness', 'command']), choiceFilter('provider', 'provider', PROVIDERS), textFilter('model'), yesNoFilter('active')]}
        fields={(s) => endpointFields(secrets, { inContainer, tenantId: s?.tenantId }).map((f) => (f.name === 'runnerOnly' && s ? { ...f, initial: String(s.runnerOnly) } : f))}
        toRequest={subjectRequest}
        extraActions={(s, reload) => (admin ? [
          { label: t('subject.test'), hint: t('hint.testSubject'), icon: 'plug', onSelect: () => void run(s, reload) },
          { label: t('subject.models'), hint: t('hint.listModelsOf'), icon: 'model', disabled: s.access !== 'api', onSelect: () => void showModels(s) },
        ] : [])}
      />
      {test && <Modal title={t('subject.testTitle', { name: test.subject.name })} about={t('hint.testDialog')} onClose={() => setTest(null)}>{test.result ? <TestResult result={test.result} /> : <Loading label={t('subject.testing')} />}</Modal>}
      {models && <Modal title={t('subject.modelsTitle', { name: models.subject.name })} about={t('hint.modelsDialog')} onClose={() => setModels(null)}>{models.ids ? <ul className="plain">{models.ids.map((m) => <li key={m}><code className="ltr">{m}</code></li>)}</ul> : <Loading />}</Modal>}
    </>
  );
}
