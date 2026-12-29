import { Notice } from '../../components/States.tsx';
import type { TestChange, TestDetail } from '../../api/types.ts';
import { useText } from '../../i18n/useText.ts';
import { formatDateTime } from '../../i18n/formatters.ts';
import { hint } from '../../i18n/hints.ts';
import { problemText } from './problemText.ts';

/** What differs from the original, one sentence each. */
function differences(t: ReturnType<typeof useText>['t'], change: TestChange): string[] {
  const counts: Record<string, number> = { casesAdded: change.casesAdded, casesChanged: change.casesChanged, casesRemoved: change.casesRemoved };
  return change.differences.map((x) => t(`testDifference.${x}`, { count: counts[x] ?? 1 }));
}

/** Says of a test that comes with Waffle that it can be changed, or what somebody changed, and how to go back. */
export default function ChangeBanner({ test, canChange, onRestore, onTurnOn }: { test: TestDetail; canChange: boolean; onRestore: () => void; onTurnOn: () => void }) {
  const { t } = useText();
  const { change } = test;
  if (!change) return canChange ? <p className="muted factory-note">{t('testChange.canChange')}</p> : null;
  // The title says already that a test is off.
  const said = differences(t, { ...change, differences: change.differences.filter((x) => x !== 'off') });
  return (
    <Notice tone={test.enabled ? 'info' : 'warning'}>
      <strong>{t(test.enabled ? 'testChange.title' : 'testChange.titleOff')}</strong>
      {said.length > 0 && <ul className="plain change-list">{said.map((x) => <li key={x}>{x}</li>)}</ul>}
      <p>{change.changedByName ? t('testChange.by', { name: change.changedByName, time: formatDateTime(change.updatedUtc) }) : t('testChange.at', { time: formatDateTime(change.updatedUtc) })} {t('testChange.notRanked')} {t('testChange.kept')}</p>
      {change.baseVersion !== change.suiteVersion && <p>{t('testChange.updated', { from: change.baseVersion, to: change.suiteVersion })}</p>}
      {change.problems.length > 0 && <><strong>{t('testChange.problems')}</strong><ul>{change.problems.map((p, i) => <li key={i}>{problemText(p)}</li>)}</ul></>}
      {canChange && (
        <div className="row conflict-actions">
          {!test.enabled && <button type="button" className="btn btn-small" {...hint(t('testHint.turnOn'), t('tests.turnOn'))} onClick={onTurnOn}>{t('tests.turnOn')}</button>}
          <button type="button" className="btn btn-small" {...hint(t('testHint.restore'), t('tests.restore'))} onClick={onRestore}>{t('tests.restore')}</button>
        </div>
      )}
    </Notice>
  );
}
