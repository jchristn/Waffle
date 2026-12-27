import type { RunEvent, RunMessage } from '../api/types.ts';
import i18next, { activeLocale } from '../i18n/index.ts';
import { localeMeta } from '../i18n/localeRegistry.ts';
import { formatCurrency, formatDuration, formatList, formatNumber, formatOf, formatPercent } from '../i18n/formatters.ts';
import { labelFor } from '../i18n/useText.ts';

type Values = Readonly<Record<string, string>>;

/** Parameters that are the wire value of something with a translated name: parameter to catalog group. */
const GROUPS: Readonly<Record<string, string>> = { confidence: 'confidence', dimension: 'dimension', errorClass: 'errorClass', id: 'dimension', outcome: 'status', reason: 'stepReason', state: 'status', step: 'step' };
/** Parameters that list wire values, separated by commas: parameter to catalog group. Suites are named by their ids. */
const LISTS: Readonly<Record<string, string>> = { dimensions: 'dimension', suites: '', settings: 'field' };
/** Parameters that count something. Codes and names can be digits too, so a number is never guessed from its look. */
const COUNTS: ReadonlySet<string> = new Set(['answers', 'attempt', 'attempts', 'cases', 'compliant', 'configured', 'contents', 'counted', 'dimensions', 'empty', 'errors', 'failed', 'failures', 'few', 'judged', 'left', 'limit', 'maxRetries', 'needed', 'records', 'reported', 'target', 'tasks', 'trial', 'trials', 'value', 'workloads']);

const rightToLeft = (): boolean => localeMeta(activeLocale()).dir === 'rtl';

/** A name inside a right-to-left sentence keeps its own order. */
function isolate(text: string): string {
  return rightToLeft() ? `\u2068${text}\u2069` : text;
}

function valueText(name: string, value: string): string {
  const number = value.trim() === '' ? NaN : Number(value);
  if (Number.isFinite(number)) {
    if (name === 'seconds') return formatDuration(number * 1000);
    if (name === 'waitMs') return formatDuration(number);
    if (name === 'percent' || name === 'allowedPercent') return formatPercent(number / 100);
    if (name === 'score' || name === 'threshold') return formatPercent(number, 0);
    if (COUNTS.has(name)) return formatNumber(number);
  }
  if (value === 'unknown') return i18next.t('leaderboard.untold');
  const list = LISTS[name];
  if (list !== undefined && !Number.isFinite(number)) return formatList(value.split(',').map((x) => (i18next.exists(`${list}.${x}`) ? labelFor(list, x) : isolate(x))));
  // A sub-dimension such as `honesty.false_done` is an id, and only whole dimensions have a name.
  const group = GROUPS[name];
  if (group && !value.includes('.')) return labelFor(group, value);
  return isolate(value);
}

/** The limits of a budget that were reached, such as `Requests 100 / 100`. */
function budgetText(values: Values): string {
  const pairs = [['tokens', 'maxTokens'], ['requests', 'maxRequests'], ['costUsd', 'maxCostUsd']] as const;
  return formatList(pairs.filter(([, limit]) => values[limit] !== undefined).map(([used, limit]) => {
    const [a, b] = [Number(values[used] ?? 0), Number(values[limit])];
    return `${i18next.t(`budget.${used}`)} ${used === 'costUsd' ? isolate(`${formatCurrency(a)} / ${formatCurrency(b)}`) : formatOf(a, b)}`;
  }), 'unit');
}

/** What the next request could have used. Without it, a run that stopped below its limit looks wrong. */
function nextText(values: Values): string {
  const amount = values.nextTokens !== undefined ? `${i18next.t('budget.tokens')} ${formatNumber(Number(values.nextTokens))}`
    : values.nextCostUsd !== undefined ? `${i18next.t('budget.costUsd')} ${isolate(formatCurrency(Number(values.nextCostUsd)))}` : '';
  return amount === '' ? '' : i18next.t('budget.next', { amount });
}

/**
 * The text of a coded message in the reader's language, or null for a code this version does not know. The error a
 * provider sent is added as it is, because nobody can translate it.
 */
export function codeText(code: string | null | undefined, parameters: Values | null | undefined): string | null {
  if (!code || !i18next.exists(`message.${code}`)) return null;
  const raw = parameters ?? {};
  const values: Record<string, string> = { limits: budgetText(raw) };
  // A seed names the cases. It is no amount, so it has no separators.
  for (const [name, value] of Object.entries(raw)) values[name] = code === 'rankSeedDiffers' && value !== 'unknown' ? isolate(value) : valueText(name, value);
  const text = i18next.t(`message.${code}`, values);
  if ((code === 'budgetReached' || code === 'budgetTight') && values.limits === '') return null;
  // A value the server left out would show as a placeholder, and then its own sentence says more.
  if (text.includes('{{')) return null;
  const next = code === 'budgetReached' ? nextText(raw) : '';
  const judge = (code === 'budgetReached' || code === 'budgetTight') && (raw.judge === 'included' || raw.judge === 'excluded') ? i18next.t(`budget.${raw.judge}`) : '';
  // A list of reasons names the measurement each of them is about.
  const about = raw.workload ? `${isolate(raw.workload)}:` : '';
  // The mark keeps a sentence that starts with a Latin name from being laid out left to right.
  return (rightToLeft() ? '\u200f' : '') + [about, text, next, judge, raw.error ? isolate(raw.error) : ''].filter((x) => x !== '').join(' ');
}

/** A sentence of a run or a plan in the reader's language. Messages are matched by the English sentence they stand for. */
export function sentenceText(sentence: string, messages: readonly RunMessage[] | null | undefined): string {
  const message = messages?.find((m) => m.text === sentence);
  return codeText(message?.code, message?.parameters) ?? sentence;
}

/** Text of a run event: translated by its code, or the message as sent. */
export function runEventText(e: Pick<RunEvent, 'code' | 'message' | 'parameters' | 'kind'>): string {
  return codeText(e.code, e.parameters as Values | null) ?? e.message ?? labelFor('kind', e.kind);
}
