import { useCallback, useState } from 'react';
import CodeViewer from './CodeViewer.tsx';
import Icon from './Icon.tsx';
import Modal from './Modal.tsx';
import { ErrorState, Loading, Notice } from './States.tsx';
import type { Payload } from '../api/types.ts';
import { useSession } from '../context/SessionContext.tsx';
import { useRemote } from '../hooks/useRemote.ts';
import { formatBytes, formatDateTime, formatUnit } from '../i18n/formatters.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

const SHOW_LIMIT = 2_000_000;

export interface PayloadText { payload: Payload; text: string; /** The caller may not read it. */ withheld?: boolean }

/** Loads stored content when it is first shown, never before. */
export function usePayload(id: string | null | undefined) {
  const { api, identity } = useSession();
  const allowed = identity?.canReadContent !== false;
  return useRemote(useCallback(async (signal: AbortSignal): Promise<PayloadText | null> => {
    if (!id) return null;
    const payload = await api.payload(id, signal);
    if (payload.expiredUtc) return { payload, text: '' };
    // The server would refuse, and a refusal is no news here.
    if (!allowed) return { payload, text: '', withheld: true };
    const blob = await api.payloadContent(id, signal);
    return { payload, text: await blob.slice(0, SHOW_LIMIT).text() };
  }, [api, id, allowed]));
}

/** Stored content as text. */
export function PayloadContent({ id, title, maxHeight }: { id: string; title: string; maxHeight?: number }) {
  const { t } = useText();
  const { data, error, reload } = usePayload(id);
  if (error) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  if (data.payload.expiredUtc) return <Notice tone="warning">{t('payload.expired', { date: formatDateTime(data.payload.expiredUtc) })}</Notice>;
  if (data.withheld) return <Notice>{t('missing.withheld')}</Notice>;
  return <CodeViewer text={data.text} title={title} maxHeight={maxHeight} truncatedFrom={data.payload.sizeBytes > SHOW_LIMIT ? data.payload.sizeBytes : null} />;
}

/** A button that opens stored content in a dialog. */
export default function PayloadButton({ id, name }: { id: string; name: string }) {
  const { t } = useText();
  const [open, setOpen] = useState(false);
  return (
    <>
      <button type="button" className="btn btn-small" {...hint(t('hint.payloadOpen'), name)} onClick={() => setOpen(true)}><Icon name="eye" size={13} />{t('payload.open')}</button>
      {open && <Modal title={name} subtitle={<PayloadFacts id={id} />} size="large" onClose={() => setOpen(false)}><PayloadContent id={id} title={name} maxHeight={600} /></Modal>}
    </>
  );
}

function PayloadFacts({ id }: { id: string }) {
  const { t } = useText();
  const { api } = useSession();
  const { data } = useRemote(useCallback((signal: AbortSignal) => api.payload(id, signal), [api, id]));
  return <span className="ltr" data-hint={t('hint.payloadFacts') + (data ? `\n${formatUnit(data.sizeBytes, 'byte')}` : '')}>{data ? `${data.contentType}, ${formatBytes(data.sizeBytes)}, ${data.hash.slice(0, 16)}` : id}</span>;
}
