import { useMemo, useState } from 'react';
import Modal from './Modal.tsx';
import PasswordFields, { usePasswordForm } from './PasswordFields.tsx';
import { FormSummary } from './Form.tsx';
import { toApiError } from '../api/errors.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useText } from '../i18n/useText.ts';

/** Voluntary password change from the user menu. */
export default function PasswordDialog({ onClose }: { onClose: () => void }) {
  const { t } = useText();
  const { api } = useSession();
  const { notify } = useFeedback();
  const form = usePasswordForm();
  const [busy, setBusy] = useState(false);
  const [attempted, setAttempted] = useState(false);
  const formId = useMemo(() => 'password-form', []);
  const save = async () => {
    setAttempted(true);
    const body = form.submit();
    if (!body) return;
    setBusy(true);
    try { await api.changePassword(body); notify('success', t('password.changed')); onClose(); }
    catch (e) { form.state.setServerError(toApiError(e)); }
    finally { setBusy(false); }
  };
  return (
    <Modal title={t('password.title')} subtitle={t('password.about')} size="small" onClose={onClose} footer={<><button type="button" className="btn" data-hint={t('hint.cancel')} onClick={onClose}>{t('common.cancel')}</button><button type="submit" form={formId} className="btn btn-primary" data-hint={t('hint.savePassword')} disabled={busy}>{t('common.save')}</button></>}>
      <form id={formId} className="form" noValidate onSubmit={(e) => { e.preventDefault(); void save(); }}>
        <FormSummary form={form.state} attempted={attempted} />
        <PasswordFields form={form} />
      </form>
    </Modal>
  );
}
