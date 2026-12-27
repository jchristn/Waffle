import { useState } from 'react';
import { selectableLocales } from '../i18n/localeRegistry.ts';
import { hint } from '../i18n/hints.ts';
import { setActiveLocale } from '../i18n/index.ts';
import { useText } from '../i18n/useText.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';

/** Each language is listed by its own name. The change applies at once and is remembered. */
export default function LanguageSelector({ id }: { id: string }) {
  const { t, locale } = useText();
  const { notify } = useFeedback();
  const [busy, setBusy] = useState(false);
  const change = async (code: string) => {
    setBusy(true);
    try { await setActiveLocale(code); }
    catch { notify('error', t('language.loadFailed')); }
    finally { setBusy(false); }
  };
  return (
    <select id={id} className="language" aria-label={t('language.label')} {...hint(t('hint.language'), t('language.label'))} value={locale} disabled={busy} onChange={(e) => void change(e.target.value)}>
      {selectableLocales(locale).map((l) => <option key={l.code} value={l.code} lang={l.code} dir={l.dir}>{l.nativeName}</option>)}
    </select>
  );
}
