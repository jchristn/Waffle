import i18next from '../i18n/index.ts';
import { formatLanguage, formatList, formatNumber, formatPercent } from '../i18n/formatters.ts';
import { examplesOf, type PatternBook } from './patterns.ts';
import type { Part, Sentence } from './sentenceParts.ts';
import { sentencesOf } from './sentences.ts';
import type { DraftCheck, DraftGrader } from './draft.ts';

const EMPTY: PatternBook = new Map();

const similar = (texts: readonly string[]): string => i18next.t('checkText.like', { texts: formatList([...new Set(texts)].map((text) => i18next.t('checkText.quoted', { text })), 'disjunction') });

/** Text that fits a pattern, said by examples. Nobody has to read the pattern itself. */
export function likeText(book: PatternBook, pattern: string, most = 3): string {
  const texts = examplesOf(book, pattern, most);
  return texts.length === 0 ? i18next.t('checkText.somePattern') : similar(texts);
}

/** Entries of a list of which one is enough. The examples of all its patterns come last, in one phrase. */
function joined(parts: readonly Part[], book: PatternBook): string[] {
  const texts: string[] = [], examples: string[] = [];
  for (const x of parts) {
    const found = typeof x === 'object' && 'like' in x ? examplesOf(book, x.like, x.most) : [];
    if (found.length > 0) examples.push(...found); else texts.push(String(partText(x, book)));
  }
  return examples.length === 0 ? texts : [...new Set(texts), similar(examples)];
}

/** A sentence of a grader with examples in the place of the patterns in it. */
export function withoutPatterns(text: string, patterns: Iterable<string>, book: PatternBook): string {
  let result = text;
  for (const pattern of [...patterns].sort((a, b) => b.length - a.length)) {
    const source = pattern.replace(/^re:/, '');
    // A short pattern such as `a` is found in ordinary words too, so it has to stand between slashes.
    if (source !== '') for (const form of [`/${source}/`, ...(source.length > 3 && /[\\^$*+?|()[\]{}]/.test(source) ? [source] : [])]) result = result.split(form).join(likeText(book, pattern));
  }
  return result;
}

function partText(part: Part, book: PatternBook): string | number {
  if (typeof part === 'string') return part;
  if (typeof part === 'number') return formatNumber(part, 10);
  if ('quote' in part) return i18next.t('checkText.quoted', { text: part.quote });
  if ('and' in part) return formatList(part.and.map((x) => String(partText(x, book))));
  if ('or' in part) return formatList(joined(part.or, book), 'disjunction');
  if ('percent' in part) return formatPercent(part.percent, 6);
  if ('say' in part) return speak(part.say, book);
  if ('language' in part) return formatLanguage(part.language);
  if ('like' in part) return likeText(book, part.like, part.most);
  // A phrase list of the suite itself has no name of ours.
  const key = `${part.word}.${part.value}`;
  return i18next.exists(key) ? i18next.t(key) : i18next.t('checkText.quoted', { text: part.value });
}

/** A sentence in the language of the person. */
export function speak(sentence: Sentence, book: PatternBook = EMPTY): string {
  const parts = Object.fromEntries(Object.entries(sentence.parts).map(([name, part]) => [name, name === 'count' ? (part as number) : partText(part, book)]));
  return i18next.t(`checkText.${sentence.key}`, parts);
}

/** All that a check asks for, in words. */
export const speakCheck = (grader: Pick<DraftGrader, 'type' | 'allowFence'>, check: DraftCheck | null, book: PatternBook = EMPTY): string[] => sentencesOf(grader, check).map((s) => speak(s, book));
