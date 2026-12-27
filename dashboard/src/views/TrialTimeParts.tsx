import BarList from '../charts/BarList.tsx';
import { missingReason } from '../components/RecordInspector.tsx';
import type { Trial } from '../api/types.ts';
import { formatDuration, formatPercent } from '../i18n/formatters.ts';
import { fieldHint, hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { trialTime } from '../utils/trialTime.ts';

/** Where the time of a trial went. The parts add up to the total, and a part without a time says why. */
export default function TrialTimeParts({ trial }: { trial: Trial }) {
  const { t, label } = useText();
  const { total, parts, unknown } = trialTime(trial);
  if (total === null) return <section className="panel stack-sm"><h2 {...hint(t('hint.trialTime'), t('trial.time'))}>{t('trial.time')}</h2><p className="muted">{t('trial.timeUnknown', { value: formatDuration(trial.durationMs) })}</p></section>;
  return (
    <div className="stack-sm" data-testid="trial-time">
      <BarList title={t('trial.time')} note={t('trial.timeNote', { value: formatDuration(total) })} nameHead={t('trial.timePart')} valueHead={label('field', 'durationMs')} format={(v) => formatDuration(v)} max={total} rows={parts.map((p) => ({ key: p.name, name: label('field', p.name), value: p.ms, details: total > 0 ? [{ name: t('chart.share'), value: formatPercent(p.ms / total) }] : [], hint: label('fieldHelp', p.name) }))} />
      {unknown.length > 0 && <ul className="plain muted small">{unknown.map((name) => <li key={name} {...fieldHint(name)}>{label('field', name)}: {missingReason(trial as unknown as Record<string, unknown>, name)}</li>)}</ul>}
    </div>
  );
}
