import type { UsageGroup } from '../api/types.ts';
import { formatCurrency, formatNumber } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';
import { totalCost } from '../utils/cost.ts';
import { partCost, tokenParts } from '../utils/runNumbers.ts';
import type { ColumnPart } from '../charts/ColumnChart.tsx';
import Tile from './Tile.tsx';

/** What a cost covers: every run, some of them, or none because no subject has prices. */
export function useCostNote(): (groups: readonly UsageGroup[]) => string {
  const { t, label } = useText();
  return (groups) => {
    const { value, priced, unpriced } = totalCost(groups);
    if (value === null) return t('usage.noPrices');
    return unpriced > 0 ? t('usage.partlyPriced', { priced: formatNumber(priced), total: formatNumber(priced + unpriced) }) : label('tokensSource', 'estimated');
  };
}

/** The parts of a chart of tokens, and their numbers for some groups. Measurements and judges have a part of their own, when there are any. */
export function useTokenColumns(all: readonly UsageGroup[]): { parts: ColumnPart[]; values: (groups: readonly UsageGroup[]) => number[] } {
  const { t, label } = useText();
  const sums = tokenParts(all);
  const parts = [{ name: label('field', 'inputTokens'), color: 'var(--series-1)' }, { name: label('field', 'outputTokens'), color: 'var(--series-2)' }, { name: t('newRun.measurements'), color: 'var(--series-3)' }, { name: t('purpose.judge'), color: 'var(--series-4)' }];
  const shown = (_: unknown, i: number) => i < 2 || sums[i]! > 0;
  return { parts: parts.filter(shown), values: (groups) => tokenParts(groups).filter(shown) };
}

/** Names the parts of a sum over runs that belong to measurements and to judges, and the sum without the judges. Nothing when there are none. */
export function useSumNote(): (measured: number | null, judged: number | null, format: (n: number) => string, without?: number | null) => string {
  const { t } = useText();
  return (measured, judged, format, without) => [...(measured ? [t('usage.ofMeasurements', { value: format(measured) })] : []), ...(judged ? [t('usage.fromJudge', { value: format(judged) })] : []), ...(without ? [t('usage.withoutJudge', { value: format(without) })] : [])].join(', ');
}

/** A cost without rounding to cents. */
export const exactCost = (value: number): string => `${formatNumber(value, 6)} USD`;

/** The cost of several runs. Runs without prices are named instead of counted as free. */
export default function CostTile({ label, groups, to }: { label: string; groups: readonly UsageGroup[] | null; to?: string }) {
  const { t } = useText();
  const note = useCostNote();
  const parts = useSumNote();
  const known = groups !== null && totalCost(groups).value !== null;
  const without = groups?.some((g) => g.judgeRequests > 0) ? partCost(groups, 'costWithoutJudgeUsd') : null;
  const named = parts(known ? partCost(groups, 'measurementCostUsd') : null, known ? partCost(groups, 'judgeCostUsd') : null, formatCurrency, without);
  const sum = groups && totalCost(groups).value;
  return <Tile label={label} hint={`${sum ? `${t('hint.exactly', { value: exactCost(sum) })}\n` : ''}${t('hint.costTotal')}`} value={formatCurrency(sum)} note={groups ? <>{note(groups)}{named !== '' && <><br />{named}</>}</> : undefined} to={to} />;
}
