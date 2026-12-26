import { useState } from 'react';
import type { ResolvedSetting } from '../api/types.ts';
import { RUN_SETTINGS } from '../config/runSettings.ts';
import { formatNumber } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';
import { originText, settingText } from './SettingsEditor.tsx';
import UnlistedOption from './UnlistedOption.tsx';
import TableScroll from './TableScroll.tsx';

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
        <h2>{title}</h2>
        <div className="row">
          <label className="check"><input type="checkbox" checked={changed} onChange={(e) => setChanged(e.target.checked)} /><span>{t('setting.onlyChanged')}</span></label>
          {folded > 0 && <label className="check"><input type="checkbox" checked={idle} onChange={(e) => { setIdle(e.target.checked); setStep(''); }} /><span>{t('setting.showIdle', { count: folded, value: formatNumber(folded) })}</span></label>}
          <select className="language" aria-label={label('field', 'step')} value={step} onChange={(e) => setStep(e.target.value)}><option value="">{t('table.any')}</option><UnlistedOption value={step} listed={steps} text={label('step', step)} />{steps.map((s) => <option key={s} value={s}>{label('step', s)}</option>)}</select>
        </div>
      </div>
      <TableScroll className="table-windowed" label={title}>
        <table className="data">
          <thead><tr>{['step', 'name', 'value', 'origin', 'affectsResults'].map((h) => <th key={h} scope="col">{label('field', h)}</th>)}</tr></thead>
          <tbody>
            {rows.map((s, i) => (
              <tr key={i}>
                <td>{label('step', s.step)}{s.scope && <div className="muted small ltr">{s.scope}</div>}</td>
                <td title={label('settingHelp', s.name)}>{label('settingName', s.name)}</td>
                <td className="num"><span dir="auto">{s.value === null ? <span className="muted">{t('setting.unset')}</span> : known(s.name)?.type === 'boolean' || known(s.name)?.choices ? label('choice', s.value) : settingText(known(s.name), s.value, s.unit)}</span></td>
                <td>{originText(s)}</td>
                <td>{s.affectsResults === null ? <span className="muted">-</span> : t(s.affectsResults ? 'common.yes' : 'common.no')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </TableScroll>
      {rows.length === 0 && <p className="chart-none muted">{t('table.none')}</p>}
    </section>
  );
}
