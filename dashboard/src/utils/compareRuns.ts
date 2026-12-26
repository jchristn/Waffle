import type { Run } from '../api/types.ts';
import i18next from '../i18n/index.ts';

type Compared = Pick<Run, 'name' | 'tenantId' | 'overallScore' | 'steps'>;

/** A name inside a sentence, which may be written in the other direction. */
const named = (name: string): string => `\u2068${name}\u2069`;

/** Whether a run has cases. Without them it has no score, however long one waits. */
export const hasCases = (run: Pick<Run, 'steps'>): boolean => run.steps.length === 0 || run.steps.includes('behavior');

/** Why a run cannot be a side of a comparison or a baseline, or null when it can. */
export function scoreProblem(run: Pick<Run, 'name' | 'overallScore' | 'steps'>): string | null {
  if (run.overallScore !== null) return null;
  return i18next.t(hasCases(run) ? 'compare.withoutScore' : 'compare.withoutCases', { name: named(run.name) });
}

/** Why these runs cannot be compared, or null when they can. */
export function compareProblem(runs: readonly Compared[]): string | null {
  if (runs.length !== 2) return i18next.t('compare.needTwo');
  if (runs[0]!.tenantId !== runs[1]!.tenantId) return i18next.t('compare.otherTenant');
  return runs.map(scoreProblem).filter((x) => x !== null).join(' ') || null;
}

const startOf = (run: Pick<Run, 'startedUtc' | 'createdUtc'>): number => Date.parse(run.startedUtc ?? run.createdUtc);

/** The older run is what the newer one is measured against, whatever the order of the list. */
export function olderFirst<R extends Pick<Run, 'startedUtc' | 'createdUtc'>>(runs: readonly R[]): R[] {
  return [...runs].sort((a, b) => startOf(a) - startOf(b));
}

/** Why these runs cannot be exported in one file, or null when they can. */
export function exportProblem(runs: readonly Pick<Run, 'name' | 'tenantId' | 'hasReport'>[]): string | null {
  if (new Set(runs.map((r) => r.tenantId)).size > 1) return i18next.t('validation.severalTenants');
  return runs.filter((r) => !r.hasReport).slice(0, 3).map((r) => i18next.t('validation.noReport', { name: named(r.name) })).join(' ') || null;
}
