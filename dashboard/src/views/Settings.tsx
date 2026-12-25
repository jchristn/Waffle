import { useCallback, useMemo, useState } from 'react';
import Badge, { Tag } from '../components/Badge.tsx';
import Icon from '../components/Icon.tsx';
import LanguageSelector from '../components/LanguageSelector.tsx';
import Modal from '../components/Modal.tsx';
import PageHeader from '../components/PageHeader.tsx';
import PasswordDialog from '../components/PasswordDialog.tsx';
import { ErrorState, Loading, Notice } from '../components/States.tsx';
import { toApiError, type ApiError } from '../api/errors.ts';
import type { SettingInfo, SettingsResponse } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useTheme } from '../context/ThemeContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import { useText } from '../i18n/useText.ts';
import { errorText, fieldErrorText } from '../utils/errorText.ts';
import { validateField, type FieldRules } from '../utils/validate.ts';

export function serverSettingRules(s: SettingInfo): FieldRules {
  if (s.type === 'boolean') return { type: 'select', options: ['true', 'false'] };
  if (s.allowedValues.length > 0) return { type: 'select', options: s.allowedValues };
  if (s.type === 'integer' || s.type === 'number') return { type: 'number', integer: s.type === 'integer', min: s.minimum ?? undefined, max: s.maximum ?? undefined };
  return { type: s.secret ? 'password' : 'text', maxLength: 4000 };
}

export default function Settings() {
  const { t } = useText();
  const { can } = useSession();
  return <><PageHeader page="settings" /><Preferences />{can('systemAdministrator') ? <ServerSettings /> : <Notice>{t('settings.systemOnly')}</Notice>}</>;
}

function Preferences() {
  const { t, label } = useText();
  const { identity } = useSession();
  const { theme, toggle } = useTheme();
  const [password, setPassword] = useState(false);
  return (
    <section className="panel stack-sm">
      <h2>{t('settings.preferences')}</h2>
      <div className="form-grid">
        <div className="field"><label htmlFor="settings-language">{t('language.label')}</label><LanguageSelector id="settings-language" /><p className="field-help">{t('settings.languageHelp')}</p></div>
        <div className="field"><span className="field-title">{t('settings.theme')}</span><div className="segmented" role="group" aria-label={t('settings.theme')}><button type="button" aria-pressed={theme === 'light'} onClick={() => { if (theme !== 'light') toggle(); }}>{t('settings.light')}</button><button type="button" aria-pressed={theme === 'dark'} onClick={() => { if (theme !== 'dark') toggle(); }}>{t('settings.dark')}</button></div></div>
        <div className="field"><span className="field-title">{t('settings.account')}</span><span className="ltr">{identity?.user.email}</span><span className="muted small">{label('role', identity?.role)}</span>{identity?.sessionId && <button type="button" className="btn btn-small" onClick={() => setPassword(true)}>{t('password.title')}</button>}</div>
      </div>
      {password && <PasswordDialog onClose={() => setPassword(false)} />}
    </section>
  );
}

function ServerSettings() {
  const { t } = useText();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.settings(s), [api]));
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading label={t('settings.loading')} />;
  return <SettingsForm key={JSON.stringify(data)} start={data} reload={reload} />;
}

function SettingsForm({ start, reload }: { start: SettingsResponse; reload: () => void }) {
  const { t, label } = useText();
  const { api } = useSession();
  const { notify } = useFeedback();
  const [draft, setDraft] = useState<Record<string, string>>({});
  const [failure, setFailure] = useState<ApiError | null>(null);
  const [busy, setBusy] = useState(false);
  const groups = useMemo(() => [...new Set(start.settings.map((s) => s.group))], [start]);
  const changed = start.settings.filter((s) => draft[s.name] !== undefined && draft[s.name] !== (s.value ?? ''));
  const problems = Object.fromEntries(changed.flatMap((s) => { const p = validateField(draft[s.name], serverSettingRules(s)); return p ? [[s.name, p]] : []; }));
  const save = async () => {
    if (Object.keys(problems).length > 0) return;
    setBusy(true);
    setFailure(null);
    try { await api.saveSettings(Object.fromEntries(changed.map((s) => [s.name, draft[s.name] === '' ? null : draft[s.name]!.trim()]))); notify('success', t('resource.saved')); reload(); } catch (e) { setFailure(toApiError(e)); setBusy(false); }
  };
  return (
    <form className="stack" noValidate onSubmit={(e) => { e.preventDefault(); void save(); }}>
      {start.restartRequired && <Notice tone="warning" action={<RestartButton onBack={reload} />}>{t('settings.restartNeeded')}</Notice>}
      {failure && <Notice tone="danger">{errorText(failure)}</Notice>}
      {groups.map((g) => (
        <fieldset key={g} className="panel">
          <legend>{label('serverGroup', g)}</legend>
          <div className="form-grid">{start.settings.filter((s) => s.group === g).map((s) => <ServerSetting key={s.name} info={s} value={draft[s.name] ?? (s.value ?? '')} problem={problems[s.name] ?? failure?.fields.filter((f) => f.field.endsWith(s.name)).map(fieldErrorText)[0]} onChange={(v) => setDraft((old) => ({ ...old, [s.name]: v }))} />)}</div>
        </fieldset>
      ))}
      <div className="row sticky-actions"><button type="submit" className="btn btn-primary" disabled={busy || changed.length === 0 || Object.keys(problems).length > 0}>{t('common.save')}</button><button type="button" className="btn" disabled={changed.length === 0} onClick={() => setDraft({})}>{t('settings.undo')}</button>{changed.length > 0 && <span className="muted">{t('settings.changed', { count: changed.length })}</span>}<RestartButton onBack={reload} /></div>
    </form>
  );
}

function ServerSetting({ info, value, problem, onChange }: { info: SettingInfo; value: string; problem?: string; onChange: (v: string) => void }) {
  const { t, label } = useText();
  const rules = serverSettingRules(info);
  const id = `setting-${info.name}`;
  const common = { id, 'aria-invalid': problem ? true : undefined, 'aria-describedby': `${id}-help` };
  return (
    <div className="field">
      <label htmlFor={id}><span className="ltr">{info.name}</span></label>
      <div className="row"><Tag>{label('applies', info.applies)}</Tag>{info.pendingRestart && <Badge status="pending" text={t('settings.waiting')} />}{info.overridden && <Tag>{t('settings.overridden')}</Tag>}</div>
      {rules.type === 'select' ? <select {...common} value={value} disabled={info.overridden} onChange={(e) => onChange(e.target.value)}><option value="">{t('settings.default', { value: info.defaultValue ?? '-' })}</option>{rules.options?.map((o) => <option key={o} value={o}>{info.type === 'boolean' ? t(o === 'true' ? 'common.yes' : 'common.no') : o}</option>)}</select>
        : <input {...common} type={info.secret ? 'password' : 'text'} dir="ltr" autoComplete="off" readOnly={info.overridden} value={value} placeholder={info.secret ? (info.isSet ? t('settings.secretSet') : t('settings.secretUnset')) : (info.defaultValue ?? '')} onChange={(e) => onChange(e.target.value)} />}
      <p id={`${id}-help`} className="field-help"><span lang="en">{info.description}</span>{info.overridden && <> {t('settings.overriddenBy')} <code className="ltr">{info.environmentVariable}</code></>}</p>
      {problem && <p className="field-error" role="alert">{problem}</p>}
    </div>
  );
}

const POLL_MS = 1000;
const GIVE_UP_MS = 90000;

/** Restarts the server and waits until another instance answers. */
export function RestartButton({ onBack }: { onBack: () => void }) {
  const { t } = useText();
  const { api } = useSession();
  const { confirm, notify, notifyError } = useFeedback();
  const [phase, setPhase] = useState<'idle' | 'waiting' | 'late'>('idle');
  const restart = async () => {
    if (!(await confirm({ title: t('settings.restartTitle'), message: t('settings.restartBody'), action: t('settings.restart'), danger: true }))) return;
    try {
      const before = (await api.serverInfo()).instanceId;
      await api.restart();
      setPhase('waiting');
      const end = Date.now() + GIVE_UP_MS;
      while (Date.now() < end) {
        await new Promise((done) => { setTimeout(done, POLL_MS); });
        try {
          if ((await api.serverInfo()).instanceId !== before) { setPhase('idle'); notify('success', t('settings.restarted')); onBack(); return; }
        } catch (e) { if (toApiError(e).status === 401) return; /* Not answering yet. */ }
      }
      setPhase('late');
    } catch (e) { setPhase('idle'); notifyError(e); }
  };
  return (
    <>
      <button type="button" className="btn btn-danger" onClick={() => void restart()}><Icon name="refresh" />{t('settings.restart')}</button>
      {phase !== 'idle' && <Modal title={t('settings.restarting')} size="small" blocking={phase === 'waiting'} onClose={() => setPhase('idle')} footer={phase === 'late' ? <button type="button" className="btn" onClick={() => { setPhase('idle'); onBack(); }}>{t('common.close')}</button> : undefined}>{phase === 'waiting' ? <Loading label={t('settings.waitingServer')} /> : <Notice tone="danger">{t('settings.late')}</Notice>}</Modal>}
    </>
  );
}
