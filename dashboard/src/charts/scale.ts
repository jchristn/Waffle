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
