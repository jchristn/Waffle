import { Link } from 'react-router-dom';
import { Notice } from './States.tsx';
import type { Run } from '../api/types.ts';
import { formatCompact, formatCompactCount, formatCount, formatCurrency, formatNumber, formatRate } from '../i18n/formatters.ts';
import { fieldHelp } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { isReplay, runTotals, type PartNumbers, type UsagePart } from '../utils/runNumbers.ts';
import { isWaiting } from '../views/run/runState.ts';
import { exactCost } from './CostTile.tsx';
import Tile from './Tile.tsx';

/** Says that a replay sent nothing to the model, and leads to the run whose conversations were judged. */
export function ReplayNote({ run }: { run: Run }) {
  const { t } = useText();
  if (!isReplay(run)) return null;
  return <Notice>{t('run.replayUsage')} {run.parentRunId && <Link to={`/runs/${run.parentRunId}/usage`} data-hint={t('hint.replayOriginal')}>{t('run.replayOriginal')}</Link>}</Notice>;
}

type Totals = ReturnType<typeof runTotals>;

/** Names the parts of a total beside those of the cases, such as `7,050 from the judge`. Empty when the cases are all of it. */
export function usePartNotes(count: (n: number) => string = (n) => formatCompact(n)): { tokens: (total: Totals) => string; cost: (total: Totals) => string } {
  const { t } = useText();
  const name = (part: UsagePart, value: string): string => (part === 'measurements' ? t('usage.ofMeasurements', { value }) : part === 'judge' ? t('usage.fromJudge', { value }) : part === 'packs' ? t('usage.fromPacks', { value }) : t('usage.fromEarlier', { value }));
  const note = (total: Totals, amount: (x: PartNumbers) => number, format: (n: number) => string): string => {
    const used = total.parts.filter((x) => amount(x) > 0);
    // One part that is everything needs no amount, because it is the number above it.
    if (used.length === 1) return used[0]!.part === 'measurements' ? t('newRun.measurements') : used[0]!.part === 'judge' ? t('usage.ofJudge') : '';
    return used.filter((x) => x.part !== 'cases').map((x) => name(x.part, format(amount(x)))).join(', ');
  };
  // The figure without the judge follows, also when that with the judge is not known. When the judge is all of it there is none.
  const without = (value: string | null): string[] => (value === null ? [] : [t('usage.withoutJudge', { value })]);
  const join = (...texts: string[]): string => texts.filter((x) => x !== '').join(', ');
  return {
    tokens: (total) => join(note(total, (x) => x.tokens, count), ...without(total.without && total.without.tokens > 0 ? count(total.without.tokens) : null)),
    cost: (total) => join(total.costUsd === null ? '' : note(total, (x) => x.costUsd ?? 0, formatCurrency), ...without(total.without && total.without.costUsd !== null ? formatCurrency(total.without.costUsd) : null)),
  };
}

/** The output of the model in each second that cases and tasks ran, as the server computed it when the run ended. */
export function RateTile({ run }: { run: Run }) {
  const { t, label } = useText();
  const known = run.tokensPerSecond !== null && run.tokensPerSecond !== undefined;
  return <Tile label={label('field', 'tokensPerSecond')} hint={fieldHelp('tokensPerSecond')} value={known ? formatRate(run.tokensPerSecond) : '-'} note={known ? [t('run.rateNote'), ...(run.tokensEstimated ? [label('tokensSource', 'estimated')] : [])].join(', ') : undefined} to={`/runs/${run.id}/performance`} />;
}

/** Tokens and cost of a run with all its steps. The parts beside the cases are named, so that they can be told apart. */
export function TotalTiles({ run, to }: { run: Run; to?: string }) {
  const { t, label } = useText();
  const notes = usePartNotes();
  const exact = usePartNotes((n) => formatNumber(n));
  const total = runTotals(run);
  // A command answers without saying what it used, and that is not nothing.
  const silent = total.tokens === 0 && total.requests > 0;
  const idle = total.parts.length === 0;
  const costNote = idle || silent ? undefined : total.costUsd !== null ? label('tokensSource', 'estimated') : total.unknown.every((x) => x === 'judge') ? t('usage.judgeNoPrices') : t('newRun.noPrices');
  return (
    <>
      <Tile label={t('newRun.tokens')} hint={[...(total.tokens > 0 ? [formatCount(total.tokens, 'tokens'), exact.tokens(total)] : []), t('hint.totalTokens')].filter((x) => x !== '').join('\n')} value={silent || (idle && isWaiting(run)) ? '-' : formatCompactCount(total.tokens, 'tokens')} note={silent ? t('missing.notRecorded') : idle ? undefined : notes.tokens(total) || label('tokensSource', run.tokensEstimated ? 'estimated' : 'reported')} to={to} />
      <Tile label={label('field', 'estimatedCostUsd')} hint={[...(total.costUsd ? [exactCost(total.costUsd)] : []), t('hint.totalCost')].join('\n')} value={formatCurrency(total.costUsd)} note={(total.costUsd === null ? [costNote, notes.cost(total)].filter(Boolean).join(', ') : notes.cost(total)) || costNote} to={to} />
    </>
  );
}
