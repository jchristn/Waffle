import { useState } from 'react';
import type { ResolvedSetting } from '../api/types.ts';
import { RUN_SETTINGS } from '../config/runSettings.ts';
import { formatNumber } from '../i18n/formatters.ts';
import { fieldHelp, hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { originText, settingText } from './SettingsEditor.tsx';
import UnlistedOption from './UnlistedOption.tsx';
import LocalTable from './LocalTable.tsx';

/** Settings with their final value and where each came from. */
export default function ResolvedTable({ settings, title, running }: { title: string; /** Steps that run. The settings of the others are folded. Without it, all are shown. */ running?: readonly string[]; settings: readonly (Omit<ResolvedSetting, 'affectsResults'> & { affectsResults: boolean | null })[] }) {
  const { t, label } = useText();
  const [step, setStep] = useState('');
  const [changed, setChanged] = useState(false);
  const [idle, setIdle] = useState(false);
  const isIdle = (s: { step: string }) => running !== undefined && !running.includes(s.step);
  const folded = settings.filter(isIdle).length;
  const visible = idle ? settings : settings.filter((s) => !isIdle(s));
  const steps = [...new Set(visible.map((s) => s.step))];
  // Whether a value is one of a fixed set, which only the dashboard's own list of settings says.
  const known = (name: string) => RUN_SETTINGS.find((x) => x.name === name);
  const rows = visible.filter((s) => (step === '' || s.step === step) && (!changed || s.origin !== 'default'));
  return (
    <section className="table-card" aria-label={title}>
      <div className="table-title">
        <h2 data-hint={t('hint.resolved')}>{title}</h2>
        <div className="row">
          <label className="check" data-hint={t('hint.onlyChanged')}><input type="checkbox" checked={changed} onChange={(e) => setChanged(e.target.checked)} /><span>{t('setting.onlyChanged')}</span></label>
          {folded > 0 && <label className="check" data-hint={t('hint.showIdle')}><input type="checkbox" checked={idle} onChange={(e) => { setIdle(e.target.checked); setStep(''); }} /><span>{t('setting.showIdle', { count: folded, value: formatNumber(folded) })}</span></label>}
          <select className="language" {...hint(t('hint.stepFilter'), label('field', 'step'))} aria-label={label('field', 'step')} value={step} onChange={(e) => setStep(e.target.value)}><option value="">{t('table.any')}</option><UnlistedOption value={step} listed={steps} text={label('step', step)} />{steps.map((s) => <option key={s} value={s}>{label('step', s)}</option>)}</select>
        </div>
      </div>
      <LocalTable
        id="resolved" className="table-windowed" label={title} rows={rows} rowId={(s) => `${s.step} ${s.name} ${s.scope ?? ''}`} pageSize={100} empty={t('table.none')} asCards={false}
        columns={[
          { key: 'step', label: label('field', 'step'), help: fieldHelp('step'), render: (s) => <>{label('step', s.step)}{s.scope && <div className="muted small ltr">{s.scope}</div>}</> },
          { key: 'name', label: label('field', 'name'), help: fieldHelp('name'), pinned: true, hint: (s) => label('settingHelp', s.name), render: (s) => label('settingName', s.name) },
          { key: 'value', label: label('field', 'value'), help: fieldHelp('value'), render: (s) => <span className="num" dir="auto">{s.value === null ? <span className="muted">{t('setting.unset')}</span> : known(s.name)?.type === 'boolean' || known(s.name)?.choices ? label('choice', s.value) : settingText(known(s.name), s.value, s.unit)}</span> },
          { key: 'origin', label: label('field', 'origin'), help: fieldHelp('origin'), render: (s) => originText(s) },
          { key: 'affectsResults', label: label('field', 'affectsResults'), help: fieldHelp('affectsResults'), render: (s) => (s.affectsResults === null ? <span className="muted">-</span> : t(s.affectsResults ? 'common.yes' : 'common.no')) },
        ]}
      />
    </section>
  );
}
