import { useCallback } from 'react';
import type { TestSetInfo } from '../../api/types.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatDate, formatNumber } from '../../i18n/formatters.ts';
import { useText } from '../../i18n/useText.ts';
import type { useAnalyticsFilter } from './common.tsx';

const ORIGINAL = 'original';

/** What a set of tests is called: the originals, or how many tests somebody changed and when it was used last. */
export function setName(t: ReturnType<typeof useText>['t'], x: TestSetInfo): string {
  const runs = t('testSets.runs', { count: x.runs, value: formatNumber(x.runs) });
  return x.tests === ORIGINAL ? `${t('testSets.original')} (${runs})` : `${t('testSets.changed', { count: x.changedTests.length })} (${runs}, ${formatDate(x.lastUtc)})`;
}

/** The choice between the original tests and each set of changes. Results are never mixed. Nobody is asked while there is only one. */
export function useTestSets(filter: ReturnType<typeof useAnalyticsFilter>) {
  const { t } = useText();
  const { api } = useSession();
  // This list has an order of its own, so none is asked for.
  const { data } = useRemote(useCallback((s: AbortSignal) => api.list('analytics/test-sets', { maxResults: 1000 }, s), [api]));
  const sets = data?.objects ?? [], asked = filter.value('tests');
  const usual = sets.find((x) => x.tests === ORIGINAL)?.tests ?? sets[0]?.tests ?? ORIGINAL;
  const chosen = sets.some((x) => x.tests === asked) ? asked : usual;
  const others = sets.filter((x) => x.tests !== chosen);
  return {
    /** For the query. The server takes the originals without it. */
    tests: chosen === ORIGINAL ? undefined : chosen,
    selects: sets.length < 2 ? [] : [{ name: 'tests', label: t('testSets.title'), hint: t('testHint.testSets'), any: setName(t, sets.find((x) => x.tests === usual)!), choices: sets.filter((x) => x.tests !== usual).map((x) => ({ value: x.tests, label: setName(t, x) })) }],
    /** Runs that this page leaves out. */
    elsewhere: others.reduce((sum, x) => sum + x.runs, 0),
  };
}
