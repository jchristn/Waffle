import type { LeaderboardEntry, LeaderboardScore } from '../../api/types.ts';

/** The same model in another agent program is another entry, so the program belongs to its name. */
export const entryName = (e: Pick<LeaderboardEntry, 'model' | 'harness'>): string => (e.harness ? `${e.model} (${e.harness})` : e.model);
export const entryKey = (e: Pick<LeaderboardEntry, 'model' | 'harness'>): string => `${e.model}\n${e.harness ?? ''}`;

export const scoreOf = (e: LeaderboardEntry, dimension: string): LeaderboardScore | undefined => e.dimensions.find((d) => d.dimension === dimension);

/** Dimensions that count in the ranking. A model without a rank still names those it lacks. */
export function countedDimensions(entries: readonly LeaderboardEntry[]): string[] {
  return [...new Set(entries.flatMap((e) => [...e.dimensions.filter((d) => d.ranked).map((d) => d.dimension), ...e.missingDimensions]))].sort();
}

/** Every dimension with a score: first those that count, then the others. */
export function shownDimensions(entries: readonly LeaderboardEntry[]): string[] {
  const counted = countedDimensions(entries);
  return [...counted, ...[...new Set(entries.flatMap((e) => e.dimensions.map((d) => d.dimension)))].filter((d) => !counted.includes(d)).sort()];
}

/** Whether the best model cannot be told from the next one, because their intervals overlap. */
export function closeRace(entries: readonly LeaderboardEntry[]): boolean {
  const [first, second] = entries.filter((e) => e.rank !== null);
  return first !== undefined && second !== undefined && (first.low === null || second.high === null || second.high >= first.low);
}

/** Why a score does not count, or null when it does. */
export const notCounted = (d: Pick<LeaderboardScore, 'ranked' | 'comparable'>): 'covers' | 'rare' | null => (d.ranked ? null : d.comparable ? 'rare' : 'covers');
