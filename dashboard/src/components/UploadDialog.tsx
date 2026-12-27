import { useMemo, useState } from 'react';
import { Field, FormSummary, useForm, type FieldSpec } from './Form.tsx';
import Modal from './Modal.tsx';
import { toApiError } from '../api/errors.ts';
import { splitTenant, useTenantField } from '../hooks/useTenantField.ts';
import { formatBytes } from '../i18n/formatters.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

/** Choose a file, check it, name it and send it. */
export default function UploadDialog({ title, help, accept, maxBytes, withDescription, onSend, onClose }: { title: string; help: string; accept: string; maxBytes: number; withDescription: boolean; onSend: (file: File, name: string, description: string, tenantId: string | null) => Promise<void>; onClose: () => void }) {
  const { t, label } = useText();
  const tenantField = useTenantField();
  const specs = useMemo<FieldSpec[]>(() => [
    ...(tenantField ? [tenantField] : []),
    { name: 'name', label: label('field', 'name'), type: 'text', format: 'name', required: true, maxLength: 128 },
    { name: 'description', label: label('field', 'description'), type: 'textarea', maxLength: 1024, visible: () => withDescription },
  ], [label, withDescription, tenantField]);
  const form = useForm(specs);
  const [file, setFile] = useState<File | null>(null);
  const [attempted, setAttempted] = useState(false);
  const [busy, setBusy] = useState(false);
  const extension = accept.split(',')[0] ?? '';
  const problem = !file ? t('upload.choose') : !file.name.toLowerCase().endsWith(extension) ? t('upload.type', { type: extension }) : file.size === 0 ? t('upload.empty') : file.size > maxBytes ? t('upload.tooLarge', { size: formatBytes(maxBytes) }) : null;
  const about = hint(t('hint.uploadFile', { type: extension, size: formatBytes(maxBytes) }), t('upload.file'));
  const send = async () => {
    setAttempted(true);
    const values = form.submit();
    if (!values || !file || problem) return;
    setBusy(true);
    try { await onSend(file, String(values.name), String(values.description ?? ''), splitTenant(values).tenantId); } catch (e) { form.setServerError(toApiError(e)); setBusy(false); }
  };
  return (
    <Modal title={title} size="small" onClose={onClose} footer={<><button type="button" className="btn" data-hint={t('hint.cancel')} onClick={onClose}>{t('common.cancel')}</button><button type="submit" form="upload-form" className="btn btn-primary" data-hint={t('hint.uploadSend')} disabled={busy}>{busy ? t('upload.sending') : t('upload.send')}</button></>}>
      <form id="upload-form" className="form" noValidate onSubmit={(e) => { e.preventDefault(); void send(); }}>
        <FormSummary form={form} attempted={attempted} />
        <div className="field">
          <label htmlFor="upload-file" {...about}>{t('upload.file')}</label>
          <input {...about} id="upload-file" type="file" accept={accept} aria-invalid={attempted && problem ? true : undefined} onChange={(e) => { const f = e.target.files?.[0] ?? null; setFile(f); if (f && !form.values.name) form.set('name', f.name.replace(/\.[^.]+$/, '').replace(/[^\p{L}\p{N} ._:/()-]/gu, '-')); }} />
          <p className="field-help">{help}</p>
          {attempted && problem && <p className="field-error" role="alert">{problem}</p>}
        </div>
        {specs.map((s) => <Field key={s.name} spec={s} form={form} />)}
      </form>
    </Modal>
  );
}
