/** A changing value inside a text: `{{name}}`. Names have letters, digits and underscores, as the loader of suites reads them. */
const MARK = /\{\{\s*([A-Za-z0-9_]+)\s*\}\}/g;
/** Whether a text can be the name of a changing value. */
export const isValueName = (text: string): boolean => /^[A-Za-z0-9_]{1,64}$/.test(text);

export interface Piece { /** The text, or the name of the value. */ text: string; value: boolean }

/** A text in pieces: plain parts and changing values, in order. */
export function piecesOf(text: string): Piece[] {
  const pieces: Piece[] = [];
  let at = 0;
  for (const m of text.matchAll(MARK)) {
    if (m.index > at) pieces.push({ text: text.slice(at, m.index), value: false });
    pieces.push({ text: m[1]!, value: true });
    at = m.index + m[0].length;
  }
  if (at < text.length) pieces.push({ text: text.slice(at), value: false });
  return pieces;
}

export const markOf = (name: string): string => `{{${name}}}`;

/** Names of the values that a text uses, each once. */
export function namesIn(text: string | null | undefined): string[] {
  return [...new Set([...(text ?? '').matchAll(MARK)].map((m) => m[1]!))];
}

/** Every text inside a value of any shape, also keys of maps such as file names. */
export function textsIn(value: unknown): string[] {
  if (typeof value === 'string') return [value];
  if (Array.isArray(value)) return value.flatMap(textsIn);
  return value !== null && typeof value === 'object' ? Object.entries(value).flatMap(([k, v]) => [k, ...textsIn(v)]) : [];
}

/** The same value with another name for one changing value in every text. */
export function renameValue<T>(value: T, from: string, to: string): T {
  const change = (text: string) => text.replace(MARK, (all, name: string) => (name === from ? markOf(to) : all));
  const walk = (v: unknown): unknown => (typeof v === 'string' ? change(v) : Array.isArray(v) ? v.map(walk) : v !== null && typeof v === 'object' ? Object.fromEntries(Object.entries(v).map(([k, x]) => [k, walk(x)])) : v);
  return walk(value) as T;
}

/** Fills in values, as a run does. Unknown names stay. */
export function fillValues(text: string, values: Readonly<Record<string, string>>): string {
  return text.replace(MARK, (all, name: string) => values[name] ?? all);
}
