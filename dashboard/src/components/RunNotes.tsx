import { Link } from 'react-router-dom';
import { Notice } from './States.tsx';
import type { Run } from '../api/types.ts';
import { formatCompact, formatCurrency } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';
import { isReplay, runTotals } from '../utils/runNumbers.ts';
import Tile from './Tile.tsx';

/** Says that a replay sent nothing to the model, and leads to the run whose conversations were judged. */
export function ReplayNote({ run }: { run: Run }) {
  const { t } = useText();
  if (!isReplay(run)) return null;
  return <Notice>{t('run.replayUsage')} {run.parentRunId && <Link to={`/runs/${run.parentRunId}/usage`}>{t('run.replayOriginal')}</Link>}</Notice>;
}

/** Tokens and cost of a run with all its steps. The part of measurements is named, so that it can be told apart. */
export function TotalTiles({ run, to }: { run: Run; to?: string }) {
  const { t, label } = useText();
  const total = runTotals(run);
  const part = (measured: number, all: number, text: string) => (measured === all ? t('newRun.measurements') : t('usage.ofMeasurements', { value: text }));
  const source = (known: string) => (isReplay(run) ? t('usage.ofJudge') : known);
  const costNote = total.costUsd === null ? t('newRun.noPrices') : source(label('tokensSource', 'estimated'));
  return (
    <>
      <Tile label={t('newRun.tokens')} value={formatCompact(total.tokens)} note={total.measuredTokens > 0 ? part(total.measuredTokens, total.tokens, formatCompact(total.measuredTokens)) : source(label('tokensSource', run.tokensEstimated ? 'estimated' : 'reported'))} to={to} />
      <Tile label={label('field', 'estimatedCostUsd')} value={formatCurrency(total.costUsd)} note={total.costUsd !== null && total.measuredCostUsd !== null ? part(total.measuredCostUsd, total.costUsd, formatCurrency(total.measuredCostUsd)) : costNote} to={to} />
    </>
  );
}
