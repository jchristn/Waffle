import { useCallback, useState } from 'react';
import { Link } from 'react-router-dom';
import { ErrorState, Loading } from '../../components/States.tsx';
import Modal from '../../components/Modal.tsx';
import { PayloadContent } from '../../components/PayloadView.tsx';
import { missingReason, RecordFields } from '../../components/RecordInspector.tsx';
import type { ModelRequest, RequestAttempt } from '../../api/types.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatDuration, formatNumber } from '../../i18n/formatters.ts';
import { fieldHelp, hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { durationHint } from './exact.ts';

type Stage = 'limiterWaitMs' | 'rateLimitWaitMs' | 'dnsMs' | 'connectMs' | 'tlsMs' | 'headersMs' | 'firstByteMs' | 'firstOutputMs' | 'lastOutputMs' | 'totalMs';
const STAGES: readonly Stage[] = ['limiterWaitMs', 'rateLimitWaitMs', 'dnsMs', 'connectMs', 'tlsMs', 'headersMs', 'firstByteMs', 'firstOutputMs', 'lastOutputMs', 'totalMs'];

/** Milestones of one attempt on its own scale. A missing time is named as missing, never drawn as zero. */
export function AttemptTiming({ attempt }: { attempt: RequestAttempt }) {
  const { t, label } = useText();
  const top = Math.max(1, ...STAGES.map((s) => attempt[s] ?? 0));
  return (
    <ul className="bars attempt" aria-label={t('request.timing')}>
      {STAGES.map((s) => {
        const v = attempt[s];
        return <li key={s} className="bar-row" {...hint(v === null ? missingReason(attempt as unknown as Record<string, unknown>, s) : durationHint(v, fieldHelp(s)), label('field', s))}><span className="bar-name">{label('field', s)}</span><span className="bar-track" dir="ltr">{v !== null && <span className="bar-fill" style={{ width: `${(v / top) * 100}%` }} />}</span><span className="bar-value num">{v === null ? <span className="muted">{t('missing.short')}</span> : formatDuration(v)}</span></li>;
      })}
    </ul>
  );
}

/** One model request: its fields, each attempt with timing, and the exact bodies. Bodies load when their tab opens. */
export default function RequestInspector({ request, onClose }: { request: ModelRequest; onClose: () => void }) {
  const { t, label } = useText();
  const { api } = useSession();
  const [tab, setTab] = useState<'attempts' | 'fields' | 'request' | 'response'>('attempts');
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.runList(request.runId, 'attempts', { requestId: request.id, maxResults: 100 }, s), [api, request]));
  const last = data?.objects.at(-1);
  const body = tab === 'request' ? (request.requestPayloadId ?? last?.requestPayloadId) : tab === 'response' ? (request.responsePayloadId ?? last?.responsePayloadId) : null;
  return (
    <Modal title={t('request.title', { model: request.servedModel ?? request.requestedModel ?? '' })} about={t('hint.requestInspector')} subtitle={<span className="row"><span {...hint(label('purposeHelp', request.purpose), label('purpose', request.purpose))}>{label('purpose', request.purpose)}</span><span {...hint(durationHint(request.durationMs, t('hint.requestDuration')), label('field', 'durationMs'))}>{formatDuration(request.durationMs)}</span>{request.trialId && <Link to={`/runs/${request.runId}/trials/${request.trialId}`} data-hint={t('hint.goTrial')} onClick={onClose}>{t('request.openTrial')}</Link>}</span>} size="large" onClose={onClose}>
      <div className="tabs" role="tablist" aria-label={t('inspector.view')}>{(['attempts', 'fields', 'request', 'response'] as const).map((x) => <button key={x} type="button" role="tab" aria-selected={tab === x} {...hint(t(`requestTabHelp.${x}`), t(`request.tab.${x}`))} onClick={() => setTab(x)}>{t(`request.tab.${x}`)}{x === 'attempts' ? ` (${formatNumber(request.attempts)})` : ''}</button>)}</div>
      {tab === 'fields' && <RecordFields kind="ModelRequest" record={request} />}
      {tab === 'attempts' && (error ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : data.objects.length === 0 ? <p className="muted">{t('request.noAttempts')}</p> : data.objects.map((a) => (
        <section key={a.id} className="stack-sm"><h3 {...hint(t('hint.attempt'), t('request.attempt', { number: formatNumber(a.number) }))}>{t('request.attempt', { number: formatNumber(a.number) })}</h3><AttemptTiming attempt={a} /><details><summary data-hint={t('hint.everyField')}>{t('inspector.allFields')}</summary><RecordFields kind="RequestAttempt" record={a} /></details></section>
      )))}
      {(tab === 'request' || tab === 'response') && (body ? <PayloadContent key={body} id={body} title={t(`request.tab.${tab}`)} maxHeight={600} /> : <p className="muted">{t('payload.none')}</p>)}
    </Modal>
  );
}
