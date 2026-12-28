import i18next from 'i18next';
import { localeMeta } from './localeRegistry.ts';

export type Maybe<T> = T | null | undefined;

/** Shown where a value does not exist and no reason is known. */
export const NO_VALUE = '-';

const cache = new Map<string, unknown>();

function intl(locale?: string): string {
  const meta = localeMeta(locale ?? i18next.language);
  return meta.intl ?? meta.code;
}

function cached<T>(kind: string, locale: string, options: object, make: () => T): T {
  const key = `${kind}|${locale}|${JSON.stringify(options)}`;
  let value = cache.get(key) as T | undefined;
  if (value === undefined) {
    value = make();
    cache.set(key, value);
  }
  return value;
}

function number(value: number, options: Intl.NumberFormatOptions, locale?: string): string {
  const tag = intl(locale);
  return cached('n', tag, options, () => new Intl.NumberFormat(tag, options)).format(value);
}

function finite(value: Maybe<number>): value is number {
  return typeof value === 'number' && Number.isFinite(value);
}

function date(value: Maybe<string | number | Date>): Date | null {
  if (value === null || value === undefined || value === '') return null;
  const d = value instanceof Date ? value : new Date(value);
  return Number.isNaN(d.getTime()) ? null : d;
}

function dateText(value: Maybe<string | number | Date>, options: Intl.DateTimeFormatOptions, locale?: string): string {
  const d = date(value);
  if (!d) return NO_VALUE;
  const tag = intl(locale);
  return cached('d', tag, options, () => new Intl.DateTimeFormat(tag, options)).format(d);
}

export function formatNumber(value: Maybe<number>, digits = 2, locale?: string): string {
  return finite(value) ? number(value, { maximumFractionDigits: digits }, locale) : NO_VALUE;
}

/** 1284 becomes 1.3K. For tiles and axes, where space is short. */
export function formatCompact(value: Maybe<number>, locale?: string): string {
  if (!finite(value)) return NO_VALUE;
  if (Math.abs(value) < 10000) return formatNumber(value, Math.abs(value) < 10 ? 2 : 0, locale);
  return number(value, { notation: 'compact', maximumFractionDigits: 1 }, locale);
}

/** A count with its unit: 273 tokens. The number is always whole and exact. */
export function formatCount(value: Maybe<number>, unitName: 'tokens' | 'requests' | 'trials' | 'cases' | 'errors' | 'retries', locale?: string): string {
  return finite(value) ? i18next.t(`settingCount.${unitName}`, { count: value, value: formatNumber(value, 2, locale) }) : NO_VALUE;
}

/** The same where space is short: 175.9K tokens. Its place shows the exact number in a hint. */
export function formatCompactCount(value: Maybe<number>, unitName: Parameters<typeof formatCount>[1], locale?: string): string {
  return finite(value) ? i18next.t(`settingCount.${unitName}`, { count: value, value: formatCompact(value, locale) }) : NO_VALUE;
}

/** Done of total. Kept together, because a right-to-left page would otherwise show "79 / 81" as "81 / 79". */
export function formatOf(done: Maybe<number>, total: Maybe<number>, locale?: string): string {
  const text = `${formatNumber(done, undefined, locale)} / ${formatNumber(total, undefined, locale)}`;
  return localeMeta(locale ?? i18next.language).dir === 'rtl' ? `\u2066${text}\u2069` : text;
}

/** A ratio from 0 to 1 as a percentage. */
export function formatPercent(ratio: Maybe<number>, digits = 1, locale?: string): string {
  if (!finite(ratio)) return NO_VALUE;
  const text = (n: number) => number(n, { style: 'percent', maximumFractionDigits: digits }, locale);
  // Nearly all is not all, and hardly any is not none: 99.96% must not read as 100%.
  const step = 10 ** -(digits + 2);
  if (ratio < 1 && ratio >= 1 - step / 2 && 1 - ratio > 1e-9) return `>${text(1 - step)}`;
  if (ratio > 1e-9 && ratio < step / 2) return `<${text(step)}`;
  return text(ratio);
}

/** The percent sign of a language, without marks for the writing direction. */
export function percentSign(locale?: string): string {
  const tag = intl(locale);
  return cached('%', tag, {}, () => (new Intl.NumberFormat(tag, { style: 'percent' }).formatToParts(0).find((p) => p.type === 'percentSign')?.value ?? '%').replace(/[\u200e\u200f\u061c]/g, ''));
}

/** A ratio as the text of an input: 0.025 is 2.5 or 2,5. Neither grouped nor followed by the sign, which stands in the label. */
export function percentInput(ratio: Maybe<number>, locale?: string): string {
  // Twelve digits are more than anybody types, and hide that 0.07 * 100 is 7.000000000000001.
  return finite(ratio) ? number(Number((ratio * 100).toPrecision(12)), { useGrouping: false, maximumFractionDigits: 10 }, locale) : '';
}

/** The name of an input that takes percent. The unit is part of the name, so a screen reader says it too. */
export function percentLabel(text: string): string {
  return `${text} (${percentSign()})`;
}

export function formatDate(value: Maybe<string | number | Date>, locale?: string): string {
  return dateText(value, { dateStyle: 'medium' }, locale);
}

export function formatTime(value: Maybe<string | number | Date>, locale?: string): string {
  return dateText(value, { timeStyle: 'medium' }, locale);
}

export function formatDateTime(value: Maybe<string | number | Date>, locale?: string): string {
  return dateText(value, { dateStyle: 'medium', timeStyle: 'short' }, locale);
}

/** Exact time for tooltips and records. */
export function formatTimestamp(value: Maybe<string | number | Date>, locale?: string): string {
  return dateText(value, { year: 'numeric', month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit', second: '2-digit', fractionalSecondDigits: 3, timeZoneName: 'short' }, locale);
}

/** A day on an axis. */
export function formatAxisDay(value: Maybe<string | number | Date>, locale?: string): string {
  return dateText(value, { month: 'short', day: 'numeric', timeZone: 'UTC' }, locale);
}

/** Axis text: the clock for spans under two days, otherwise the day. */
export function formatAxisTime(value: Maybe<string | number | Date>, spanMs: number, locale?: string): string {
  return spanMs <= 2 * 86400000
    ? dateText(value, { hour: '2-digit', minute: '2-digit' }, locale)
    : dateText(value, { month: 'short', day: 'numeric' }, locale);
}

const RELATIVE: readonly (readonly [Intl.RelativeTimeFormatUnit, number])[] = [
  ['year', 31536000], ['month', 2592000], ['day', 86400], ['hour', 3600], ['minute', 60], ['second', 1],
];

export function formatRelativeTime(value: Maybe<string | number | Date>, now = Date.now(), locale?: string): string {
  const d = date(value);
  if (!d) return NO_VALUE;
  const seconds = Math.round((d.getTime() - now) / 1000);
  const [unit, size] = RELATIVE.find(([, s]) => Math.abs(seconds) >= s) ?? (['second', 1] as const);
  const tag = intl(locale);
  return cached('r', tag, {}, () => new Intl.RelativeTimeFormat(tag, { numeric: 'auto' })).format(Math.round(seconds / size), unit);
}

function unit(value: number, name: string, digits: number, locale?: string): string {
  return number(value, { style: 'unit', unit: name, unitDisplay: name === 'byte' ? 'long' : 'short', maximumFractionDigits: digits }, locale);
}

/** A duration in milliseconds, in the largest unit that reads well: 420 ms, 3.2 sec, 4 min, 5 sec. */
export function formatDuration(ms: Maybe<number>, locale?: string): string {
  if (!finite(ms)) return NO_VALUE;
  // Compared as they are shown, so that nothing reads 1,000 ms or 60 sec.
  if (Math.round(Math.abs(ms)) < 1000) return unit(ms, 'millisecond', Math.abs(ms) < 10 ? 1 : 0, locale);
  const seconds = ms / 1000;
  if (Math.round(seconds * 10) < 600) return unit(seconds, 'second', seconds < 10 ? 2 : 1, locale);
  const whole = Math.round(seconds);
  const parts: [number, string][] = [
    [Math.floor(whole / 86400), 'day'], [Math.floor((whole % 86400) / 3600), 'hour'], [Math.floor((whole % 3600) / 60), 'minute'], [whole % 60, 'second'],
  ];
  const first = parts.findIndex(([n]) => n > 0);
  const shown = parts.slice(first, first + 2).filter(([n]) => n > 0).map(([n, u]) => unit(n, u, 0, locale));
  return formatList(shown, 'unit', locale);
}

/** A number with its unit, exact to two digits: `20 GB`, `14 days`. The word follows the number in the language. */
export function formatUnit(value: Maybe<number>, name: string, locale?: string): string {
  if (!finite(value)) return NO_VALUE;
  return number(value, { style: 'unit', unit: name, unitDisplay: /.byte/.test(name) ? 'short' : 'long', maximumFractionDigits: 2 }, locale);
}

/** The name of a unit alone, as after a number of several: `GB`, `days`. */
export function unitName(name: string, locale?: string): string {
  const tag = intl(locale);
  const options: Intl.NumberFormatOptions = { style: 'unit', unit: name, unitDisplay: /.byte|percent/.test(name) ? 'short' : 'long' };
  return cached('n', tag, options, () => new Intl.NumberFormat(tag, options)).formatToParts(5).filter((p) => p.type === 'unit').map((p) => p.value.trim()).join(' ');
}

/** A size in the largest unit that reads well. One kilobyte has 1,024 bytes, as in the settings of the server. */
export function formatBytes(value: Maybe<number>, locale?: string): string {
  if (!finite(value)) return NO_VALUE;
  const units = ['byte', 'kilobyte', 'megabyte', 'gigabyte', 'terabyte'];
  let amount = value;
  let i = 0;
  while (Math.abs(amount) >= 1024 && i < units.length - 1) { amount /= 1024; i += 1; }
  return unit(amount, units[i]!, i === 0 ? 0 : 1, locale);
}

export function formatRate(tokensPerSecond: Maybe<number>, locale?: string): string {
  if (!finite(tokensPerSecond)) return NO_VALUE;
  return i18next.t('unit.tokensPerSecond', { value: formatNumber(tokensPerSecond, 1, locale) });
}

export function formatCurrency(value: Maybe<number>, locale?: string): string {
  if (!finite(value)) return NO_VALUE;
  const small = value !== 0 && Math.abs(value) < 1;
  return number(value, { style: 'currency', currency: 'USD', minimumFractionDigits: 2, maximumFractionDigits: small ? 4 : 2 }, locale);
}

/** The name of a language in the language of the person. */
export function formatLanguage(code: string, locale?: string): string {
  const tag = intl(locale);
  try { return cached('l', tag, {}, () => new Intl.DisplayNames([tag], { type: 'language' })).of(code) ?? code; } catch { return code; }
}

export function formatList(values: readonly string[], type: 'conjunction' | 'disjunction' | 'unit' = 'conjunction', locale?: string): string {
  const tag = intl(locale);
  const options: Intl.ListFormatOptions = type === 'unit' ? { type: 'unit', style: 'short' } : { type, style: 'long' };
  return cached('l', tag, options, () => new Intl.ListFormat(tag, options)).format(values);
}

/** The value of a setting with its unit in the right form: 1 trial, 32,768 tokens, 4,000 and 32,000 tokens. */
export function formatSetting(value: string, unitName: string | null): string {
  const numbers = value.split(',').map((x) => (x.trim() === '' ? Number.NaN : Number(x)));
  if (numbers.some((n) => !Number.isFinite(n))) return value;
  const last = numbers.at(-1) ?? 0;
  if (unitName === 'USD') return formatList(numbers.map((n) => formatCurrency(n)), 'unit');
  const text = numbers.length === 1 ? formatNumber(last, 4) : formatList(numbers.map((n) => formatNumber(n, 4)));
  if (unitName === null) return text;
  if (numbers.length === 1 && (unitName === 'seconds' || unitName === 'ms')) return number(last, { style: 'unit', unit: unitName === 'ms' ? 'millisecond' : 'second', unitDisplay: 'long', maximumFractionDigits: 3 });
  return i18next.exists(`settingCount.${unitName}`, { count: last }) ? i18next.t(`settingCount.${unitName}`, { count: last, value: text }) : text;
}

export function formatBoolean(value: Maybe<boolean>): string {
  if (value === null || value === undefined) return NO_VALUE;
  return i18next.t(value ? 'common.yes' : 'common.no');
}
