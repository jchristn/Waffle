import { useState } from 'react';
import type { ResolvedSetting } from '../api/types.ts';
import { RUN_SETTINGS } from '../config/runSettings.ts';
import { useText } from '../i18n/useText.ts';
import { originOf, originText } from './SettingsEditor.tsx';

/** Settings with their final value and where each came from. */
export default function ResolvedTable({ settings, title }: { settings: readonly (Pick<ResolvedSetting, 'step' | 'scope' | 'name' | 'value' | 'origin'> & Partial<ResolvedSetting>)[]; title: string }) {
  const { t, label } = useText();
  const [step, setStep] = useState('');
  const [changed, setChanged] = useState(false);
  const steps = [...new Set(settings.map((s) => s.step))];
  // The settings stored with a run have no unit, so it comes from the catalog.
  const known = (name: string) => RUN_SETTINGS.find((x) => x.name === name);
  const rows = settings.filter((s) => (step === '' || s.step === step) && (!changed || originOf(s.origin) !== 'default'));
  return (
    <section className="table-card" aria-label={title}>
      <div className="table-title">
        <h2>{title}</h2>
        <div className="row">
          <label className="check"><input type="checkbox" checked={changed} onChange={(e) => setChanged(e.target.checked)} /><span>{t('setting.onlyChanged')}</span></label>
          <select className="language" aria-label={label('field', 'step')} value={step} onChange={(e) => setStep(e.target.value)}><option value="">{t('table.any')}</option>{steps.map((s) => <option key={s} value={s}>{label('step', s)}</option>)}</select>
        </div>
      </div>
      <div className="table-scroll table-windowed" tabIndex={0} role="region" aria-label={title}>
        <table className="data">
          <thead><tr>{['step', 'name', 'value', 'origin', 'affectsResults'].map((h) => <th key={h} scope="col">{label('field', h)}</th>)}</tr></thead>
          <tbody>
            {rows.map((s, i) => (
              <tr key={i}>
                <td>{label('step', s.step)}{s.scope && <div className="muted small ltr">{s.scope}</div>}</td>
                <td title={label('settingHelp', s.name)}>{label('settingName', s.name)}</td>
                <td className="num"><span className="ltr">{s.value === null ? <span className="muted">{t('setting.unset')}</span> : known(s.name)?.type === 'boolean' || known(s.name)?.choices ? label('choice', s.value) : s.value}</span>{s.value && known(s.name)?.unit ? <span className="muted small"> {label('settingUnit', known(s.name)?.unit)}</span> : null}</td>
                <td>{originText(s.origin, t)}</td>
                <td>{t((s.affectsResults ?? known(s.name)?.affectsResults) ? 'common.yes' : 'common.no')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {rows.length === 0 && <p className="chart-none muted">{t('table.none')}</p>}
    </section>
  );
}
