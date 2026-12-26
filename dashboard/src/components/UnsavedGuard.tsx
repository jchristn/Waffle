import { useEffect } from 'react';
import { useBlocker } from 'react-router-dom';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { dropUnsaved, hasUnsaved } from '../hooks/useUnsaved.ts';
import { useText } from '../i18n/useText.ts';

/** Asks before input is lost: on every way to another page, back and forward included, and when the tab closes. Once in the app. */
export default function UnsavedGuard() {
  const { t } = useText();
  const { confirm } = useFeedback();
  // Another tab or filter of the same page keeps its forms.
  const blocker = useBlocker(({ currentLocation, nextLocation }) => currentLocation.pathname !== nextLocation.pathname && hasUnsaved());
  useEffect(() => {
    if (blocker.state !== 'blocked') return undefined;
    let gone = false;
    void confirm({ title: t('resource.discardTitle'), message: t('resource.discardBody'), action: t('resource.discard'), danger: true }).then((ok) => { if (!gone) { if (ok) { dropUnsaved(); blocker.proceed(); } else blocker.reset(); } });
    return () => { gone = true; };
    // Each attempt to leave has a blocker of its own. Its state alone can stay the same from one attempt to the next.
  }, [blocker, confirm, t]);
  useEffect(() => {
    const ask = (e: BeforeUnloadEvent) => { if (hasUnsaved()) e.preventDefault(); };
    window.addEventListener('beforeunload', ask);
    return () => window.removeEventListener('beforeunload', ask);
  }, []);
  return null;
}
