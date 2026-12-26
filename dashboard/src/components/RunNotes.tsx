import { Link } from 'react-router-dom';
import { Notice } from './States.tsx';
import type { Run } from '../api/types.ts';
import { formatCompact, formatCurrency } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';
import { isReplay, runTotals, type PartNumbers, type UsagePart } from '../utils/runNumbers.ts';
import { isWaiting } from '../views/run/runState.ts';
import Tile from './Tile.tsx';

/** Says that a replay sent nothing to the model, and leads to the run whose conversations were judged. */
export function ReplayNote({ run }: { run: Run }) {
  const { t } = useText();
  if (!isReplay(run)) return null;
  return <Notice>{t('run.replayUsage')} {run.parentRunId && <Link to={`/runs/${run.parentRunId}/usage`}>{t('run.replayOriginal')}</Link>}</Notice>;
}

type Totals = ReturnType<typeof runTotals>;

/** Names the parts of a total beside those of the cases, such as `7,050 from the judge`. Empty when the cases are all of it. */
export function usePartNotes(): { tokens: (total: Totals) => string; cost: (total: Totals) => string } {
  const { t } = useText();
  const name = (part: UsagePart, value: string): string => (part === 'measurements' ? t('usage.ofMeasurements', { value }) : part === 'judge' ? t('usage.fromJudge', { value }) : part === 'packs' ? t('usage.fromPacks', { value }) : t('usage.fromEarlier', { value }));
  const note = (total: Totals, amount: (x: PartNumbers) => number, format: (n: number) => string): string => {
    const used = total.parts.filter((x) => amount(x) > 0);
    // One part that is everything needs no amount, because it is the number above it.
    if (used.length === 1) return used[0]!.part === 'measurements' ? t('newRun.measurements') : used[0]!.part === 'judge' ? t('usage.ofJudge') : '';
    return used.filter((x) => x.part !== 'cases').map((x) => name(x.part, format(amount(x)))).join(', ');
  };
  return { tokens: (total) => note(total, (x) => x.tokens, formatCompact), cost: (total) => (total.costUsd === null ? '' : note(total, (x) => x.costUsd ?? 0, formatCurrency)) };
}

/** Tokens and cost of a run with all its steps. The parts beside the cases are named, so that they can be told apart. */
export function TotalTiles({ run, to }: { run: Run; to?: string }) {
  const { t, label } = useText();
  const notes = usePartNotes();
  const total = runTotals(run);
  // A command answers without saying what it used, and that is not nothing.
  const silent = total.tokens === 0 && total.requests > 0;
  const idle = total.parts.length === 0;
  const costNote = idle || silent ? undefined : total.costUsd !== null ? label('tokensSource', 'estimated') : total.unknown.every((x) => x === 'judge') ? t('usage.judgeNoPrices') : t('newRun.noPrices');
  return (
    <>
      <Tile label={t('newRun.tokens')} value={silent || (idle && isWaiting(run)) ? '-' : formatCompact(total.tokens)} note={silent ? t('missing.notRecorded') : idle ? undefined : notes.tokens(total) || label('tokensSource', run.tokensEstimated ? 'estimated' : 'reported')} to={to} />
      <Tile label={label('field', 'estimatedCostUsd')} value={formatCurrency(total.costUsd)} note={notes.cost(total) || costNote} to={to} />
    </>
  );
}
