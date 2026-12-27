export type SortValue = string | number | null;

/** Rows in the order of a value. A row without one comes last in both directions, and equal rows keep their order. */
export function sortRows<T>(rows: readonly T[], valueOf: (row: T) => SortValue, descending: boolean, language?: string): T[] {
  const words = new Intl.Collator(language, { numeric: true, sensitivity: 'base' });
  return rows.map((row) => ({ row, value: valueOf(row) })).sort((a, b) => {
    if (a.value === null || b.value === null) return Number(a.value === null) - Number(b.value === null);
    const order = typeof a.value === 'number' && typeof b.value === 'number' ? a.value - b.value : words.compare(String(a.value), String(b.value));
    return descending ? -order : order;
  }).map((x) => x.row);
}
