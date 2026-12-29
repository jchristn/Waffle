import { useCallback, useState } from 'react';
import { Link } from 'react-router-dom';
import Icon from '../components/Icon.tsx';
import PageHeader from '../components/PageHeader.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useLiveReload } from '../hooks/useLive.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { Notice } from '../components/States.tsx';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import TestTable, { useAskFirst } from './tests/TestTable.tsx';

/** Every test that a run can use, built in or written here. */
export default function Tests() {
  const { t } = useText();
  const { api, can } = useSession();
  const { confirm } = useFeedback();
  const [version, setVersion] = useState(0);
  const reload = useCallback(() => setVersion((n) => n + 1), []);
  useLiveReload(['suite.updated'], reload);
  // Another version asks again, because an action in the table changes the count.
  const { data: changes } = useRemote(useCallback((s: AbortSignal) => { void version; return api.testChanges(null, s); }, [api, version]));
  const { restoreAll } = useAskFirst(reload);
  const count = changes?.changedTests ?? 0, hash = changes?.changesHash;
  const restore = async () => { if (hash && (await confirm({ title: t('tests.restoreAllTitle'), message: t('tests.restoreAllBody', { count }), action: t('tests.restoreAll'), danger: true }))) await restoreAll(hash, count); };
  return (
    <>
      <PageHeader page="tests">{can('tenantAdministrator') && <Link className="btn btn-primary" to="/tests/new" {...hint(t('testHint.new'), t('tests.new'))}><Icon name="plus" />{t('tests.new')}</Link>}</PageHeader>
      {count > 0 && (
        <Notice action={can('tenantAdministrator') && hash ? <button type="button" className="btn btn-small" {...hint(t('testHint.restoreAll'), t('tests.restoreAll'))} onClick={() => void restore()}>{t('tests.restoreAll')}</button> : undefined}>
          {t('tests.changesNow', { count })} {changes!.testsOff > 0 && t('tests.offNow', { count: changes!.testsOff })} <Link to="/tests?changed=true" {...hint(t('testHint.showChanged'), t('tests.showChanged'))}>{t('tests.showChanged')}</Link>
        </Notice>
      )}
      <TestTable title={t('tests.all')} about={t('testHint.all')} version={version} onChanged={reload} />
    </>
  );
}
