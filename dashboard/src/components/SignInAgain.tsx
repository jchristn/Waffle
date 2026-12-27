import { useLayoutEffect } from 'react';
import Modal from './Modal.tsx';
import SignInForm from './SignInForm.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useText } from '../i18n/useText.ts';

/**
 * Signing in over the open page after a session ended, so what was typed there stays. The page is hidden, not only covered:
 * whoever sits down here now may be someone else.
 */
export default function SignInAgain() {
  const { t } = useText();
  const { identity, signOut } = useSession();
  useLayoutEffect(() => {
    document.documentElement.dataset.locked = 'true';
    return () => { delete document.documentElement.dataset.locked; };
  }, []);
  return (
    <Modal title={t('login.againTitle')} about={t('login.againAbout')} size="small" blocking className="backdrop-lock" onClose={() => undefined}>
      <SignInForm
        email={identity?.user.email}
        tenantId={identity?.tenant.id}
        note={<p>{t('login.againAbout')}</p>}
        extra={<><button type="button" className="btn" data-hint={t('login.leaveHelp')} onClick={() => void signOut()}>{t('login.leave')}</button><p className="field-help">{t('login.leaveHelp')}</p></>}
      />
    </Modal>
  );
}
