import type { Catalog } from './resources.ts';

const FROM = 'abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ';
const TO = 'áƀçðéƒĝĥíĵķĺɱñóþǫŕšţúṽŵẋýžÁƁÇÐÉƑĜĤÍĴĶĹṀÑÓÞǪŔŠŢÚṼŴẊÝŽ';
const ACCENTS: ReadonlyMap<string, string> = new Map([...FROM].map((c, i): [string, string] => [c, [...TO][i]!]));
const PLACEHOLDER = /(\{\{[^}]+\}\})/;

/** Accented, bracketed text about 40 percent longer. A clipped or concatenated string is easy to see. */
export function expandText(value: string): string {
  let letters = 0;
  const text = value.split(PLACEHOLDER).map((part) => {
    if (PLACEHOLDER.test(part)) return part;
    letters += part.length;
    return [...part].map((c) => ACCENTS.get(c) ?? c).join('');
  }).join('');
  return `[${text}${'~'.repeat(Math.max(1, Math.round(letters * 0.4)))}]`;
}

/** Text wrapped in right-to-left isolates, so layouts that ignore direction stand out. */
export function mirrorText(value: string): string {
  return `\u2067[${value}]\u2069`;
}

/** Build a pseudo-locale catalog from the English one. */
export function pseudoCatalog(code: string, source: Catalog): Catalog {
  const change = code === 'ar-XB' ? mirrorText : expandText;
  return Object.fromEntries(Object.entries(source).map(([k, v]) => [k, change(v)]));
}
