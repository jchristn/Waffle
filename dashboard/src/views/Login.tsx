import { useCallback, useMemo, useState } from 'react';
import { Field, FormSummary, useForm, type FieldSpec } from '../components/Form.tsx';
import Icon from '../components/Icon.tsx';
import LanguageSelector from '../components/LanguageSelector.tsx';
import { ErrorState, Notice } from '../components/States.tsx';
import { toApiError } from '../api/errors.ts';
import { useSession } from '../context/SessionContext.tsx';
import { useTheme } from '../context/ThemeContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import { useText } from '../i18n/useText.ts';

/** What a new server accepts. Shown on purpose while it works: nothing requires changing it. */
const DEFAULT_EMAIL = 'admin@waffle';
const DEFAULT_PASSWORD = 'password';

export default function Login() {
  const { t, label } = useText();
  const { api, signIn, expired, restoreError, retryRestore } = useSession();
  const { theme, toggle } = useTheme();
  // A server that cannot tell shows nothing: an offer that does not work is worse than none.
  const { data: options } = useRemote(useCallback((signal: AbortSignal) => api.signInOptions(signal), [api]));
  const [busy, setBusy] = useState(false);
  const [attempted, setAttempted] = useState(false);
  const [needTenant, setNeedTenant] = useState(false);
  const specs = useMemo<FieldSpec[]>(() => [
    { name: 'email', label: label('field', 'email'), type: 'text', format: 'email', required: true, maxLength: 256, autoComplete: 'username' },
    { name: 'password', label: label('field', 'password'), type: 'password', required: true, maxLength: 1024, autoComplete: 'current-password' },
    { name: 'tenantId', label: label('field', 'tenantId'), type: 'text', format: 'id', required: true, maxLength: 64, visible: () => needTenant, help: t('login.tenantHelp') },
  ], [t, label, needTenant]);
  const form = useForm(specs);

  const submit = async () => {
    setAttempted(true);
    const values = form.submit();
    if (!values) return;
    setBusy(true);
    try { await signIn(values); }
    catch (e) {
      const error = toApiError(e);
      if (error.code === 'tenantRequired') setNeedTenant(true);
      form.setServerError(error);
    } finally { setBusy(false); }
  };

  return (
    <main className="login">
      <div className="login-card">
        <div className="login-brand"><img src="/logo.png" alt="" width={64} height={64} /><h1>Waffle</h1><p className="muted">{t('login.about')}</p></div>
        {restoreError ? <ErrorState error={restoreError} onRetry={retryRestore} /> : (
          <form className="form" noValidate onSubmit={(e) => { e.preventDefault(); void submit(); }}>
            {expired && !attempted && <Notice>{t('login.expired')}</Notice>}
            <FormSummary form={form} attempted={attempted} />
            {specs.map((s) => <Field key={s.name} spec={s} form={form} />)}
            <button type="submit" className="btn btn-primary" disabled={busy}>{busy ? t('login.signingIn') : t('login.signIn')}</button>
            {options?.defaultSignIn && <div className="login-default" data-testid="default-sign-in">
              <div className="small muted">{t('login.default')}</div>
              <div className="row spread">
                <code className="ltr">{DEFAULT_EMAIL} / {DEFAULT_PASSWORD}</code>
                <button type="button" className="btn btn-small" onClick={() => { form.set('email', DEFAULT_EMAIL); form.set('password', DEFAULT_PASSWORD); }}>{t('login.fill')}</button>
              </div>
            </div>}
          </form>
        )}
        <div className="login-foot">
          <LanguageSelector id="login-language" />
          <span className="chip ltr" title={t('shell.server')}><span>{window.location.host}</span></span>
          <button type="button" className="icon-btn" onClick={toggle} aria-label={theme === 'dark' ? t('shell.light') : t('shell.dark')}><Icon name={theme === 'dark' ? 'sun' : 'moon'} size={18} /></button>
        </div>
      </div>
    </main>
  );
}
