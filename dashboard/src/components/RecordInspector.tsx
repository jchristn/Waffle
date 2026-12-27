import { useState } from 'react';
import { JsonViewer } from './CodeViewer.tsx';
import FieldValue, { fieldsOf, isMissing, isWithheld } from './FieldValue.tsx';
import Icon from './Icon.tsx';
import Modal from './Modal.tsx';
import type { RecordKind } from '../api/records.ts';
import i18next from '../i18n/index.ts';
import { formatNumber } from '../i18n/formatters.ts';
import { fieldHelp, hint } from '../i18n/hints.ts';
import { recordText, useText } from '../i18n/useText.ts';

const HIDDEN: ReadonlySet<string> = new Set(['missing', 'contentWithheld', 'report']);

/** Why a value is absent. The record's own reasons come first; otherwise the text says that none was recorded. */
export function missingReason(record: Readonly<Record<string, unknown>>, name: string): string {
  const reasons = record.missing;
  const reason = reasons !== null && typeof reasons === 'object' ? (reasons as Record<string, unknown>)[name] : undefined;
  if (typeof reason === 'string' && reason !== '') return i18next.exists(`missing.${reason}`) ? i18next.t(`missing.${reason}`) : reason;
  if (isWithheld(record, name)) return i18next.t('missing.withheld');
  // An empty list was recorded: there is nothing in it.
  if (Array.isArray(record[name])) return i18next.t('run.noItems');
  return i18next.t('missing.notRecorded');
}

/** Every field of a record, including those without a value and the reason they have none. */
/** For a run this field limits input and output together, for a judge only what it writes. */
const nameOf = (kind: RecordKind, name: string) => (kind === 'Run' && name === 'maxTokens' ? 'totalTokenLimit' : name);

export function RecordFields({ kind, record }: { kind: RecordKind; record: object }) {
  const { t, label } = useText();
  const [showEmpty, setShowEmpty] = useState(true);
  const values = record as Record<string, unknown>;
  const fields = fieldsOf(kind).filter((f) => !HIDDEN.has(f.name));
  const empty = fields.filter((f) => isMissing(values[f.name]));
  return (
    <div className="stack-sm">
      {empty.length > 0 && <label className="check" data-hint={t('hint.showEmpty')}><input type="checkbox" checked={showEmpty} onChange={(e) => setShowEmpty(e.target.checked)} /><span>{t('inspector.showEmpty', { count: empty.length, value: formatNumber(empty.length) })}</span></label>}
      <dl className="record">
        {fields.filter((f) => showEmpty || !isMissing(values[f.name])).map((f) => {
          const absent = isMissing(values[f.name]);
          const help = fieldHelp(f.name);
          const estimated = values.tokensSource === 'estimated' && /^(inputTokens|outputTokens)$/.test(f.name) && !absent;
          return (
            <div key={f.name} data-field={f.name}>
              <dt {...hint(help, label('field', nameOf(kind, f.name)))}><span>{label('field', nameOf(kind, f.name))}</span><code className="ltr">{f.name}</code></dt>
              <dd {...hint(help, label('field', nameOf(kind, f.name)))}>{absent ? <span className="missing"><Icon name="minus" size={12} />{missingReason(values, f.name)}</span> : <><FieldValue name={f.name} value={values[f.name]} />{estimated && <span className="tag" data-hint={t('hint.estimated')}>{label('tokensSource', 'estimated')}</span>}</>}</dd>
            </div>
          );
        })}
      </dl>
    </div>
  );
}

/** Dialog with every field and the JSON as the server sent it. */
export default function RecordInspector({ kind, record, title, onClose }: { kind: RecordKind; record: object; title: string; onClose: () => void }) {
  const { t } = useText();
  const [json, setJson] = useState(false);
  return (
    <Modal title={title} subtitle={recordText(kind)} about={t('hint.inspector')} size="large" onClose={onClose}>
      <div className="segmented" role="group" aria-label={t('inspector.view')}>
        <button type="button" aria-pressed={!json} data-hint={t('hint.inspectorFields')} onClick={() => setJson(false)}>{t('inspector.fields')}</button>
        <button type="button" aria-pressed={json} data-hint={t('hint.inspectorJson')} onClick={() => setJson(true)}>JSON</button>
      </div>
      {json ? <JsonViewer value={record} title={title} maxHeight={640} /> : <RecordFields kind={kind} record={record} />}
    </Modal>
  );
}
