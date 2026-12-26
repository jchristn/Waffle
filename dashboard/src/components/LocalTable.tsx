import { useState, type CSSProperties, type ReactNode } from 'react';
import TableBar from './TableBar.tsx';
import TableScroll from './TableScroll.tsx';
import { DEFAULT_PAGE_SIZE, PAGE_SIZES } from '../api/query.ts';
import { useColumns, type ColumnChoice } from '../hooks/useColumns.ts';
import { useNarrow } from '../hooks/useNarrow.ts';
import { useStored } from '../hooks/useStored.ts';

export interface LocalColumn<T> extends ColumnChoice {
  render: (row: T) => ReactNode;
  numeric?: boolean;
  /** Longer explanation of a cell. */
  hint?: (row: T) => string;
  style?: (row: T) => CSSProperties | undefined;
}

const isSize = (v: unknown): v is number => typeof v === 'number' && PAGE_SIZES.includes(v);

/** Table of rows that the page already has, with the same bar as the tables of the server. */
export default function LocalTable<T>({ id, label, columns, rows, rowId, pageSize = DEFAULT_PAGE_SIZE, asCards = true, className = '', tableClass = '', empty }: {
  /** Name under which the choice of columns and the page size are kept. Leave it out when the columns depend on the data. */
  id?: string;
  label: string; columns: readonly LocalColumn<T>[]; rows: readonly T[];
  /** Must be different for every row. */
  rowId: (row: T, index: number) => string;
  pageSize?: number;
  /** On a phone each row is a card. */
  asCards?: boolean;
  className?: string; tableClass?: string; empty?: string;
}) {
  const choices = useColumns(id, columns);
  const [size, setSize] = useStored(`waffle.table.${id ?? 'other'}.size`, pageSize, isSize);
  const [asked, setPage] = useState(1);
  const cards = useNarrow() && asCards;
  // Fewer rows than before, such as after a filter, must not leave an empty page.
  const page = Math.min(asked, Math.max(1, Math.ceil(rows.length / size)));
  const from = (page - 1) * size;
  return (
    <>
      <TableBar page={page} size={size} total={rows.length} onPage={setPage} onSize={(s) => { setSize(s); setPage(1); }} choices={choices} />
      {rows.length === 0 ? empty && <p className="chart-none muted">{empty}</p> : (
        <TableScroll className={className} label={label}>
          <table className={`data${cards ? ' cards' : ''}${tableClass ? ` ${tableClass}` : ''}`} role={cards ? 'table' : undefined}>
            <thead><tr>{choices.visible.map((c) => <th key={c.key} scope="col" className={c.numeric ? 'end' : undefined}>{c.label}</th>)}</tr></thead>
            <tbody role={cards ? 'rowgroup' : undefined}>
              {rows.slice(from, from + size).map((row, i) => (
                <tr key={rowId(row, from + i)} role={cards ? 'row' : undefined}>
                  {choices.visible.map((c) => <td key={c.key} role={cards ? 'cell' : undefined} data-label={cards && !c.pinned ? c.label : undefined} title={c.hint?.(row)} style={c.style?.(row)} className={cards && c.pinned ? 'cell-main' : c.numeric ? 'end num' : undefined}>{c.render(row)}</td>)}
                </tr>
              ))}
            </tbody>
          </table>
        </TableScroll>
      )}
    </>
  );
}
