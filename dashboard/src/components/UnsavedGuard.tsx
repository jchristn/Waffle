import { useEffect } from 'react';
import { useBlocker } from 'react-router-dom';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { hasUnsaved } from '../hooks/useUnsaved.ts';
import { useText } from '../i18n/useText.ts';

/** Asks before input is lost: on every way to another page, back and forward included, and when the tab closes. Once in the app. */
export default function UnsavedGuard() {
  const { t } = useText();
  const { confirm } = useFeedback();
  // Another tab or filter of the same page keeps its forms.
  const blocker = useBlocker(({ currentLocation, nextLocation }) => currentLocation.pathname !== nextLocation.pathname && hasUnsaved());
  const { state, proceed, reset } = blocker;
  useEffect(() => {
    if (state !== 'blocked') return undefined;
    let gone = false;
    void confirm({ title: t('resource.discardTitle'), message: t('resource.discardBody'), action: t('resource.discard'), danger: true }).then((ok) => { if (!gone) { if (ok) proceed?.(); else reset?.(); } });
    return () => { gone = true; };
    // One question for each attempt to leave.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [state]);
  useEffect(() => {
    const ask = (e: BeforeUnloadEvent) => { if (hasUnsaved()) e.preventDefault(); };
    window.addEventListener('beforeunload', ask);
    return () => window.removeEventListener('beforeunload', ask);
  }, []);
  return null;
}
