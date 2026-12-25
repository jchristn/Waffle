/** Values a query string can hold. Empty values are left out. */
export type QueryValue = string | number | boolean | null | undefined;
export type Query = Record<string, QueryValue>;

export const PAGE_SIZES: readonly number[] = [10, 25, 50, 100, 250, 500, 1000];
export const DEFAULT_PAGE_SIZE = 25;
export const MAX_PAGE_SIZE = 1000;

export function queryString(query: Query | undefined): string {
  const params = new URLSearchParams();
  for (const [k, v] of Object.entries(query ?? {})) {
    if (v !== null && v !== undefined && v !== '') params.append(k, String(v));
  }
  const text = params.toString();
  return text === '' ? '' : `?${text}`;
}

/** Page number and size to the server's `skip` and `maxResults`, inside the allowed ranges. */
export function pageQuery(page: number, size: number): { maxResults: number; skip: number } {
  const maxResults = Math.min(MAX_PAGE_SIZE, Math.max(1, Math.trunc(Number.isFinite(size) ? size : DEFAULT_PAGE_SIZE)));
  const safePage = Math.max(1, Math.trunc(Number.isFinite(page) ? page : 1));
  return { maxResults, skip: (safePage - 1) * maxResults };
}
