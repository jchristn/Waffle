import { createContext, useCallback, useContext, useMemo, useRef, useState, type ReactNode } from 'react';
import ConfirmDialog, { type ConfirmRequest } from '../components/ConfirmDialog.tsx';
import Icon, { type IconName } from '../components/Icon.tsx';
import { toApiError } from '../api/errors.ts';
import { errorText } from '../utils/errorText.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

type Tone = 'success' | 'error' | 'info';
/** A button in a message, such as Download. Such a message stays until it is used or dismissed. */
export interface ToastAction { label: string; /** What the button does. */ hint: string; icon?: IconName; onSelect: () => void }
interface Toast { id: number; tone: Tone; message: string; action?: ToastAction }

interface FeedbackValue {
  /** Shows a message and returns its number, for `dismiss`. */
  notify: (tone: Tone, message: string, action?: ToastAction) => number;
  dismiss: (id: number) => void;
  /** Show a failed call as a message. */
  notifyError: (error: unknown) => void;
  /** Ask before a destructive action. Resolves false when dismissed. */
  confirm: (request: ConfirmRequest) => Promise<boolean>;
  /** Drop every message and answer an open question with no. For another person at the same screen. */
  clear: () => void;
}

const FeedbackContext = createContext<FeedbackValue | null>(null);
const LIFETIME_MS = 6000;

export function FeedbackProvider({ children }: { children: ReactNode }) {
  const { t } = useText();
  const [toasts, setToasts] = useState<Toast[]>([]);
  const [question, setQuestion] = useState<ConfirmRequest | null>(null);
  const answer = useRef<((ok: boolean) => void) | null>(null);
  const nextId = useRef(1);

  const dismiss = useCallback((id: number) => setToasts((list) => list.filter((x) => x.id !== id)), []);
  const notify = useCallback((tone: Tone, message: string, action?: ToastAction) => {
    const id = nextId.current++;
    setToasts((list) => [...list.slice(-3), { id, tone, message, action }]);
    // Errors stay until dismissed, so they can be read and copied.
    if (tone !== 'error' && !action) setTimeout(() => dismiss(id), LIFETIME_MS);
    return id;
  }, [dismiss]);
  const notifyError = useCallback((error: unknown) => { notify('error', errorText(toApiError(error))); }, [notify]);
  const confirm = useCallback((request: ConfirmRequest) => new Promise<boolean>((resolve) => {
    answer.current?.(false);
    answer.current = resolve;
    setQuestion(request);
  }), []);
  const finish = useCallback((ok: boolean) => {
    answer.current?.(ok);
    answer.current = null;
    setQuestion(null);
  }, []);

  const clear = useCallback(() => { finish(false); setToasts([]); }, [finish]);

  const value = useMemo(() => ({ notify, dismiss, notifyError, confirm, clear }), [notify, dismiss, notifyError, confirm, clear]);
  return (
    <FeedbackContext.Provider value={value}>
      {children}
      {question && <ConfirmDialog request={question} onAnswer={finish} />}
      <div className="toasts" role="region" aria-label={t('common.notifications')} aria-live="polite">
        {toasts.map((toast) => (
          <div key={toast.id} className={`toast toast-${toast.tone}`} role={toast.tone === 'error' ? 'alert' : 'status'}>
            <Icon name={toast.tone === 'success' ? 'check' : toast.tone === 'error' ? 'alert' : 'info'} />
            <span className="wrap-anywhere">{toast.message}</span>
            {toast.action && <button type="button" className="btn btn-small" {...hint(toast.action.hint, toast.action.label)} onClick={toast.action.onSelect}>{toast.action.icon && <Icon name={toast.action.icon} size={13} />}{toast.action.label}</button>}
            <button type="button" className="icon-btn icon-btn-sm" onClick={() => dismiss(toast.id)} aria-label={t('common.dismiss')} {...hint(t('hint.toastDismiss'), t('common.dismiss'))}><Icon name="close" size={14} /></button>
          </div>
        ))}
      </div>
    </FeedbackContext.Provider>
  );
}

export function useFeedback(): FeedbackValue {
  const value = useContext(FeedbackContext);
  if (!value) throw new Error('useFeedback needs a FeedbackProvider.');
  return value;
}
