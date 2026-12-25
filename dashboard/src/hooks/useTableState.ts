import { useCallback, useMemo } from 'react';
import { useSearchParams } from 'react-router-dom';
import { DEFAULT_PAGE_SIZE, PAGE_SIZES } from '../api/query.ts';
import { useStored } from './useStored.ts';

export interface TableState {
  page: number;
  size: number;
  /** Column key, with a leading minus for descending. */
  sort: string;
  filters: Record<string, string>;
  setPage: (page: number) => void;
  setSize: (size: number) => void;
  setSort: (sort: string) => void;
  setFilter: (name: string, value: string) => void;
  clearFilters: () => void;
}

const isSize = (v: unknown): v is number => typeof v === 'number' && PAGE_SIZES.includes(v);

/** Table position, order and filters live in the address, so a link shows the same rows. Page size is also remembered. */
export function useTableState(id: string, filterNames: readonly string[], defaultSort: string, prefix = ''): TableState {
  const [params, setParams] = useSearchParams();
  const [savedSize, saveSize] = useStored(`waffle.table.${id}.size`, DEFAULT_PAGE_SIZE, isSize);
  const names = filterNames.join('|');

  const change = useCallback((edit: (next: URLSearchParams) => void, keepPage = false) => {
    setParams((old) => {
      const next = new URLSearchParams(old);
      if (!keepPage) next.delete(`${prefix}page`);
      edit(next);
      return next;
    }, { replace: true });
  }, [setParams, prefix]);

  return useMemo(() => {
    const page = Number(params.get(`${prefix}page`));
    const size = Number(params.get(`${prefix}size`));
    const filters: Record<string, string> = {};
    for (const n of names === '' ? [] : names.split('|')) filters[n] = params.get(`${prefix}${n}`) ?? '';
    const put = (next: URLSearchParams, key: string, value: string) => { if (value === '') next.delete(prefix + key); else next.set(prefix + key, value); };
    return {
      page: Number.isInteger(page) && page >= 1 ? page : 1,
      size: isSize(size) ? size : savedSize,
      sort: params.get(`${prefix}sort`) ?? defaultSort,
      filters,
      setPage: (p) => change((n) => put(n, 'page', p <= 1 ? '' : String(p)), true),
      setSize: (s) => { saveSize(s); change((n) => put(n, 'size', String(s))); },
      setSort: (s) => change((n) => put(n, 'sort', s)),
      setFilter: (name, value) => change((n) => put(n, name, value)),
      clearFilters: () => change((n) => { for (const f of names.split('|')) n.delete(prefix + f); }),
    };
  }, [params, prefix, names, savedSize, defaultSort, change, saveSize]);
}
