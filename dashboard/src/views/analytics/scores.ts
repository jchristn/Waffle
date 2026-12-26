import type { LineSeries } from '../../charts/LineChart.tsx';
import type { ScorePoint } from '../../api/types.ts';

/** Most lines in one chart, one for each color. */
export const MOST = 8;

const modelOf = (p: Pick<ScorePoint, 'model'>): string => p.model ?? '-';

/** Runs whose scores cover the same behaviors, so they can be compared. */
export interface ScoreGroup { hash: string; selection: readonly string[]; points: ScorePoint[] }

/** The scores of a dimension in groups that can be compared, the largest first and the newest first among equals. Points without a score count nowhere. */
export function scoreGroups(points: readonly ScorePoint[], dimension: string): ScoreGroup[] {
  const groups = new Map<string, ScorePoint[]>();
  for (const p of points) if (p.dimension === dimension && p.score !== null) groups.set(p.selectionHash, [...(groups.get(p.selectionHash) ?? []), p]);
  return [...groups].map(([hash, list]) => {
    const sorted = [...list].sort((a, b) => a.atUtc.localeCompare(b.atUtc));
    return { hash, selection: sorted.at(-1)!.selection, points: sorted };
  }).sort((a, b) => b.points.length - a.points.length || b.points.at(-1)!.atUtc.localeCompare(a.points.at(-1)!.atUtc));
}

/**
 * One line for each model of a group. When there are more models than colors, those with the most scores are drawn.
 * `all` are the points of the page: a model keeps its color there when the dimension or the group changes, as long as
 * there are enough colors.
 */
export function modelSeries(group: readonly ScorePoint[], all: readonly ScorePoint[]): LineSeries[] {
  const counts = new Map<string, number>();
  for (const p of group) if (p.score !== null) counts.set(modelOf(p), (counts.get(modelOf(p)) ?? 0) + 1);
  const drawn = [...counts].sort(([a, x], [b, y]) => y - x || a.localeCompare(b)).slice(0, MOST).map(([m]) => m).sort();
  const known = [...new Set(all.filter((p) => p.score !== null).map(modelOf))].sort();
  const slots = new Map<string, number>();
  for (const m of drawn) { const slot = known.indexOf(m); if (slot >= 0 && slot < MOST) slots.set(m, slot); }
  const free = Array.from({ length: MOST }, (_, i) => i).filter((i) => ![...slots.values()].includes(i));
  for (const m of drawn) if (!slots.has(m)) slots.set(m, free.shift()!);
  return drawn.map((m) => ({ name: m, slot: slots.get(m), points: group.filter((p) => p.score !== null && modelOf(p) === m).map((p) => ({ x: Date.parse(p.atUtc), y: p.score, low: p.low, high: p.high })).sort((a, b) => a.x - b.x) }));
}

/**
 * The newest scored run of each model, those with the most recent runs first. Only runs that measured the same: `runs`
 * names the runs to choose from, and among them those of the largest group. A run without a dimension has nothing to compare.
 */
export function newestRuns(points: readonly ScorePoint[], most: number, runs?: ReadonlySet<string>): ScorePoint[] {
  const same = scoreGroups(points.filter((p) => !runs || runs.has(p.runId)), 'overall')[0];
  const ids = new Set(same?.points.map((p) => p.runId));
  const seen = new Set<string>();
  return points.filter((p) => p.dimension !== 'overall' && p.score !== null && ids.has(p.runId)).sort((a, b) => b.atUtc.localeCompare(a.atUtc)).filter((p) => { const m = modelOf(p); if (seen.has(m)) return false; seen.add(m); return true; }).slice(0, most);
}
