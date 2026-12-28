import i18next from '../i18n/index.ts';
import { formatList, formatNumber, formatPercent } from '../i18n/formatters.ts';
import { sentencesOf, type Part, type Sentence } from './sentences.ts';
import type { DraftCheck, DraftGrader } from './draft.ts';

function partText(part: Part): string | number {
  if (typeof part === 'string') return part;
  if (typeof part === 'number') return formatNumber(part, 10);
  if ('quote' in part) return i18next.t('checkText.quoted', { text: part.quote });
  if ('and' in part) return formatList(part.and.map((x) => String(partText(x))));
  if ('or' in part) return formatList(part.or.map((x) => String(partText(x))), 'disjunction');
  if ('percent' in part) return formatPercent(part.percent, 6);
  if ('say' in part) return speak(part.say);
  // A phrase list of the suite itself has no name of ours.
  const key = `${part.word}.${part.value}`;
  return i18next.exists(key) ? i18next.t(key) : i18next.t('checkText.quoted', { text: part.value });
}

/** A sentence in the language of the person. */
export function speak(sentence: Sentence): string {
  const parts = Object.fromEntries(Object.entries(sentence.parts).map(([name, part]) => [name, name === 'count' ? (part as number) : partText(part)]));
  return i18next.t(`checkText.${sentence.key}`, parts);
}

/** All that a check asks for, in words. */
export const speakCheck = (grader: Pick<DraftGrader, 'type' | 'allowFence'>, check: DraftCheck | null): string[] => sentencesOf(grader, check).map(speak);
