/** Entries of a list in a form. The key stays the same while the entry moves or changes. It is never sent. */
export interface Keyed { key: string }

let last = 0;
export function newKey(): string {
  last += 1;
  return `k${last}`;
}

/** A number as people type it, without an exponent. */
export function numberText(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '';
  const plain = String(value);
  if (!plain.includes('e')) return plain;
  const [digits = '', exponent = '0'] = plain.split('e');
  const [whole = '', part = ''] = digits.replace('-', '').split('.');
  const move = Number(exponent), sign = value < 0 ? '-' : '';
  return move < 0 ? `${sign}0.${'0'.repeat(-move - 1)}${whole}${part}` : `${sign}${whole}${part.padEnd(move, '0')}`;
}
