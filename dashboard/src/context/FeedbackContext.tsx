import { createContext, useCallback, useContext, useMemo, useRef, useState, type ReactNode } from 'react';
import ConfirmDialog, { type ConfirmRequest } from '../components/ConfirmDialog.tsx';
import Icon from '../components/Icon.tsx';
import { toApiError } from '../api/errors.ts';
import { errorText } from '../utils/errorText.ts';
import { useText } from '../i18n/useText.ts';

type Tone = 'success' | 'error' | 'info';
interface Toast { id: number; tone: Tone; message: string }

interface FeedbackValue {
  notify: (tone: Tone, message: string) => void;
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
  const notify = useCallback((tone: Tone, message: string) => {
    const id = nextId.current++;
    setToasts((list) => [...list.slice(-3), { id, tone, message }]);
    // Errors stay until dismissed, so they can be read and copied.
    if (tone !== 'error') setTimeout(() => dismiss(id), LIFETIME_MS);
  }, [dismiss]);
  const notifyError = useCallback((error: unknown) => notify('error', errorText(toApiError(error))), [notify]);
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

  const value = useMemo(() => ({ notify, notifyError, confirm, clear }), [notify, notifyError, confirm, clear]);
  return (
    <FeedbackContext.Provider value={value}>
      {children}
      {question && <ConfirmDialog request={question} onAnswer={finish} />}
      <div className="toasts" role="region" aria-label={t('common.notifications')} aria-live="polite">
        {toasts.map((toast) => (
          <div key={toast.id} className={`toast toast-${toast.tone}`} role={toast.tone === 'error' ? 'alert' : 'status'}>
            <Icon name={toast.tone === 'success' ? 'check' : toast.tone === 'error' ? 'alert' : 'info'} />
            <span className="wrap-anywhere">{toast.message}</span>
            <button type="button" className="icon-btn icon-btn-sm" onClick={() => dismiss(toast.id)} aria-label={t('common.dismiss')}><Icon name="close" size={14} /></button>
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
