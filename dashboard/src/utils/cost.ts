import type { UsageGroup } from '../api/types.ts';

type Cost = Pick<UsageGroup, 'costUsd' | 'pricedRuns' | 'unpricedRuns'>;

export interface CostTotal { /** Null when runs used tokens but none of them has prices. */ value: number | null; priced: number; unpriced: number }

/** Add up costs without turning "not known" into zero. */
export function totalCost(groups: readonly Cost[]): CostTotal {
  let value = 0, priced = 0, unpriced = 0;
  for (const g of groups) { value += g.costUsd ?? 0; priced += g.pricedRuns; unpriced += g.unpricedRuns; }
  return { value: priced === 0 && unpriced > 0 ? null : value, priced, unpriced };
}
