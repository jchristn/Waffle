import { useCallback } from 'react';
import Badge from '../components/Badge.tsx';
import FieldValue, { fieldsOf } from '../components/FieldValue.tsx';
import PageHeader from '../components/PageHeader.tsx';
import { ErrorState, Loading, Notice } from '../components/States.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import { useText } from '../i18n/useText.ts';
import { RestartButton } from './Settings.tsx';

export default function Server() {
  const { t, label } = useText();
  const { api, can } = useSession();
  const { data, error, reload } = useRemote(useCallback(async (s: AbortSignal) => { const [info, ready] = await Promise.all([api.serverInfo(s), api.ready(s)]); return { info, ready }; }, [api]), 30000);
  return (
    <>
      <PageHeader page="server">{can('systemAdministrator') && <RestartButton onBack={reload} />}</PageHeader>
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : (
        <>
          {data.info.developmentKeys && <Notice tone="warning">{t('server.developmentKeys')}</Notice>}
          {data.info.contentWarning && <Notice tone="warning">{t('server.contentWarning')}</Notice>}
          <section className="panel"><h2>{t('home.health')}</h2><dl className="facts"><div><dt>{t('shell.server')}</dt><dd><Badge status={data.ready.status} /></dd></div>{Object.entries(data.ready.checks).filter(([name]) => name !== 'server').map(([k, v]) => <div key={k}><dt>{label('health', k)}</dt><dd><Badge status={v === 'ok' ? 'ok' : 'error'} text={v === 'ok' ? undefined : label('error', v)} /></dd></div>)}</dl></section>
          <section className="panel"><h2>{t('server.about')}</h2><dl className="facts">{fieldsOf('ServerInfo').map((f) => <div key={f.name}><dt>{label('field', f.name)}</dt><dd><FieldValue name={f.name} value={(data.info as unknown as Record<string, unknown>)[f.name]} /></dd></div>)}</dl></section>
        </>
      )}
    </>
  );
}
