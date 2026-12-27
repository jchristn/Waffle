import { useMemo, useState, type ReactNode } from 'react';
import { Field, FormSummary, useForm, type FieldSpec } from './Form.tsx';
import { toApiError } from '../api/errors.ts';
import { useSession } from '../context/SessionContext.tsx';
import { useText } from '../i18n/useText.ts';

/** What a new server accepts. Shown on purpose while it works: nothing requires changing it. */
const DEFAULT_EMAIL = 'admin@waffle';
const DEFAULT_PASSWORD = 'password';

/** Email, password and, when the server asks for it, the tenant. For the sign-in page and for signing in over an open page. */
export default function SignInForm({ email = '', tenantId = '', offerDefault = false, note, extra, onAttempt }: { email?: string; tenantId?: string; offerDefault?: boolean; note?: ReactNode; extra?: ReactNode; onAttempt?: () => void }) {
  const { t, label } = useText();
  const { signIn } = useSession();
  const [busy, setBusy] = useState(false);
  const [attempted, setAttempted] = useState(false);
  const [needTenant, setNeedTenant] = useState(false);
  const specs = useMemo<FieldSpec[]>(() => [
    { name: 'email', label: label('field', 'email'), type: 'text', format: 'email', required: true, maxLength: 256, autoComplete: 'username' },
    { name: 'password', label: label('field', 'password'), type: 'password', required: true, maxLength: 1024, autoComplete: 'current-password' },
    { name: 'tenantId', label: label('field', 'tenantId'), type: 'text', format: 'id', required: true, maxLength: 64, visible: () => needTenant, help: t('login.tenantHelp') },
  ], [t, label, needTenant]);
  const form = useForm(specs, useMemo(() => ({ email, tenantId }), [email, tenantId]));

  const submit = async () => {
    setAttempted(true);
    onAttempt?.();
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
    <form className="form" noValidate onSubmit={(e) => { e.preventDefault(); void submit(); }}>
      {note}
      <FormSummary form={form} attempted={attempted} />
      {specs.map((s) => <Field key={s.name} spec={s} form={form} />)}
      <button type="submit" className="btn btn-primary" data-hint={t('hint.signIn')} disabled={busy}>{busy ? t('login.signingIn') : t('login.signIn')}</button>
      {extra}
      {offerDefault && (
        <div className="login-default" data-testid="default-sign-in">
          <div className="small muted">{t('login.default')}</div>
          <div className="row spread">
            <code className="ltr" data-hint={t('hint.defaultAccount')}>{DEFAULT_EMAIL} / {DEFAULT_PASSWORD}</code>
            <button type="button" className="btn btn-small" data-hint={t('hint.fillDefault')} onClick={() => { form.set('email', DEFAULT_EMAIL); form.set('password', DEFAULT_PASSWORD); }}>{t('login.fill')}</button>
          </div>
        </div>
      )}
    </form>
  );
}
