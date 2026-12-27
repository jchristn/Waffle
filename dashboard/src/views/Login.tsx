import { useCallback, useState } from 'react';
import Icon from '../components/Icon.tsx';
import LanguageSelector from '../components/LanguageSelector.tsx';
import SignInForm from '../components/SignInForm.tsx';
import { ErrorState, Notice } from '../components/States.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useTheme } from '../context/ThemeContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

export default function Login() {
  const { t } = useText();
  const { api, expired, restoreError, retryRestore } = useSession();
  const { theme, toggle } = useTheme();
  // A server that cannot tell shows nothing: an offer that does not work is worse than none.
  const { data: options } = useRemote(useCallback((signal: AbortSignal) => api.signInOptions(signal), [api]));
  const [attempted, setAttempted] = useState(false);
  return (
    <main className="login">
      <div className="login-card">
        <div className="login-brand"><img src="/logo.png" alt="" width={64} height={64} /><h1 data-hint={t('hint.appName')}>Waffle</h1><p className="muted">{t('login.about')}</p></div>
        {restoreError ? <ErrorState error={restoreError} onRetry={retryRestore} /> : <SignInForm offerDefault={options?.defaultSignIn === true} onAttempt={() => setAttempted(true)} note={expired && !attempted && <Notice>{t('login.expired')}</Notice>} />}
        <div className="login-foot">
          <LanguageSelector id="login-language" />
          <span className="chip ltr" {...hint(t('hint.host'), t('shell.server'))}><span>{window.location.host}</span></span>
          <button type="button" className="icon-btn" onClick={toggle} aria-label={theme === 'dark' ? t('shell.light') : t('shell.dark')} {...hint(t('hint.theme'), theme === 'dark' ? t('shell.light') : t('shell.dark'))}><Icon name={theme === 'dark' ? 'sun' : 'moon'} size={18} /></button>
        </div>
      </div>
    </main>
  );
}
