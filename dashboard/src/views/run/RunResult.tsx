import { Link } from 'react-router-dom';
import Icon from '../../components/Icon.tsx';
import type { Run } from '../../api/types.ts';
import { formatNumber, formatPercent } from '../../i18n/formatters.ts';
import { hint } from '../../i18n/hints.ts';
import { useText, type Translate } from '../../i18n/useText.ts';
import { ratioHint } from './exact.ts';
import { reportMissing, resultKind } from '../../utils/runResult.ts';

/** The result of a run in one line. Empty when it has none. */
export function resultText(run: Run, t: Translate): string {
  const kind = resultKind(run);
  if (kind === 'score') return t('result.score', { score: formatPercent(run.overallScore) });
  if (kind === 'packs') return t('result.packs', { passed: formatNumber(run.passedPackTrials), total: formatNumber(run.completedPackTrials) });
  return kind === 'measured' ? t('result.measured') : '';
}

/** What came out of a run that ended, how to read it, and where the rest is. It never says that a number is good or bad. */
export default function RunResult({ run }: { run: Run }) {
  const { t, label } = useText();
  const kind = resultKind(run);
  const base = `/runs/${run.id}`;
  return (
    <section className="panel stack-sm" aria-labelledby="run-result" data-testid="run-result">
      <h2 id="run-result" {...hint(t('hint.runResult'))}>{t('result.title', { state: label('status', run.state) })}</h2>
      {kind !== 'none' && <p className="result-line" {...hint(kind === 'score' ? ratioHint(run.overallScore, t('hint.overallScore')) : t(`result.help.${kind}`))}><strong>{resultText(run, t)}</strong></p>}
      {kind === 'score' && run.overallLow !== null && run.overallHigh !== null && <p {...hint(t('hint.interval'))}>{t('result.range', { low: formatPercent(run.overallLow), high: formatPercent(run.overallHigh) })}</p>}
      <p className="muted">{kind === 'none' && reportMissing(run) ? t('result.helpNoReport') : t(`result.help.${kind}`)}</p>
      {kind === 'score' && run.completedPackTrials > 0 && <p {...hint(t('hint.packTile'))}>{t('result.packs', { passed: formatNumber(run.passedPackTrials), total: formatNumber(run.completedPackTrials) })}</p>}
      <div className="row">
        <Link className="btn btn-primary" data-hint={t(kind === 'measured' ? 'hint.openPerformance' : 'hint.openOverview')} to={kind === 'measured' ? `${base}/performance` : base}><Icon name="gauge" />{t(kind === 'none' ? 'result.openRun' : 'result.open')}</Link>
        {kind === 'score' && <Link className="btn" data-hint={t('runActionHelp.compare')} to={`/compare?new=1&candidateRunId=${run.id}`}><Icon name="compare" />{t('run.action.compare')}</Link>}
      </div>
    </section>
  );
}
