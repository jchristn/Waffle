import type { UsageGroup } from '../api/types.ts';
import { formatCurrency, formatNumber } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';
import { totalCost } from '../utils/cost.ts';
import { measuredCost } from '../utils/runNumbers.ts';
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

/** Names of the parts of a chart of tokens. Measurements are a part of their own, when there are any. */
export function useTokenNames(measured: boolean): ColumnPart[] {
  const { t, label } = useText();
  return [{ name: label('field', 'inputTokens'), color: 'var(--series-1)' }, { name: label('field', 'outputTokens'), color: 'var(--series-2)' }, ...(measured ? [{ name: t('newRun.measurements'), color: 'var(--series-3)' }] : [])];
}

/** The cost of several runs. Runs without prices are named instead of counted as free. */
export default function CostTile({ label, groups, to }: { label: string; groups: readonly UsageGroup[] | null; to?: string }) {
  const { t } = useText();
  const note = useCostNote();
  const measured = groups && totalCost(groups).value !== null ? measuredCost(groups) : null;
  return <Tile label={label} value={formatCurrency(groups && totalCost(groups).value)} note={groups ? <>{note(groups)}{measured !== null && measured > 0 && <><br />{t('usage.ofMeasurements', { value: formatCurrency(measured) })}</>}</> : undefined} to={to} />;
}
