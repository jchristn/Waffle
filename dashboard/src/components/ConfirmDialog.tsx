import Modal from './Modal.tsx';
import { useText } from '../i18n/useText.ts';

export interface ConfirmRequest {
  title: string;
  message: string;
  /** Text of the button that goes ahead. It names the action, such as "Delete run". */
  action: string;
  danger?: boolean;
}

export default function ConfirmDialog({ request, onAnswer }: { request: ConfirmRequest; onAnswer: (ok: boolean) => void }) {
  const { t } = useText();
  return (
    <Modal
      title={request.title}
      size="small"
      role="alertdialog"
      onClose={() => onAnswer(false)}
      footer={
        <>
          <button type="button" className="btn" data-autofocus onClick={() => onAnswer(false)}>{t('common.cancel')}</button>
          <button type="button" className={`btn ${request.danger ? 'btn-danger' : 'btn-primary'}`} onClick={() => onAnswer(true)}>{request.action}</button>
        </>
      }
    >
      <p className="wrap-anywhere pre-line">{request.message}</p>
    </Modal>
  );
}
