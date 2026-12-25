import type { UsageGroup } from '../api/types.ts';
import { formatCurrency, formatNumber } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';
import { totalCost } from '../utils/cost.ts';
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

/** The cost of several runs. Runs without prices are named instead of counted as free. */
export default function CostTile({ label, groups, to }: { label: string; groups: readonly UsageGroup[] | null; to?: string }) {
  const note = useCostNote();
  return <Tile label={label} value={formatCurrency(groups && totalCost(groups).value)} note={groups ? note(groups) : undefined} to={to} />;
}
