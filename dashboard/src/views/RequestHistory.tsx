import { useCallback, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { choiceFilter, columnsFor, numberFilter, searchFilter, textFilter, timeFilters, withCell } from '../components/columns.tsx';
import Badge, { Tag } from '../components/Badge.tsx';
import CodeViewer from '../components/CodeViewer.tsx';
import { CopyableId } from '../components/CopyButton.tsx';
import DataTable from '../components/DataTable.tsx';
import Icon from '../components/Icon.tsx';
import Modal from '../components/Modal.tsx';
import PageHeader from '../components/PageHeader.tsx';
import { RecordFields } from '../components/RecordInspector.tsx';
import { ErrorState, Loading, Notice } from '../components/States.tsx';
import Tile from '../components/Tile.tsx';
import ColumnChart from '../charts/ColumnChart.tsx';
import type { RequestHistoryEntry } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import { formatAxisTime, formatBytes, formatDateTime, formatDuration, formatNumber, formatPercent, formatUnit } from '../i18n/formatters.ts';
import { fieldHelp, fieldHint, hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

const METHODS = ['GET', 'POST', 'PUT', 'PATCH', 'DELETE'];
/** Range name, bucket length in minutes and number of buckets. */
export const RANGES = { hour: [1, 60], day: [15, 96], week: [120, 84], month: [360, 120] } as const;
type RangeName = keyof typeof RANGES;
const FILTERS = ['search', 'method', 'statusCode', 'minStatusCode', 'maxStatusCode', 'userId', 'requestId', 'traceId', 'createdAfterUtc', 'createdBeforeUtc'];

/** Start and end on whole buckets, so a reload asks about the same bars. */
export function rangeOf(name: RangeName, now: number): { fromUtc: string; toUtc: string; bucketMinutes: number } {
  const [minutes, count] = RANGES[name];
  const step = minutes * 60000;
  const to = Math.ceil(now / step) * step;
  return { fromUtc: new Date(to - count * step).toISOString(), toUtc: new Date(to).toISOString(), bucketMinutes: minutes };
}

export default function RequestHistory() {
  const { t } = useText();
  const { api } = useSession();
  const { confirm, notify, notifyError } = useFeedback();
  const [params, setParams] = useSearchParams();
  const range: RangeName = (Object.keys(RANGES) as RangeName[]).find((r) => r === params.get('range')) ?? 'day';
  const [version, setVersion] = useState(0);
  const [open, setOpen] = useState<RequestHistoryEntry | null>(null);
  const filter = Object.fromEntries(FILTERS.map((f) => [f, params.get(f) ?? '']).filter(([, v]) => v !== ''));
  const { search = '', method = '', statusCode = '', userId = '' } = filter;
  const summary = useRemote(useCallback((s: AbortSignal) => { void version; return api.historySummary({ ...rangeOf(range, Date.now()), search, method, statusCode, userId }, s); }, [api, range, version, search, method, statusCode, userId]), 60000);
  const span = RANGES[range][0] * RANGES[range][1] * 60000;
  const refresh = () => setVersion((n) => n + 1);

  const remove = async (one?: RequestHistoryEntry) => {
    const stated = Object.entries(filter).map(([k, v]) => `${k} = ${v}`).join(', ');
    const message = one ? t('history.deleteOne') : stated === '' ? t('history.deleteAll') : t('history.deleteMatching', { filter: stated });
    if (!(await confirm({ title: t('history.deleteTitle'), message, action: t('common.delete'), danger: true }))) return;
    try {
      if (one) await api.remove('request-history', one.id);
      // The server refuses to delete without a filter, so everything means everything until now.
      else { const r = await api.deleteHistory(Object.keys(filter).length > 0 ? filter : { createdBeforeUtc: new Date().toISOString() }); notify('success', t('history.deleted', { count: r.deletedCount, value: formatNumber(r.deletedCount) })); }
      refresh();
    } catch (e) { notifyError(e); }
  };
  let columns = columnsFor<RequestHistoryEntry>('createdUtc=created', 'method', '!path', 'statusCode', 'durationMs=duration', 'principal', 'sourceIp', '-url', '-requestId', '-traceId', '-requestBodyBytes', '-responseBodyBytes');
  columns = withCell(columns, 'method', (r) => <Tag mono help={t('hint.historyMethod')}>{r.method}</Tag>, { help: t('hint.historyMethod') });
  columns = withCell(columns, 'path', (r) => <button type="button" className="btn btn-link ltr mono" {...hint(t('hint.historyPath'), r.path)} onClick={() => setOpen(r)}>{r.path}</button>);
  columns = withCell(columns, 'statusCode', (r) => <Badge tone={r.statusCode < 400 ? 'good' : r.statusCode < 500 ? 'warn' : 'bad'} text={String(r.statusCode)} help={t('hint.historyStatus')} />, { help: t('hint.historyStatus') });
  const s = summary.data;
  return (
    <>
      <PageHeader page="requestHistory">
        <button type="button" className="btn" {...hint(t('hint.historyRefresh'), t('common.refresh'))} onClick={refresh}><Icon name="refresh" />{t('common.refresh')}</button>
        <button type="button" className="btn btn-danger" {...hint(t('hint.historyDelete'), Object.keys(filter).length > 0 ? t('history.deleteFiltered') : t('history.deleteEvery'))} onClick={() => void remove()}><Icon name="close" />{Object.keys(filter).length > 0 ? t('history.deleteFiltered') : t('history.deleteEvery')}</button>
      </PageHeader>
      <div className="segmented" role="group" aria-label={t('analytics.range')}>{(Object.keys(RANGES) as RangeName[]).map((r) => <button key={r} type="button" {...hint(t(`hint.historyRange.${r}`), t(`history.range.${r}`))} aria-pressed={r === range} onClick={() => setParams((old) => { const p = new URLSearchParams(old); p.set('range', r); return p; }, { replace: true })}>{t(`history.range.${r}`)}</button>)}</div>
      {summary.error && !s ? <ErrorState error={summary.error} onRetry={summary.reload} /> : !s ? <Loading /> : (
        <>
          <div className="tiles">
            <Tile label={t('history.total')} hint={t('hint.history.total')} value={formatNumber(s.totalCount)} />
            <Tile label={t('history.success')} hint={t('hint.history.success')} value={formatNumber(s.totalSuccess)} />
            <Tile label={t('history.failure')} hint={t('hint.history.failure')} value={formatNumber(s.totalFailure)} note={s.totalCount > 0 ? formatPercent(s.totalFailure / s.totalCount) : undefined} />
            <Tile label={t('history.average')} hint={`${formatUnit(s.averageDurationMs, 'millisecond')}\n${t('hint.history.average')}`} value={formatDuration(s.averageDurationMs)} />
          </div>
          <ColumnChart
            title={t('history.activity')} help={t('hint.history.activity')} xName={t('chart.time')} format={(v) => formatNumber(v)}
            parts={[{ name: t('history.success'), color: 'var(--series-1)' }, { name: t('history.failure'), color: 'var(--status-critical)' }]}
            data={s.buckets.map((b) => ({ key: b.bucketStartUtc, label: `${formatDateTime(b.bucketStartUtc)} - ${formatDateTime(b.bucketEndUtc)}`, axis: formatAxisTime(b.bucketStartUtc, span), values: [b.successCount, b.failureCount], extra: [{ name: t('history.average'), value: formatDuration(b.averageDurationMs) }] }))}
            onPick={(d) => { const b = s.buckets.find((x) => x.bucketStartUtc === d.key); if (b) setParams((old) => { const p = new URLSearchParams(old); p.set('createdAfterUtc', b.bucketStartUtc); p.set('createdBeforeUtc', b.bucketEndUtc); p.delete('page'); return p; }, { replace: true }); }}
          />
        </>
      )}
      <DataTable
        id="history" version={version} defaultSort="-createdUtc" load={useCallback((q, sig) => api.list('request-history', q, sig), [api])} rowId={(r) => r.id} rowName={(r) => `${r.method} ${r.path}`} onOpen={setOpen} columns={columns}
        filters={[searchFilter(), { ...choiceFilter('method', 'method', METHODS), choices: METHODS.map((m) => ({ value: m, label: m })) }, numberFilter('statusCode', 100, 599, true), numberFilter('minStatusCode', 100, 599, true), numberFilter('maxStatusCode', 100, 599, true), textFilter('userId'), textFilter('requestId'), textFilter('traceId'), ...timeFilters()]}
        actions={(r) => [{ label: t('common.view'), hint: t('hint.historyView'), icon: 'eye', onSelect: () => setOpen(r) }, { label: t('common.delete'), hint: t('hint.historyDeleteOne'), icon: 'close', danger: true, onSelect: () => void remove(r) }]}
        empty={{ title: t('resource.none', { page: t('nav.requestHistory') }), icon: 'history' }}
      />
      {open && <HistoryDetail id={open.id} title={`${open.method} ${open.path}`} onClose={() => setOpen(null)} />}
    </>
  );
}

/** Lists leave out headers and bodies, so the entry is read again when it is opened. */
function HistoryDetail({ id, title, onClose }: { id: string; title: string; onClose: () => void }) {
  const { t, label } = useText();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.get('request-history', id, s), [api, id]));
  const headers = (h: Record<string, string>) => Object.entries(h).map(([k, v]) => `${k}: ${v}`).join('\n');
  const body = (text: string | null, bytes: number, cut: boolean, name: string) => (text ? <CodeViewer title={name} text={text} truncatedFrom={cut ? bytes : null} /> : <p className="muted small">{name}: {t('history.noBody')}</p>);
  return (
    <Modal title={title} about={t('hint.historyDialog')} subtitle={<CopyableId value={id} />} size="large" onClose={onClose}>
      {error ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : (
        <>
          <dl className="facts">
            <div {...hint(t('hint.historyStatus'), label('field', 'statusCode'))}><dt>{label('field', 'statusCode')}</dt><dd>{data.statusCode}</dd></div><div {...hint(`${formatUnit(data.durationMs, 'millisecond')}\n${fieldHelp('durationMs')}`, label('field', 'durationMs'))}><dt>{label('field', 'durationMs')}</dt><dd>{formatDuration(data.durationMs)}</dd></div>
            <div {...fieldHint('principal')}><dt>{label('field', 'principal')}</dt><dd>{data.principal ?? '-'}</dd></div><div {...hint(`${formatUnit(data.responseBodyBytes, 'byte')}\n${fieldHelp('responseBodyBytes')}`, label('field', 'responseBodyBytes'))}><dt>{label('field', 'responseBodyBytes')}</dt><dd>{formatBytes(data.responseBodyBytes)}</dd></div>
            <div {...fieldHint('traceId')}><dt>{label('field', 'traceId')}</dt><dd><CopyableId value={data.traceId} /></dd></div>
          </dl>
          <Notice>{t('history.redacted')}</Notice>
          <CodeViewer title={label('field', 'requestHeaders')} text={headers(data.requestHeaders)} pretty={false} maxHeight={200} />
          {body(data.requestBody, data.requestBodyBytes, data.requestBodyTruncated, label('field', 'requestBody'))}
          <CodeViewer title={label('field', 'responseHeaders')} text={headers(data.responseHeaders)} pretty={false} maxHeight={200} />
          {body(data.responseBody, data.responseBodyBytes, data.responseBodyTruncated, label('field', 'responseBody'))}
          <details><summary data-hint={t('hint.historyFields')}>{t('inspector.allFields')}</summary><RecordFields kind="RequestHistoryEntry" record={data} /></details>
        </>
      )}
    </Modal>
  );
}
