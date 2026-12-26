import type { RunMessage } from '../../api/types.ts';
import { formatNumber, NO_VALUE } from '../../i18n/formatters.ts';

/** One row of the library's comparison report. */
export interface Difference { id: string; baseline: number | null; candidate: number | null; delta: number | null; low: number | null; high: number | null; matchedCases: number; discordant: number; signTestP: number | null; significant: boolean; regression: boolean; improvement: boolean; tooFewCases?: boolean; uncertain?: boolean }
/** A case that both runs graded with different scores. */
export interface ChangedCase { caseId: string; dimension: string; subDimension: string; kind: string; baseline: number; candidate: number }
/** The report of a comparison. Fields are optional, because an older server left some out. */
export interface ComparisonReport { baselineModel?: string; candidateModel?: string; dimensions?: Difference[]; subDimensions?: Difference[]; unmatchedCases?: string[]; changedCases?: ChangedCase[]; neededChanges?: number; messages?: RunMessage[] }

/** Points, not percent of a percent: 0.8 to 0.9 is +10 points. */
export function pointsText(delta: number | null): string {
  if (delta === null) return NO_VALUE;
  // Rounded first, so that a difference too small to show has no sign.
  const points = Math.round(delta * 1000) / 10;
  return `${points > 0 ? '+' : points < 0 ? '-' : ''}${formatNumber(Math.abs(points), 1)}`;
}

/** A probability. Zero would claim a certainty that no test has. */
export function chanceText(p: number | null): string {
  return p !== null && p < 0.001 ? `< ${formatNumber(0.001, 3)}` : formatNumber(p, 3);
}

/** What a row says, as a status. "No change" is said only when the difference is within the tolerance. */
export function verdictOf(d: Difference, tolerance: number): string {
  if (d.regression) return 'regressed';
  if (d.improvement) return 'improved';
  if (d.tooFewCases) return 'tooFewCases';
  return d.uncertain ?? (d.delta !== null && Math.abs(d.delta) > tolerance && !d.significant) ? 'uncertain' : 'noChange';
}

/** The trial to show first: the first one that ended differently in both runs, otherwise the first of all. */
export function firstDifferent(baseline: readonly { trialNumber: number; score: number | null; status: string }[], candidate: readonly { trialNumber: number; score: number | null; status: string }[]): number | null {
  const other = new Map(candidate.map((x) => [x.trialNumber, x]));
  const differs = baseline.find((x) => { const y = other.get(x.trialNumber); return y !== undefined && (y.score !== x.score || y.status !== x.status); });
  return differs?.trialNumber ?? baseline[0]?.trialNumber ?? candidate[0]?.trialNumber ?? null;
}
