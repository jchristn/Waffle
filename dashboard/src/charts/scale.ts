/** Round tick positions from zero (or the smallest value) to at least the largest value. */
export function niceTicks(min: number, max: number, count = 4): number[] {
  if (!Number.isFinite(min) || !Number.isFinite(max)) return [0, 1];
  const low = Math.min(min, max);
  const high = Math.max(min, max);
  const span = high - low || Math.abs(high) || 1;
  const rough = span / Math.max(1, count);
  const power = 10 ** Math.floor(Math.log10(rough));
  const step = [1, 2, 2.5, 5, 10].map((m) => m * power).find((s) => s >= rough) ?? 10 * power;
  const start = Math.floor(low / step) * step;
  const ticks: number[] = [];
  for (let v = start; ticks.length < 50; v += step) {
    ticks.push(Number(v.toPrecision(12)));
    if (v >= high - step * 1e-9) break;
  }
  return ticks.length > 1 ? ticks : [start, start + step];
}

/** Ticks at 1, 2 and 5 times powers of ten around positive values, for a scale on which each step multiplies. */
export function logTicks(min: number, max: number): number[] {
  const low = Math.min(min, max), high = Math.max(min, max);
  if (!Number.isFinite(low) || !Number.isFinite(high) || low <= 0) return [1, 10];
  const steps: number[] = [];
  for (let e = Math.floor(Math.log10(low)); e <= Math.ceil(Math.log10(high)); e += 1) for (const m of [1, 2, 5]) steps.push(Number((m * 10 ** e).toPrecision(12)));
  const from = steps.findLastIndex((v) => v <= low), to = steps.findIndex((v) => v >= high);
  const ticks = steps.slice(Math.max(0, from), (to < 0 ? steps.length - 1 : to) + 1);
  return ticks.length > 1 ? ticks : [ticks[0]!, ticks[0]! * 10];
}

const SECOND = 1000, MINUTE = 60 * SECOND, HOUR = 60 * MINUTE, DAY = 24 * HOUR;
const EVEN_TIMES = [1, 2, 5, 10, 20, 50, 100, 200, 500, ...[1, 2, 5, 10, 15, 30].map((n) => n * SECOND), ...[1, 2, 5, 10, 15, 30].map((n) => n * MINUTE), ...[1, 2, 3, 6, 12].map((n) => n * HOUR)];
const LOG_TIMES = [1, 2, 5, 10, 20, 50, 100, 200, 500, ...[1, 2, 5, 10, 20].map((n) => n * SECOND), ...[1, 2, 5, 10, 20].map((n) => n * MINUTE), ...[1, 2, 5, 12, 24, 48, 120, 240].map((n) => n * HOUR)];

/** Ticks for milliseconds that read well: 15 seconds or 5 minutes, and never 8 minutes and 20 seconds. */
export function timeTicks(min: number, max: number, log: boolean, count = 4): number[] {
  const low = Math.min(min, max), high = Math.max(min, max);
  if (!Number.isFinite(low) || !Number.isFinite(high) || low < 0 || high < 1 || high > 240 * HOUR || (log && low < 1)) return log ? logTicks(low, high) : niceTicks(low, high, count);
  if (log) {
    const from = LOG_TIMES.findLastIndex((v) => v <= low), to = LOG_TIMES.findIndex((v) => v >= high);
    return LOG_TIMES.slice(Math.min(from, to - 1 < 0 ? 0 : to - 1), Math.max(to, 1) + 1);
  }
  const rough = (high - low || high) / Math.max(1, count), step = EVEN_TIMES.find((v) => v >= rough) ?? Math.ceil(rough / DAY) * DAY, ticks: number[] = [];
  for (let v = Math.floor(low / step) * step; ticks.length < 50; v += step) { ticks.push(v); if (v >= high && ticks.length > 1) break; }
  return ticks;
}

/** Middle of a label on a horizontal axis, moved so that all of it stays inside the chart. */
export function labelPlace(at: number, text: string, width: number): number {
  const half = text.length * 3.4 + 1;
  return width < 2 * half ? width / 2 : Math.max(half, Math.min(width - half, at));
}

export function linear(domain: readonly [number, number], range: readonly [number, number]): (value: number) => number {
  const span = domain[1] - domain[0] || 1;
  return (v) => range[0] + ((v - domain[0]) / span) * (range[1] - range[0]);
}

/** Up to `limit` evenly spaced entries, always with the first and last. */
export function sampleEvenly<T>(items: readonly T[], limit: number): T[] {
  if (items.length <= limit) return [...items];
  if (limit < 2) return items.slice(0, Math.max(0, limit));
  return Array.from({ length: limit }, (_, i) => items[Math.round((i * (items.length - 1)) / (limit - 1))]!);
}

/** Positions that leave at least `gap` pixels between labels. The first and last are always kept. */
export function spacedTicks(items: readonly number[], at: (v: number) => number, gap: number): number[] {
  const first = items[0], last = items.at(-1);
  if (first === undefined || last === undefined || items.length === 1) return [...items];
  const kept = [first];
  for (const v of items.slice(1, -1)) if (at(v) - at(kept.at(-1)!) >= gap && at(last) - at(v) >= gap) kept.push(v);
  return at(last) - at(first) >= gap ? [...kept, last] : [first];
}

export interface Bin { from: number; to: number; count: number }

/** Equal-width bins on round edges. */
export function histogram(values: readonly number[], bins = 12): Bin[] {
  const finite = values.filter(Number.isFinite);
  if (finite.length === 0) return [];
  const edges = niceTicks(Math.min(...finite), Math.max(...finite), bins);
  return edges.slice(0, -1).map((from, i) => {
    const to = edges[i + 1]!;
    const last = i === edges.length - 2;
    return { from, to, count: finite.filter((v) => v >= from && (last ? v <= to : v < to)).length };
  });
}

export function seriesColor(index: number): string {
  return `var(--series-${(index % 8) + 1})`;
}
