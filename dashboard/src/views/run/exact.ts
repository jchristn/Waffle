import { exactCost } from '../../components/CostTile.tsx';
import { exactText } from '../../components/FieldValue.tsx';
import { formatCount, formatNumber, formatPercent, type Maybe } from '../../i18n/formatters.ts';

/** An explanation with the exact value above it. Without one, because the page already shows it, only the explanation. */
const withExact = (exact: string, help: string): string => [exact, help].filter((x) => x !== '').join('\n');

/** The explanation of a duration, with its milliseconds when the page shows a larger unit. */
export const durationHint = (ms: Maybe<number>, help: string): string => withExact(typeof ms === 'number' ? exactText('durationMs', ms) : '', help);

/** The explanation of a ratio, with more digits when the page rounds it. */
export function ratioHint(ratio: Maybe<number>, help: string): string {
  const exact = formatPercent(ratio, 4);
  return withExact(typeof ratio === 'number' && exact !== formatPercent(ratio) ? exact : '', help);
}

/** The explanation of a count, with every digit when the page may shorten it. */
export const countHint = (value: Maybe<number>, unit: Parameters<typeof formatCount>[1], help: string): string => withExact(typeof value === 'number' && Math.abs(value) >= 10000 ? formatCount(value, unit) : '', help);

/** The explanation of a cost, with the cents' fractions that the page leaves out. */
export const costHint = (usd: Maybe<number>, help: string): string => withExact(typeof usd === 'number' && formatNumber(usd, 6) !== formatNumber(usd, Math.abs(usd) < 1 ? 4 : 2) ? exactCost(usd) : '', help);
