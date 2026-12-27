import { useCallback, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import Icon from './Icon.tsx';
import Modal from './Modal.tsx';
import PasswordFields, { usePasswordForm } from './PasswordFields.tsx';
import FieldValue from './FieldValue.tsx';
import FieldGrid from './FieldGrid.tsx';
import { FormSummary, useForm, type FieldSpec, type FormState } from './Form.tsx';
import { Loading, Notice } from './States.tsx';
import { toApiError, type ApiError } from '../api/errors.ts';
import type { Subject, SubjectTestResponse } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useInContainer } from '../hooks/useInContainer.ts';
import { useRemote } from '../hooks/useRemote.ts';
import { splitTenant, useTenantField } from '../hooks/useTenantField.ts';
import { useStored } from '../hooks/useStored.ts';
import { useUnsaved } from '../hooks/useUnsaved.ts';
import { formatDuration } from '../i18n/formatters.ts';
import { fieldHint, hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { errorText } from '../utils/errorText.ts';
import { endpointFields, subjectRequest } from '../views/subjectFields.ts';

const STEPS = ['password', 'endpoint', 'test', 'run'] as const;
/** The choice to enter another endpoint. */
const NEW = '';
const isBoolean = (v: unknown): v is boolean => typeof v === 'boolean';

/** Whether this user finished or closed the wizard. It then opens only from the sidebar. */
export function useSetupDismissed(userId: string): [boolean, (value: boolean) => void] {
  return useStored(`waffle.setup.${userId}`, false, isBoolean);
}

/** From a new installation to a first result. Every step can be skipped, the password first of all. */
export default function SetupWizard({ onClose }: { onClose: () => void }) {
  const { t } = useText();
  const { api, identity } = useSession();
  const { confirm } = useFeedback();
  const navigate = useNavigate();
  const [, setDismissed] = useSetupDismissed(identity?.user.id ?? '');
  // An access key has no password to change.
  const steps = useMemo(() => STEPS.filter((s) => s !== 'password' || identity?.sessionId), [identity]);
  const [at, setAt] = useState(0);
  const step = steps[at] ?? 'run';
  const [busy, setBusy] = useState(false);
  const [attempted, setAttempted] = useState(false);
  const [changed, setChanged] = useState(false);
  const [error, setError] = useState<ApiError | null>(null);
  // The endpoint saved here. After a reload, or when one was added under Subjects, an existing one takes its place.
  const [saved, setSaved] = useState<Subject | null>(null);
  const existing = useRemote(useCallback((s: AbortSignal) => api.list('subjects', { access: 'api', active: true, maxResults: 1000, ordering: 'createdDescending' }, s), [api]));
  const endpoints = useMemo(() => (existing.data?.objects ?? []).filter((x) => x.id !== saved?.id && !x.runnerOnly), [existing.data, saved]);
  const [picked, setPicked] = useState<string | null>(null);
  const choice = picked ?? endpoints[0]?.id ?? NEW;
  const subject = saved ?? endpoints.find((x) => x.id === choice) ?? null;
  const [result, setResult] = useState<SubjectTestResponse | null>(null);
  const password = usePasswordForm();
  const tenantField = useTenantField();
  const keySpecs = useMemo<FieldSpec[]>(() => [{ name: 'key', label: t('wizard.key'), type: 'password', trimmed: true, maxLength: 65536, help: t('wizard.keyHelp') }], [t]);
  const keyForm = useForm(keySpecs);
  const [stored, setStored] = useState<string | null>(null);
  const inContainer = useInContainer();
  const typedKey = String(keyForm.values.key ?? '').trim();
  // With a single tenant there is nothing to choose, and most new installations have one.
  const specs = useMemo(() => [
    ...(tenantField && (tenantField.choices?.length ?? 0) > 1 ? [tenantField] : []),
    ...endpointFields([], { brief: true, inContainer, credential: typedKey ? { apiKey: typedKey } : stored ? { secretId: stored } : undefined }),
  ], [tenantField, inContainer, typedKey, stored]);
  const endpoint = useForm(specs);
  // What the form of the endpoint held when it was saved. Without it, a saved form would look like new input.
  const [kept, setKept] = useState<Record<string, unknown> | undefined>(undefined);

  const part = (names: readonly string[], form: FormState) => <FieldGrid specs={specs.filter((s) => names.includes(s.name))} form={form} />;
  const entering = saved !== null || choice === NEW;
  const pick = (id: string) => { setPicked(id); setResult(null); setAttempted(false); };

  // A browser may fill in the current password by itself, so only a new one counts.
  const newPassword = Boolean(password.state.values.newPassword) || Boolean(password.state.values.repeat);
  const newEndpoint = entering && (endpoint.dirty || keyForm.dirty);
  useUnsaved(newPassword || newEndpoint);
  const discard = () => confirm({ title: t('resource.discardTitle'), message: t('resource.discardBody'), action: t('resource.discard'), danger: true });
  const leave = async () => { if ((!newPassword && !newEndpoint) || (await discard())) close(); };
  // Skipping a step gives up its input, so a later step never closes the wizard over it.
  const skip = async () => {
    if (step === 'password' ? newPassword : step === 'endpoint' && newEndpoint) {
      if (!(await discard())) return;
      if (step === 'password') password.state.reset(); else { endpoint.reset(kept); keyForm.reset(); }
    }
    if (at < steps.length - 1) move(at + 1); else close();
  };

  const close = () => { setDismissed(true); onClose(); };
  const move = (to: number) => { setAttempted(false); setError(null); setAt(to); };
  const work = async (job: () => Promise<void>) => {
    setBusy(true);
    setError(null);
    try { await job(); } catch (e) { setError(toApiError(e)); } finally { setBusy(false); }
  };

  const next = () => {
    if (step === 'password') {
      setAttempted(true);
      const body = password.submit();
      if (body) void work(async () => { await api.changePassword(body); password.state.reset(); setChanged(true); move(at + 1); });
    } else if (step === 'endpoint' && !entering) {
      move(at + 1);
    } else if (step === 'endpoint') {
      setAttempted(true);
      const values = endpoint.submit();
      const secret = keyForm.submit();
      if (!values || !secret) return;
      const { tenantId, rest } = splitTenant(values);
      const key = typeof secret.key === 'string' ? secret.key : '';
      void work(async () => {
        // Kept when saving the endpoint fails, because a second try with the same name would be a conflict.
        const secretId = key.trim() === '' ? stored : (await api.create('secrets', { name: t('wizard.secretName', { name: String(rest.name) }), value: key }, tenantId)).id;
        setStored(secretId);
        keyForm.reset();
        const request = subjectRequest({ ...rest, ...(secretId ? { secretId } : {}) });
        setSaved(saved ? await api.update('subjects', saved.id, request) : await api.create('subjects', request, tenantId));
        setKept(values);
        endpoint.reset(values);
        setResult(null);
        move(at + 1);
      });
    } else if (step === 'test') {
      if (result?.succeeded) move(at + 1);
      else if (subject) void work(async () => setResult(await api.testSubject(subject.id)));
    } else if (subject) {
      void work(async () => {
        const run = await api.startRun({ name: t('wizard.runName'), subjectId: subject.id, selection: ['quick'], settings: { trials: 1 } }, subject.tenantId);
        close();
        void navigate(`/runs/${run.id}/live`);
      });
    } else close();
  };
  const action = step === 'password' ? t('password.change') : step === 'endpoint' ? t(entering ? 'wizard.saveEndpoint' : 'wizard.useEndpoint') : step === 'test' ? (result?.succeeded ? t('wizard.continue') : result ? t('wizard.testAgain') : t('wizard.testNow')) : subject ? t('wizard.startRun') : t('wizard.finish');
  const actionHelp = {
    password: t('hint.wizardPassword'),
    endpoint: t(entering ? 'hint.wizardSave' : 'hint.wizardUse'),
    test: t(result?.succeeded ? 'hint.wizardContinue' : 'hint.wizardTest'),
    run: t(subject ? 'hint.wizardRun' : 'hint.wizardFinish'),
  }[step];

  return (
    <Modal
      title={t('wizard.title')}
      subtitle={t('wizard.about')}
      size="wizard"
      onClose={() => void leave()}
      footer={(
        <>
          {at > 0 && <button type="button" className="btn" data-hint={t('hint.wizardBack')} onClick={() => move(at - 1)}>{t('wizard.back')}</button>}
          {(at < steps.length - 1 || subject) && <button type="button" className="btn" data-testid="wizard-skip" data-hint={t(step === 'password' ? 'hint.wizardSkipPassword' : at < steps.length - 1 ? 'hint.wizardSkip' : 'hint.wizardSkipRun')} disabled={busy} onClick={() => void skip()}>{step === 'password' ? t('wizard.skipPassword') : t('wizard.skip')}</button>}
          <button type="button" className="btn btn-primary" {...hint(actionHelp, action)} disabled={busy || (step === 'test' && !subject) || (step !== 'password' && existing.loading && !existing.data)} onClick={next}>{busy ? t('common.loading') : action}</button>
        </>
      )}
    >
      <ol className="steps">{steps.map((s, i) => <li key={s} {...hint(t(`wizardStepHelp.${s}`), t(`wizard.step.${s}`))} aria-current={i === at ? 'step' : undefined} className={i < at ? 'step-done' : undefined}><span aria-hidden="true">{i < at ? <Icon name="check" size={12} /> : i + 1}</span>{t(`wizard.step.${s}`)}</li>)}</ol>
      {error && <Notice tone="danger">{errorText(error)}</Notice>}
      {step === 'password' && (
        <>
          <p>{changed ? t('password.changed') : t('wizard.passwordAbout')}</p>
          <form className="form form-narrow" noValidate onSubmit={(e) => { e.preventDefault(); next(); }}><FormSummary form={password.state} attempted={attempted} /><PasswordFields form={password} /><button type="submit" hidden /></form>
        </>
      )}
      {step === 'endpoint' && existing.loading && !existing.data && <Loading />}
      {step === 'endpoint' && (existing.data || !existing.loading) && (
        <>
          {!saved && endpoints.length > 0 && (
            <div className="field">
              <label htmlFor="wizard-existing" {...hint(t('hint.wizardExisting'), t('wizard.existing'))}>{t('wizard.existing')}</label>
              <select id="wizard-existing" {...hint(t('hint.wizardExisting'), t('wizard.existing'))} value={choice} onChange={(e) => pick(e.target.value)}>{endpoints.map((x) => <option key={x.id} value={x.id}>{x.model ? `${x.name} (${x.model})` : x.name}</option>)}<option value={NEW}>{t('wizard.another')}</option></select>
              <p className="field-help">{t('wizard.existingHelp')}</p>
            </div>
          )}
          {!entering && subject && <EndpointFacts subject={subject} />}
          {entering && <><p>{t('wizard.endpointAbout')}</p>
          <form className="form" noValidate onSubmit={(e) => { e.preventDefault(); next(); }}>
            <FormSummary form={endpoint} attempted={attempted} />
            {/* The key comes before the model, because the list of models may need it. */}
            {part(['tenantId', 'provider', 'endpoint'], endpoint)}
            <FieldGrid specs={keySpecs} form={keyForm} />
            {part(['model', 'name'], endpoint)}
            <button type="submit" hidden />
          </form></>}
        </>
      )}
      {step === 'test' && (
        <>
          <p>{subject ? t('wizard.testAbout', { name: subject.name }) : t('wizard.noEndpoint')}</p>
          {subject && <EndpointFacts subject={subject} />}
          {result && <TestResult result={result} />}
        </>
      )}
      {step === 'run' && <><p>{subject ? t('wizard.runAbout', { name: subject.name }) : t('wizard.noEndpoint')}</p>{subject && <EndpointFacts subject={subject} />}</>}
    </Modal>
  );
}

/** What the wizard goes on with. */
function EndpointFacts({ subject }: { subject: Subject }) {
  const { label } = useText();
  return (
    <dl className="record endpoint-facts">
      {(['name', 'provider', 'endpoint', 'model'] as const).map((name) => <div key={name} {...fieldHint(name)}><dt>{label('field', name)}</dt><dd className="wrap-anywhere"><FieldValue name={name} value={subject[name]} /></dd></div>)}
    </dl>
  );
}

/** What a connection test measured. Values that an endpoint does not report are left out. */
function TestFacts({ result }: { result: SubjectTestResponse }) {
  const { label } = useText();
  const names = (['durationMs', 'firstOutputMs', 'outputTokensPerSecond', 'inputTokens', 'outputTokens', 'reasoningTokens'] as const).filter((n) => result[n] !== null && result[n] !== undefined);
  return (
    <dl className="test-facts">
      {names.map((n) => <div key={n} {...fieldHint(n)}><dt>{label('field', n)}</dt><dd><FieldValue name={n} value={result[n]} /></dd></div>)}
      {result.toolCalling && <div {...fieldHint('toolCalling')}><dt>{label('field', 'toolCalling')}</dt><dd>{label('toolCalling', result.toolCalling)}</dd></div>}
    </dl>
  );
}

/** Outcome of a connection test, with the model's reply as plain text. */
export function TestResult({ result }: { result: SubjectTestResponse }) {
  const { t, label } = useText();
  return (
    <div className="stack-sm">
      <Notice tone={result.succeeded ? 'success' : 'danger'}>
        {result.succeeded ? t('subject.testOk', { model: result.servedModel ?? '', time: formatDuration(result.durationMs) }) : <>{label('error', result.errorCode)}. <span dir="auto">{result.message}</span></>}
      </Notice>
      {result.succeeded && <TestFacts result={result} />}
      {result.reply && <p className="muted small">{t('subject.testReply')}</p>}
      {result.reply && <blockquote className="reply" dir="auto">{result.reply}</blockquote>}
      {result.warnings.map((w) => <Notice key={w} tone="warning"><span dir="auto">{w}</span></Notice>)}
    </div>
  );
}
