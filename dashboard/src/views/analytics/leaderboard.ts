import type { LeaderboardComparison, LeaderboardEntry, LeaderboardScore, LeaderboardSetup } from '../../api/types.ts';
import { formatNumber } from '../../i18n/formatters.ts';
import type { Translate } from '../../i18n/useText.ts';

type Named = Pick<LeaderboardEntry, 'model' | 'harness'>;
type Placed = Pick<LeaderboardEntry, 'rankFrom' | 'rankTo'>;

/** The same model in another agent program is another entry, so the program belongs to its name. */
export const entryName = (e: Named): string => (e.harness ? `${e.model} (${e.harness})` : e.model);
export const entryKey = (e: Named): string => `${e.model}\n${e.harness ?? ''}`;

export const scoreOf = (e: LeaderboardEntry, dimension: string): LeaderboardScore | undefined => e.dimensions.find((d) => d.dimension === dimension);

/** The places that the results allow, such as `2 to 5`, or null without a rank. */
export function rankText(e: Placed, t: Translate): string | null {
  if (e.rankFrom === null || e.rankTo === null) return null;
  return e.rankFrom === e.rankTo ? formatNumber(e.rankFrom) : t('leaderboard.range', { from: formatNumber(e.rankFrom), to: formatNumber(e.rankTo) });
}

/** The name with the places in front. */
export function placedName(e: Named & Placed, t: Translate): string {
  const rank = rankText(e, t);
  return rank === null ? entryName(e) : t('leaderboard.placed', { rank, name: entryName(e) });
}

/** Whether the data supports a first place that no other model shares. */
export const aloneInFront = (e: Placed): boolean => e.rankFrom === 1 && e.rankTo === 1;

/** Every model that can be the best of its pool. */
export const leaders = <T extends Placed>(entries: readonly T[]): T[] => entries.filter((e) => e.rankFrom === 1);

/** Pools with their models, in the order of the server. Ranks of different pools say nothing about each other. */
export function poolsOf(entries: readonly LeaderboardEntry[]): { pool: number; entries: LeaderboardEntry[] }[] {
  const numbers = [...new Set(entries.filter((e) => e.rankFrom !== null).map((e) => e.pool))].sort((a, b) => a - b);
  return numbers.map((pool) => ({ pool, entries: entries.filter((e) => e.rankFrom !== null && e.pool === pool) }));
}

/** Dimensions that count for the rank that was asked for. */
export function countedDimensions(entries: readonly LeaderboardEntry[]): string[] {
  return [...new Set(entries.flatMap((e) => e.dimensions.filter((d) => d.ranked).map((d) => d.dimension)))].sort();
}

/** Dimensions beside the score: first those that count, then what else a model is able to do. */
export function shownDimensions(entries: readonly LeaderboardEntry[]): string[] {
  const counted = countedDimensions(entries);
  return [...counted, ...[...new Set(entries.flatMap((e) => e.dimensions.filter((d) => d.capability).map((d) => d.dimension)))].filter((d) => !counted.includes(d)).sort()];
}

/** Dimensions that show how a model behaves. They are never a part of the score, so they stand apart. */
export function behaviorDimensions(entries: readonly LeaderboardEntry[]): string[] {
  const shown = shownDimensions(entries);
  return [...new Set(entries.flatMap((e) => e.dimensions.map((d) => d.dimension)))].filter((d) => !shown.includes(d)).sort();
}

export interface Pair { key: string; first: LeaderboardEntry; second: Named; comparison: LeaderboardComparison }

/** Every pair of a pool once, with the higher score first. */
export function pairsOf(entries: readonly LeaderboardEntry[]): Pair[] {
  const seen = new Set<string>();
  return [...entries].sort((a, b) => (b.score ?? 0) - (a.score ?? 0)).flatMap((first) => {
    seen.add(entryKey(first));
    return first.comparisons.filter((c) => !seen.has(entryKey(c))).map((comparison) => ({ key: `${entryKey(first)}\n${entryKey(comparison)}`, first, second: comparison, comparison }));
  });
}

const versionsOf = (setup: Pick<LeaderboardSetup, 'suiteVersions'>, only?: readonly string[]): [string, string][] => Object.entries(setup.suiteVersions).filter(([id]) => only === undefined || only.length === 0 || only.includes(id)).sort(([a], [b]) => (a < b ? -1 : 1));
/** Suites with their versions, such as `code 4, tools 5`. */
export const suitesText = (setup: Pick<LeaderboardSetup, 'suiteVersions'>): string => versionsOf(setup).map(([id, version]) => `${id} ${version}`).join(', ');
/** The versions of the suites that count: one number when all have the same. */
export function countedSuites(e: Pick<LeaderboardEntry, 'setup' | 'dimensions'>): string {
  const list = versionsOf(e.setup, e.dimensions.filter((d) => d.ranked).map((d) => d.dimension));
  return new Set(list.map(([, version]) => version)).size === 1 ? list[0]![1] : list.map(([id, version]) => `${id} ${version}`).join(', ');
}

/** Why a score does not count, or null when it does. */
export const notCounted = (d: Pick<LeaderboardScore, 'ranked' | 'comparable' | 'capability'>): 'covers' | 'rare' | 'behaviorOnly' | null => (d.ranked ? null : !d.capability ? 'behaviorOnly' : d.comparable ? 'rare' : 'covers');
