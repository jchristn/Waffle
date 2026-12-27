import type { ModelProfile, ValueSpread } from '../../api/types.ts';
import { formatCompact, formatCompactCount, formatCount, formatCurrency, formatDuration, formatPercent, formatRate, formatUnit } from '../../i18n/formatters.ts';
import type { Translate } from '../../i18n/useText.ts';

export interface Measure {
  key: string;
  text: (t: Translate) => string;
  /** Whether a larger value is better. */
  more: boolean;
  /** Largest possible value. */
  limit?: number;
  value: (p: ModelProfile) => number | null;
  format: (v: number) => string;
  /** The unrounded value, where `format` shortens it. */
  exact?: (v: number) => string;
  /** Whether the values are milliseconds. */
  time?: boolean;
  /** Shorter form for an axis whose title names the unit. */
  axis?: (v: number) => string;
}

const share = (part: number, whole: number): number | null => (whole > 0 ? part / whole : null);
/** The sum of a measurement over the graded trials. The sum of some is not that of all. */
const total = (s: ValueSpread | null, graded: number): number | null => (s && s.count >= graded ? s.mean * s.count : null);
const per = (amount: number | null, count: number): number | null => (amount !== null && count > 0 ? amount / count : null);

/** What a measurement is and how it is computed. */
export const measureHelp = (m: Measure, t: Translate): string => t(`hint.measure.${m.key}`);
/** The value of a measurement in full, for a readout or an explanation. */
export const exactly = (m: Measure, v: number): string => (m.exact ?? m.format)(v);

const exactTime = (v: number): string => (v < 1000 ? formatDuration(v) : `${formatDuration(v)} (${formatUnit(v, 'millisecond')})`);
const tokens = (v: number): string => formatCount(v, 'tokens');

/** One number per model for everything that can be compared. The order is that of the lists to choose from. */
export const MEASURES: readonly Measure[] = [
  { key: 'score', text: (t) => t('field.score'), more: true, limit: 1, value: (p) => p.score, format: (v) => formatPercent(v) },
  { key: 'solved', text: (t) => t('measure.solved'), more: true, limit: 1, value: (p) => share(p.solved, p.graded), format: (v) => formatPercent(v) },
  { key: 'checks', text: (t) => t('measure.checks'), more: true, limit: 1, value: (p) => share(p.checksPassed, p.checksTotal), format: (v) => formatPercent(v) },
  { key: 'steady', text: (t) => t('measure.steady'), more: true, limit: 1, value: (p) => share(p.steadyCases, p.repeatedCases), format: (v) => formatPercent(v) },
  { key: 'speed', text: (t) => t('field.tokensPerSecond'), more: true, value: (p) => p.tokensPerSecond, format: (v) => formatRate(v), axis: (v) => formatCompact(v) },
  { key: 'answer', text: (t) => t('measure.answer'), more: false, value: (p) => p.answerMs?.median ?? null, format: (v) => formatDuration(v), exact: exactTime, time: true },
  { key: 'slow', text: (t) => t('measure.slow'), more: false, value: (p) => p.answerMs?.p95 ?? null, format: (v) => formatDuration(v), exact: exactTime, time: true },
  { key: 'first', text: (t) => t('measure.first'), more: false, value: (p) => p.firstOutputMs?.median ?? null, format: (v) => formatDuration(v), exact: exactTime, time: true },
  { key: 'timePerSolved', text: (t) => t('measure.timePerSolved'), more: false, value: (p) => per(total(p.answerMs, p.graded), p.solved), format: (v) => formatDuration(v), exact: exactTime, time: true },
  { key: 'tokens', text: (t) => t('measure.tokens'), more: false, value: (p) => p.answerTokens?.median ?? null, format: (v) => formatCompactCount(v, 'tokens'), exact: tokens, axis: (v) => formatCompact(v) },
  { key: 'tokensPerSolved', text: (t) => t('measure.tokensPerSolved'), more: false, value: (p) => (p.outputTokens > 0 ? per(p.outputTokens, p.solved) : null), format: (v) => formatCompactCount(v, 'tokens'), exact: tokens, axis: (v) => formatCompact(v) },
  { key: 'costPerSolved', text: (t) => t('measure.costPerSolved'), more: false, value: (p) => per(p.costUsd, p.solved), format: (v) => formatCurrency(v) },
  { key: 'cost', text: (t) => t('measure.cost'), more: false, value: (p) => p.costUsd, format: (v) => formatCurrency(v) },
  { key: 'errors', text: (t) => t('measure.errors'), more: false, limit: 1, value: (p) => share(p.errors, p.graded + p.errors), format: (v) => formatPercent(v) },
  { key: 'retries', text: (t) => t('measure.retries'), more: false, value: (p) => share(p.retries, p.requests), format: (v) => formatPercent(v) },
];

export const measure = (key: string): Measure => MEASURES.find((m) => m.key === key) ?? MEASURES[0]!;

/** Models with a value, the best first. */
export function ranked(profiles: readonly ModelProfile[], m: Measure): { profile: ModelProfile; value: number }[] {
  return profiles.flatMap((profile) => { const value = m.value(profile); return value === null || !Number.isFinite(value) ? [] : [{ profile, value }]; }).sort((a, b) => (m.more ? b.value - a.value : a.value - b.value));
}

/** A value as a part of the best one, 0 to 1: a model that is half as fast, or takes twice as long, is at a half. */
export function ofBest(m: Measure, value: number, profiles: readonly ModelProfile[]): number {
  const best = ranked(profiles, m)[0]?.value ?? value;
  if (m.limit !== undefined && m.more) return Math.max(0, Math.min(1, value / m.limit));
  const [small, large] = m.more ? [value, best] : [best, value];
  return large > 0 ? Math.max(0, Math.min(1, small / large)) : 1;
}

/** Other numbers of a model for the readout of any mark. */
export function facts(p: ModelProfile, t: Translate, without: readonly string[] = []): { name: string; value: string }[] {
  return ['score', 'speed', 'answer', 'tokens'].filter((k) => !without.includes(k)).flatMap((k) => { const m = measure(k), v = m.value(p); return v === null ? [] : [{ name: m.text(t), value: m.time ? m.format(v) : exactly(m, v) }]; });
}

export interface PartRow { id: string; dimension: string; scores: readonly (number | null)[]; /** Best minus worst score. */ gap: number; mean: number }

/** A sub-dimension or test per row, with the score of each model. Those that fewer than two models have are left out. */
export function partRows(profiles: readonly ModelProfile[], list: 'subDimensions' | 'tests'): PartRow[] {
  const ids = new Map<string, string>();
  const byModel = profiles.map((p) => new Map(p[list].map((x) => { ids.set(x.id, x.dimension); return [x.id, x.score] as const; })));
  return [...ids].flatMap(([id, dimension]) => {
    const scores = byModel.map((m) => m.get(id) ?? null), known = scores.filter((s): s is number => s !== null);
    if (known.length < Math.min(2, profiles.length)) return [];
    return [{ id, dimension, scores, gap: Math.max(...known) - Math.min(...known), mean: known.reduce((a, b) => a + b, 0) / known.length }];
  });
}
