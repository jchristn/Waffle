import { toApiError } from '../../api/errors.ts';
import type { Run } from '../../api/types.ts';
import i18next from '../../i18n/index.ts';
import { formatList, formatNumber } from '../../i18n/formatters.ts';
import { errorText } from '../../utils/errorText.ts';
import { isActive } from './runState.ts';

type Named = Pick<Run, 'id' | 'name' | 'state' | 'pinned'>;

/** Why a run stays, or null when it can be deleted. The server also refuses runs that a baseline uses. */
export function keptReason(run: Pick<Run, 'state' | 'pinned'>): string | null {
  return run.pinned ? i18next.t('error.pinned') : isActive(run) ? i18next.t('run.deleteActive') : null;
}

/** The server's reason, in words that fit the deletion of a run. */
export function deleteProblem(error: unknown): string {
  const failure = toApiError(error);
  return failure.code === 'inUse' ? i18next.t('run.usedByBaseline') : failure.code === 'invalidState' ? i18next.t('run.deleteActive') : errorText(failure);
}

export interface Deletion { deleted: number; failed: { name: string; reason: string }[] }

/** Delete runs one after another. A refusal does not stop the others, and a run that is already gone counts as deleted. */
export async function deleteRuns(runs: readonly Named[], remove: (id: string) => Promise<unknown>): Promise<Deletion> {
  const result: Deletion = { deleted: 0, failed: [] };
  for (const run of runs) {
    try {
      await remove(run.id);
      result.deleted += 1;
    } catch (e) {
      const { status, code } = toApiError(e);
      if (code === 'notFound') result.deleted += 1;
      else result.failed.push({ name: run.name, reason: deleteProblem(e) });
      // Signed out: every other call would fail the same way.
      if (status === 401) break;
    }
  }
  return result;
}

const NAMED = 5;

/** Names of runs for a sentence, with the number of those left out. */
export function namesOf(names: readonly string[]): string {
  const shown = names.slice(0, NAMED).map((n) => `\u2068${n}\u2069`);
  return formatList(names.length > NAMED ? [...shown, i18next.t('run.others', { count: names.length - NAMED, value: formatNumber(names.length - NAMED) })] : shown);
}

/** What was not deleted, grouped by reason. */
export function failureText(failed: Deletion['failed']): string {
  const reasons = [...new Set(failed.map((f) => f.reason))];
  return reasons.map((r) => `${namesOf(failed.filter((f) => f.reason === r).map((f) => f.name))}: ${r}`).join(' ');
}
