/** Everything the application knows about a language. Adding one needs an entry here and a catalog file. */
export interface LocaleMeta {
  /** Canonical BCP 47 code. Also the catalog file name. */
  code: string;
  englishName: string;
  /** The language's own name, shown in the selector. */
  nativeName: string;
  dir: 'ltr' | 'rtl';
  /** Tag given to Intl. Defaults to `code`. */
  intl?: string;
  /** Other tags that select this language, in lower case. */
  aliases: readonly string[];
  /** Fonts that must come first for this script. */
  fonts?: string;
  /** Generated from English to test layout. Hidden from the selector unless active. */
  pseudo?: boolean;
}

export const LOCALE_STORAGE_KEY = 'waffle.locale';
export const DEFAULT_LOCALE = 'en';

export const LOCALES: readonly LocaleMeta[] = [
  { code: 'en', englishName: 'English', nativeName: 'English', dir: 'ltr', aliases: [] },
  { code: 'es', englishName: 'Spanish', nativeName: 'Español', dir: 'ltr', aliases: [] },
  { code: 'pt-BR', englishName: 'Portuguese (Brazil)', nativeName: 'Português (Brasil)', dir: 'ltr', aliases: ['pt'] },
  { code: 'fr', englishName: 'French', nativeName: 'Français', dir: 'ltr', aliases: [] },
  { code: 'it', englishName: 'Italian', nativeName: 'Italiano', dir: 'ltr', aliases: [] },
  { code: 'de', englishName: 'German', nativeName: 'Deutsch', dir: 'ltr', aliases: [] },
  {
    code: 'zh-Hans', englishName: 'Chinese (Simplified)', nativeName: '简体中文', dir: 'ltr', aliases: ['zh', 'zh-cn', 'zh-sg', 'cmn'],
    fonts: "'PingFang SC', 'Hiragino Sans GB', 'Microsoft YaHei', 'Noto Sans SC', 'Noto Sans CJK SC'",
  },
  {
    code: 'ar', englishName: 'Arabic', nativeName: 'العربية', dir: 'rtl', aliases: [],
    fonts: "'SF Arabic', 'Geeza Pro', 'Noto Sans Arabic', 'Segoe UI', Tahoma",
  },
  { code: 'ru', englishName: 'Russian', nativeName: 'Русский', dir: 'ltr', aliases: [] },
  { code: 'ms', englishName: 'Malay', nativeName: 'Bahasa Melayu', dir: 'ltr', aliases: [] },
  {
    code: 'hi', englishName: 'Hindi', nativeName: 'हिन्दी', dir: 'ltr', aliases: [],
    fonts: "'Kohinoor Devanagari', 'Noto Sans Devanagari', 'Nirmala UI', Mangal",
  },
  {
    code: 'ja', englishName: 'Japanese', nativeName: '日本語', dir: 'ltr', aliases: ['kanji'],
    fonts: "'Hiragino Sans', 'Hiragino Kaku Gothic ProN', 'Yu Gothic', Meiryo, 'Noto Sans JP', 'Noto Sans CJK JP'",
  },
  { code: 'en-XA', englishName: 'Pseudo (expanded)', nativeName: 'Ƥšéüðö', dir: 'ltr', intl: 'en', aliases: [], pseudo: true },
  { code: 'ar-XB', englishName: 'Pseudo (right to left)', nativeName: 'Pseudo RTL', dir: 'rtl', intl: 'ar', aliases: [], pseudo: true },
];

const LOOKUP: ReadonlyMap<string, LocaleMeta> = new Map(
  LOCALES.flatMap((l) => [l.code.toLowerCase(), ...l.aliases].map((key): [string, LocaleMeta] => [key, l])),
);

/** The supported locale for any language tag, or null. Subtags are dropped from the end: `es-AR` gives `es`. */
export function matchLocale(input: string | null | undefined): LocaleMeta | null {
  if (!input) return null;
  const parts = input.replaceAll('_', '-').toLowerCase().split('-');
  while (parts.length > 0) {
    const hit = LOOKUP.get(parts.join('-'));
    if (hit) return hit;
    parts.pop();
  }
  return null;
}

/** Metadata for a locale, falling back to English. */
export function localeMeta(input: string | null | undefined): LocaleMeta {
  return matchLocale(input) ?? LOCALES[0]!;
}

/** Languages offered in the selector: the real ones, and a pseudo-locale only while it is active. */
export function selectableLocales(active: string): readonly LocaleMeta[] {
  return LOCALES.filter((l) => !l.pseudo || l.code === active);
}
