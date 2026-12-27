import { useState, type CSSProperties, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { directionOf, SortButton, SortSelect } from './Sort.tsx';
import TableBar from './TableBar.tsx';
import TableScroll from './TableScroll.tsx';
import { DEFAULT_PAGE_SIZE, PAGE_SIZES } from '../api/query.ts';
import { hint } from '../i18n/hints.ts';
import { useColumns, type ColumnChoice } from '../hooks/useColumns.ts';
import { useNarrow } from '../hooks/useNarrow.ts';
import { useStored } from '../hooks/useStored.ts';
import { sortRows, type SortValue } from '../utils/sortRows.ts';

export interface LocalColumn<T> extends ColumnChoice {
  render: (row: T) => ReactNode;
  numeric?: boolean;
  /** What the column holds, shown on its heading and its cells. */
  help: string;
  /** Explanation of one cell, in place of `help`. */
  hint?: (row: T) => string;
  style?: (row: T) => CSSProperties | undefined;
  /** What the heading sorts by. Without it the column cannot be sorted. */
  sortBy?: (row: T) => SortValue;
}

const isSize = (v: unknown): v is number => typeof v === 'number' && PAGE_SIZES.includes(v);

/** Table of rows that the page already has, with the same bar as the tables of the server. */
export default function LocalTable<T>({ id, label, columns, rows, rowId, pageSize = DEFAULT_PAGE_SIZE, asCards = true, className = '', tableClass = '', empty, defaultSort = '' }: {
  /** Name under which the choice of columns and the page size are kept. Leave it out when the columns depend on the data. */
  id?: string;
  label: string; columns: readonly LocalColumn<T>[]; rows: readonly T[];
  /** Must be different for every row. */
  rowId: (row: T, index: number) => string;
  pageSize?: number;
  /** On a phone each row is a card. */
  asCards?: boolean;
  className?: string; tableClass?: string; empty?: string;
  /** Key of the column that the rows already follow, with a minus for the largest first. */
  defaultSort?: string;
}) {
  const choices = useColumns(id, columns);
  const [size, setSize] = useStored(`waffle.table.${id ?? 'other'}.size`, pageSize, isSize);
  const [asked, setPage] = useState(1);
  const [sort, setSort] = useState(defaultSort);
  const { i18n } = useTranslation();
  const cards = useNarrow() && asCards;
  const sortable = choices.visible.filter((c) => c.sortBy);
  const by = columns.find((c) => c.key === sort.replace(/^-/, ''))?.sortBy;
  const ordered = by && sort !== defaultSort ? sortRows(rows, by, sort.startsWith('-'), i18n.language) : rows;
  const change = (next: string) => { setSort(next); setPage(1); };
  // Fewer rows than before, such as after a filter, must not leave an empty page.
  const page = Math.min(asked, Math.max(1, Math.ceil(rows.length / size)));
  const from = (page - 1) * size;
  return (
    <>
      <TableBar page={page} size={size} total={rows.length} onPage={setPage} onSize={(s) => { setSize(s); setPage(1); }} choices={choices} />
      {cards && rows.length > 1 && sortable.length > 0 && <div className="card-bar"><SortSelect columns={sortable} sort={sort} onSort={change} /></div>}
      {rows.length === 0 ? empty && <p className="chart-none muted">{empty}</p> : (
        <TableScroll className={className} label={label}>
          <table className={`data${cards ? ' cards' : ''}${tableClass ? ` ${tableClass}` : ''}`} role={cards ? 'table' : undefined}>
            <thead><tr>{choices.visible.map((c) => <th key={c.key} scope="col" {...hint(c.help, c.label)} className={c.numeric ? 'end' : undefined} aria-sort={c.sortBy ? directionOf(sort, c.key) : undefined}>{c.sortBy ? <SortButton column={c} sort={sort} onSort={change} /> : c.label}</th>)}</tr></thead>
            <tbody role={cards ? 'rowgroup' : undefined}>
              {ordered.slice(from, from + size).map((row, i) => (
                <tr key={rowId(row, from + i)} role={cards ? 'row' : undefined}>
                  {choices.visible.map((c) => <td key={c.key} role={cards ? 'cell' : undefined} data-label={cards && !c.pinned ? c.label : undefined} {...hint(c.hint?.(row) || c.help, c.label)} style={c.style?.(row)} className={cards && c.pinned ? 'cell-main' : c.numeric ? 'end num' : undefined}>{c.render(row)}</td>)}
                </tr>
              ))}
            </tbody>
          </table>
        </TableScroll>
      )}
    </>
  );
}
