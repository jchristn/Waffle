import { useId, useState } from 'react';
import Modal from './Modal.tsx';
import type { ExportFormat } from '../api/types.ts';
import { useText } from '../i18n/useText.ts';

/** The formats of the server, the one for people first. */
const FORMATS: readonly ExportFormat[] = ['markdown', 'json'];

/** Asks for the format of a file and says who can read it. `count` is the number of runs. */
export default function ExportDialog({ title, subtitle, count = 1, onExport, onClose }: { title: string; subtitle?: string; count?: number; onExport: (format: ExportFormat) => void; onClose: () => void }) {
  const { t } = useText();
  const id = useId();
  const [format, setFormat] = useState<ExportFormat>('markdown');
  return (
    <Modal
      title={title} subtitle={subtitle} size="small" onClose={onClose}
      footer={<><button type="button" className="btn" data-hint={t('hint.cancel')} onClick={onClose}>{t('common.cancel')}</button><button type="submit" form={`${id}-form`} className="btn btn-primary" data-hint={t('hint.exportStart')}>{t('export.start')}</button></>}
    >
      <form id={`${id}-form`} className="form" onSubmit={(e) => { e.preventDefault(); onExport(format); }}>
        <fieldset className="stack-sm">
          <legend data-hint={t('hint.exportFormat')}>{t('export.format')}</legend>
          {FORMATS.map((f) => (
            <div key={f} className="field">
              <label className="check" data-hint={t(`export.${f}Help`)}><input type="radio" name="format" value={f} checked={format === f} data-autofocus={format === f || undefined} aria-describedby={`${id}-${f}`} onChange={() => setFormat(f)} /><strong>{t(`export.${f}`)}</strong></label>
              <p id={`${id}-${f}`} className="field-help">{t(`export.${f}Help`)}</p>
            </div>
          ))}
        </fieldset>
        {count > 1 && <p className="muted small">{t('export.zip', { count })}</p>}
      </form>
    </Modal>
  );
}
