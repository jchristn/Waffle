import i18next, { type FormatterModule } from 'i18next';
import { initReactI18next } from 'react-i18next';
import { DEFAULT_LOCALE, LOCALE_STORAGE_KEY, localeMeta, matchLocale } from './localeRegistry.ts';
import { formatNumber } from './formatters.ts';
import { ENGLISH, loadCatalog } from './resources.ts';

const NAMESPACE = 'translation';

/** A bare number in a sentence is a count and is written as the language writes numbers. Texts such as ids are passed as strings. */
const COUNTS: FormatterModule = {
  type: 'formatter',
  init: () => undefined,
  add: () => undefined,
  addCached: () => undefined,
  format: (value: unknown) => (typeof value === 'number' ? formatNumber(value) : (value as string)),
};

function readStored(): string | null {
  try { return localStorage.getItem(LOCALE_STORAGE_KEY); } catch { return null; }
}

function store(code: string): void {
  try { localStorage.setItem(LOCALE_STORAGE_KEY, code); } catch { /* Private browsing: the choice lasts for this page. */ }
}

/** Order: `?lang=`, the saved choice, the browser's languages, then English. */
export function resolveInitialLocale(search: string, stored: string | null, browser: readonly string[]): string {
  const candidates = [new URLSearchParams(search).get('lang'), stored, ...browser];
  for (const candidate of candidates) {
    const meta = matchLocale(candidate);
    if (meta) return meta.code;
  }
  return DEFAULT_LOCALE;
}

function syncDocument(code: string): void {
  const meta = localeMeta(code);
  const root = document.documentElement;
  root.lang = meta.code;
  root.dir = meta.dir;
  if (meta.fonts) root.style.setProperty('--font-script', meta.fonts);
  else root.style.removeProperty('--font-script');
}

/** The active locale code. */
export function activeLocale(): string {
  return localeMeta(i18next.language).code;
}

/** Load a language, switch to it and remember it. The page is not reloaded. */
export async function setActiveLocale(code: string): Promise<void> {
  const meta = localeMeta(code);
  if (!i18next.hasResourceBundle(meta.code, NAMESPACE)) {
    i18next.addResourceBundle(meta.code, NAMESPACE, await loadCatalog(meta.code));
  }
  await i18next.changeLanguage(meta.code);
  syncDocument(meta.code);
  store(meta.code);
}

/** Start translation. `main.tsx` waits for this, so the first paint is already in the right language. */
export async function startI18n(locale?: string): Promise<void> {
  if (!i18next.isInitialized) {
    await i18next.use(COUNTS).use(initReactI18next).init({
      lng: DEFAULT_LOCALE,
      fallbackLng: DEFAULT_LOCALE,
      resources: { [DEFAULT_LOCALE]: { [NAMESPACE]: ENGLISH } },
      keySeparator: false,
      nsSeparator: false,
      returnNull: false,
      interpolation: { escapeValue: false, alwaysFormat: true },
      react: { useSuspense: false },
    });
  }
  const code = locale ?? resolveInitialLocale(window.location.search, readStored(), navigator.languages ?? [navigator.language]);
  try {
    await setActiveLocale(code);
  } catch {
    // The catalog could not be fetched. English is bundled, so the page still works.
    await i18next.changeLanguage(DEFAULT_LOCALE);
    syncDocument(DEFAULT_LOCALE);
  }
}

export default i18next;
