import { formatNumber, formatPercent, formatUnit } from '../i18n/formatters.ts';

/** A number as people write it: an amount and one of the units that `unitsFor` gives. */
export interface Quantity { amount: string; unit: string }
/** Name of a unit for Intl, and how many of the stored unit it holds. */
export interface UnitStep { unit: string; size: number }

const steps = (...list: [string, number][]): readonly UnitStep[] => list.map(([unit, size]) => ({ unit, size }));
/** Units for each stored unit, smallest first. Sizes count in 1,024, as everywhere in the dashboard. */
const UNITS: Readonly<Record<string, readonly UnitStep[]>> = {
  bytes: steps(['byte', 1], ['kilobyte', 1024], ['megabyte', 1024 ** 2], ['gigabyte', 1024 ** 3], ['terabyte', 1024 ** 4]),
  percent: steps(['percent', 1]),
  seconds: steps(['second', 1], ['minute', 60], ['hour', 3600], ['day', 86400]),
  minutes: steps(['minute', 1], ['hour', 60], ['day', 1440]),
  hours: steps(['hour', 1], ['day', 24]),
  days: steps(['day', 1]),
};

/** The units a value can be given in. Units larger than the largest value are left out. Empty for a number without a unit. */
export function unitsFor(stored: string | null, max?: number | null): readonly UnitStep[] {
  return (stored === null ? [] : UNITS[stored] ?? []).filter((s, i) => i === 0 || max === null || max === undefined || s.size <= max);
}

/** Write a stored whole number in the largest unit that shows it exactly: 21474836480 bytes are 20 GB, 90 minutes stay minutes. */
export function splitQuantity(value: string, stored: string | null, max?: number | null): Quantity {
  const units = unitsFor(stored, max);
  const n = Number(value);
  const smallest = { amount: value, unit: units[0]?.unit ?? '' };
  if (value.trim() === '' || !Number.isSafeInteger(n) || n === 0) return smallest;
  const found = units.findLast((s) => {
    const amount = n / s.size;
    // Part of a gigabyte is common. Part of a day is not.
    return Math.abs(amount) >= 1 && Number.isInteger(stored === 'bytes' ? amount * 100 : amount);
  });
  return found ? { amount: String(n / found.size), unit: found.unit } : smallest;
}

export type Joined = { value: string } | { problem: 'number' | 'whole' };

/** The stored whole number of an amount. Nothing is rounded: an amount between two whole numbers is a problem. */
export function joinQuantity({ amount, unit }: Quantity, stored: string | null): Joined {
  const parts = /^([+-]?)(\d*)(?:\.(\d+))?$/.exec(amount.trim());
  const size = unitsFor(stored).find((s) => s.unit === unit)?.size;
  if (!parts || size === undefined || (parts[2] === '' && parts[3] === undefined) || amount.trim().length > 40) return { problem: 'number' };
  const fraction = parts[3] ?? '';
  const scale = 10n ** BigInt(fraction.length);
  const whole = BigInt(`${parts[2]}${fraction}`) * BigInt(size);
  if (whole % scale !== 0n) return { problem: 'whole' };
  return { value: String((parts[1] === '-' ? -1n : 1n) * (whole / scale)) };
}

/** A stored number for reading, exact: `20 GB`, `14 days`, `80%`. */
export function formatQuantity(value: number, stored: string | null, locale?: string): string {
  if (stored === 'percent') return formatPercent(value / 100, 0, locale);
  const { amount, unit } = splitQuantity(String(value), stored);
  return unit === '' ? formatNumber(value, undefined, locale) : formatUnit(Number(amount), unit, locale);
}
