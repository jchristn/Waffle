import en from './locales/en.json';
import { DEFAULT_LOCALE, localeMeta } from './localeRegistry.ts';
import { pseudoCatalog } from './pseudo.ts';

/** A flat catalog: full key to text. Plural forms end in _zero, _one, _two, _few, _many or _other. */
export type Catalog = Record<string, string>;

export const ENGLISH: Catalog = en;

// Every other language is its own chunk, fetched when it is first selected.
const LOADERS = import.meta.glob<{ default: Catalog }>(['./locales/*.json', '!./locales/en.json']);

/** Load the catalog of a locale. Rejects when the file cannot be fetched. */
export async function loadCatalog(code: string): Promise<Catalog> {
  const meta = localeMeta(code);
  if (meta.code === DEFAULT_LOCALE) return ENGLISH;
  if (meta.pseudo) return pseudoCatalog(meta.code, ENGLISH);
  const loader = LOADERS[`./locales/${meta.code}.json`];
  if (!loader) throw new Error(`No catalog for ${meta.code}`);
  return (await loader()).default;
}
