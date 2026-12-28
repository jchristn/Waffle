import { useCallback, useState } from 'react';
import { Link } from 'react-router-dom';
import Icon from '../components/Icon.tsx';
import PageHeader from '../components/PageHeader.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useLiveReload } from '../hooks/useLive.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import TestTable from './tests/TestTable.tsx';

/** Every test that a run can use, built in or written here. */
export default function Tests() {
  const { t } = useText();
  const { can } = useSession();
  const [version, setVersion] = useState(0);
  const reload = useCallback(() => setVersion((n) => n + 1), []);
  useLiveReload(['suite.updated'], reload);
  return (
    <>
      <PageHeader page="tests">{can('tenantAdministrator') && <Link className="btn btn-primary" to="/tests/new" {...hint(t('testHint.new'), t('tests.new'))}><Icon name="plus" />{t('tests.new')}</Link>}</PageHeader>
      <TestTable title={t('tests.all')} about={t('testHint.all')} version={version} onChanged={reload} />
    </>
  );
}
