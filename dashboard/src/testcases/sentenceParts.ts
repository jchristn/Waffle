/** A part of a sentence: a text in quotes, names joined with "and" or "or", another sentence, a word of the catalog, a language, or text that a pattern describes. */
export type Part = string | number | { quote: string } | { and: Part[] } | { or: Part[] } | { say: Sentence } | { word: string; value: string } | { percent: number } | { language: string } | { like: string; most: number };
/** A sentence of the catalog, `checkText.<key>`, with what stands in it. A `count` chooses the plural. */
export interface Sentence { key: string; parts: Readonly<Record<string, Part>> }

export const tell = (key: string, parts: Sentence['parts'] = {}): Sentence => ({ key, parts });
export const quote = (text: string): Part => ({ quote: text });
export const claim = (id: string): Part => ({ word: 'phraseList', value: id });
export const language = (code: string): Part => ({ language: code });
/** Text that fits a pattern, said by examples. A pattern among keywords starts with `re:`. */
export const like = (pattern: string, most = 3): Part => ({ like: pattern, most });
export const asNumber = (value: string): number | null => (value.trim() !== '' && Number.isFinite(Number(value)) ? Number(value) : null);

/** The texts that a keyword stands for: `a|b` is one of several. */
export const alternatives = (value: string): string[] => value.split('|').map((x) => x.trim()).filter((x) => x !== '');
export const isPattern = (value: string): boolean => value.startsWith('re:');

/** A keyword as the graders read it: `a|b` is one of several texts, `re:` starts a pattern. */
export function keyword(value: string): Part {
  if (isPattern(value)) return like(value);
  const choices = alternatives(value);
  return choices.length > 1 ? { say: tell('oneOf', { texts: { or: choices.map(quote) } }) } : quote(value);
}
/** Several keywords. Either of them is enough with "or", so their alternatives join the same list. */
export const keywords = (items: readonly string[], how: 'and' | 'or' = 'and'): Part => (how === 'and' ? { and: items.map(keyword) } : { or: items.flatMap((x) => (isPattern(x) ? [like(x, 2)] : alternatives(x).map(quote))) });
