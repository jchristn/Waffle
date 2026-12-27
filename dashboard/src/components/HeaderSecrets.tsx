import { useState, type ReactNode } from 'react';
import type { Option } from './Form.tsx';
import Icon from './Icon.tsx';
import { readHeaderSecrets, writeHeaderSecrets, type HeaderSecret } from '../utils/headers.ts';
import { fieldHelp, hint } from '../i18n/hints.ts';
import { labelFor, useText } from '../i18n/useText.ts';

const MOST = 32;

/** Extra headers that take their value from a stored secret: a name and a secret in each row. */
export default function HeaderSecrets({ id, label, help, problem, value, choices, onChange, onLeave, children }: {
  id: string; label: string; help?: string; problem?: string; value: string; choices: readonly Option[]; onChange: (value: string) => void; onLeave: () => void; children?: ReactNode;
}) {
  const { t } = useText();
  const [added, setAdded] = useState(-1);
  const rows = readHeaderSecrets(value);
  const change = (next: readonly HeaderSecret[]) => onChange(writeHeaderSecrets(next));
  const edit = (at: number, part: Partial<HeaderSecret>) => change(rows.map((r, i) => (i === at ? { ...r, ...part } : r)));
  const describedBy = [help && `${id}-help`, problem && `${id}-error`].filter(Boolean).join(' ') || undefined;
  return (
    <fieldset id={id} className="header-secrets" aria-describedby={describedBy}>
      <legend {...hint(help ?? fieldHelp('headerSecrets'), label)}>{label}</legend>
      {rows.map((r, i) => (
        <div key={i} className="header-secret" role="group" aria-label={t('subject.headerRow', { number: i + 1 })}>
          <input {...hint(t('hint.headerName'), t('subject.headerName'))} type="text" dir="ltr" autoComplete="off" autoFocus={i === added} aria-label={t('subject.headerName')} placeholder={t('subject.headerName')} maxLength={128} value={r.name} aria-invalid={problem ? true : undefined} onBlur={onLeave} onChange={(e) => edit(i, { name: e.target.value })} />
          <select {...hint(t('hint.headerSecret'), labelFor('field', 'secretId'))} aria-label={labelFor('field', 'secretId')} value={r.secretId} aria-invalid={problem ? true : undefined} onBlur={onLeave} onChange={(e) => edit(i, { secretId: e.target.value })}>
            <option value="">{t('form.choose')}</option>
            {r.secretId !== '' && !choices.some((c) => c.value === r.secretId) && <option value={r.secretId}>{r.secretId}</option>}
            {choices.map((c) => <option key={c.value} value={c.value}>{c.label}</option>)}
          </select>
          <button type="button" className="icon-btn" aria-label={t('subject.headerRemove', { number: i + 1 })} {...hint(t('hint.headerRemove'), t('subject.headerRemove', { number: i + 1 }))} onClick={() => { setAdded(-1); change(rows.filter((_, k) => k !== i)); }}><Icon name="close" /></button>
        </div>
      ))}
      <button type="button" className="btn btn-small" data-hint={t('hint.headerAdd', { max: MOST })} disabled={rows.length >= MOST} onClick={() => { setAdded(rows.length); change([...rows, { name: '', secretId: '' }]); }}><Icon name="plus" size={13} />{t('subject.headerAdd')}</button>
      {help && <p id={`${id}-help`} className="field-help">{help}</p>}
      {problem && <p id={`${id}-error`} className="field-error"><Icon name="alert" size={12} />{problem}</p>}
      {children}
    </fieldset>
  );
}
