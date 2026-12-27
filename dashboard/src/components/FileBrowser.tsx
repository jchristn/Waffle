import { useCallback, useState } from 'react';
import type { PackFile, SuiteFile } from '../api/types.ts';
import { useSession } from '../context/SessionContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import { formatBytes, formatUnit } from '../i18n/formatters.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import CodeViewer from './CodeViewer.tsx';
import { Empty, ErrorState, Loading, Notice } from './States.tsx';

const TEXT_LIMIT = 1_000_000;

/** Files of a stored suite or pack. A file is read when it is chosen, and shown as text. */
export default function FileBrowser({ kind, id }: { kind: 'suites' | 'packs'; id: string }) {
  const { t } = useText();
  const { api } = useSession();
  const [file, setFile] = useState<SuiteFile | PackFile | null>(null);
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.files(kind, id, { maxResults: 1000 }, s), [api, kind, id]));
  const chosen = file?.id ?? '';
  const content = useRemote(useCallback(async (s: AbortSignal): Promise<string | null> => {
    if (chosen === '') return null;
    if (kind === 'suites') return (await api.suiteFile(id, chosen, s)).content ?? '';
    const blob = await api.packFile(id, chosen, s);
    return blob.slice(0, TEXT_LIMIT).text();
  }, [api, kind, id, chosen]));
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  return (
    <div className="split">
      <nav className="panel side-list" aria-label={t('files.title')}>
        {data.objects.map((f) => <button key={f.id} type="button" className="nav-item" {...hint(`${t('hint.file')}\n${formatUnit(f.sizeBytes, 'byte')}`, f.path)} aria-current={f.id === chosen ? 'page' : undefined} onClick={() => setFile(f)}><span className="wrap-anywhere ltr">{f.path}</span><span className="muted small nowrap">{formatBytes(f.sizeBytes)}</span></button>)}
        {data.recordsRemaining > 0 && <Notice tone="warning">{t('common.moreNotShown', { count: data.recordsRemaining })}</Notice>}
      </nav>
      <div>
        {!file ? <Empty title={t('files.choose')} icon="book" /> : content.error ? <ErrorState error={content.error} onRetry={content.reload} /> : content.loading || content.data === null ? <Loading /> : content.data.includes('\u0000') ? <Empty title={t('files.binary')} /> : <CodeViewer key={chosen} text={content.data} title={file.path} pretty={false} maxHeight={620} truncatedFrom={file.sizeBytes > TEXT_LIMIT ? file.sizeBytes : null} />}
      </div>
    </div>
  );
}
