import type { TipRow } from '../../charts/Tip.tsx';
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

/** What tells a group from others that were asked to measure the same: only what is not true of all of them. */
export interface GroupDetail { withoutJudge: boolean; unfinished: boolean; behaviors: number | null; newestUtc: string | null }

/** What tells each group from those with the same name. Null for a name that only one group has. */
export function groupDetails(groups: readonly ScoreGroup[], names: readonly string[]): (GroupDetail | null)[] {
  const facts = groups.map((g) => ({ withoutJudge: g.points.every((p) => !p.judged), unfinished: g.points.every((p) => !p.complete), behaviors: g.points.at(-1)!.subDimensions, newestUtc: g.points.at(-1)!.atUtc }));
  return groups.map((_, i) => {
    const same = facts.filter((_f, k) => names[k] === names[i]);
    if (same.length < 2) return null;
    const mine = facts[i]!;
    const detail: GroupDetail = { withoutJudge: mine.withoutJudge && same.some((f) => !f.withoutJudge), unfinished: mine.unfinished && same.some((f) => !f.unfinished), behaviors: null, newestUtc: null };
    // Two groups can agree in both, and one of them may have neither, which says nothing about how it differs from a third.
    const alike = same.filter((f) => f.withoutJudge === mine.withoutJudge && f.unfinished === mine.unfinished);
    if (alike.length > 1) {
      if (alike.some((f) => f.behaviors !== mine.behaviors)) detail.behaviors = mine.behaviors;
      if (alike.filter((f) => f.behaviors === mine.behaviors).length > 1) detail.newestUtc = mine.newestUtc;
    }
    return detail;
  });
}

/**
 * One line for each model of a group. When there are more models than colors, those with the most scores are drawn.
 * `all` are the points of the page: a model keeps its color there when the dimension or the group changes, as long as
 * there are enough colors.
 */
export function modelSeries(group: readonly ScorePoint[], all: readonly ScorePoint[], detailsOf?: (point: ScorePoint) => readonly TipRow[]): LineSeries[] {
  const counts = new Map<string, number>();
  for (const p of group) if (p.score !== null) counts.set(modelOf(p), (counts.get(modelOf(p)) ?? 0) + 1);
  const drawn = [...counts].sort(([a, x], [b, y]) => y - x || a.localeCompare(b)).slice(0, MOST).map(([m]) => m).sort();
  const known = [...new Set(all.filter((p) => p.score !== null).map(modelOf))].sort();
  const slots = new Map<string, number>();
  for (const m of drawn) { const slot = known.indexOf(m); if (slot >= 0 && slot < MOST) slots.set(m, slot); }
  const free = Array.from({ length: MOST }, (_, i) => i).filter((i) => ![...slots.values()].includes(i));
  for (const m of drawn) if (!slots.has(m)) slots.set(m, free.shift()!);
  return drawn.map((m) => ({ name: m, slot: slots.get(m), points: group.filter((p) => p.score !== null && modelOf(p) === m).map((p) => ({ x: Date.parse(p.atUtc), y: p.score, low: p.low, high: p.high, details: detailsOf?.(p) })).sort((a, b) => a.x - b.x) }));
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
