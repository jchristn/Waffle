import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

export interface SortColumn { key: string; label: string; numeric?: boolean; /** What the column holds. */ help?: string }

/** `ascending` for the key of the column, `descending` for the key with a minus. */
export const directionOf = (sort: string, key: string): 'ascending' | 'descending' | 'none' => (sort === key ? 'ascending' : sort === `-${key}` ? 'descending' : 'none');

/** Column heading that sorts. The first click on a number gives the largest first, the next one turns the order around. */
export function SortButton({ column, sort, onSort }: { column: SortColumn; sort: string; onSort: (sort: string) => void }) {
  const { t } = useText();
  const dir = directionOf(sort, column.key);
  return <button type="button" className="sort" {...hint([column.help, t('hint.sortColumn')].filter(Boolean).join('\n'), column.label)} onClick={() => onSort(dir === 'descending' ? column.key : dir === 'ascending' ? `-${column.key}` : column.numeric ? `-${column.key}` : column.key)}>{column.label}<span aria-hidden="true" className={dir === 'none' ? 'sort-mark sort-idle' : 'sort-mark'}>{dir === 'ascending' ? '▲' : '▼'}</span></button>;
}

/** The same choice for a phone, where cards have no headings. */
export function SortSelect({ columns, sort, onSort }: { columns: readonly SortColumn[]; sort: string; onSort: (sort: string) => void }) {
  const { t } = useText();
  return (
    <label className="row-tight" data-hint={t('hint.sort')}><span className="muted">{t('table.sort')}</span>
      <select value={sort} onChange={(e) => onSort(e.target.value)}>
        {!columns.some((c) => c.key === sort.replace(/^-/, '')) && <option value={sort}>{t('form.choose')}</option>}
        {columns.flatMap((c) => [<option key={c.key} value={c.key}>{t('table.ascending', { name: c.label })}</option>, <option key={`-${c.key}`} value={`-${c.key}`}>{t('table.descending', { name: c.label })}</option>])}
      </select>
    </label>
  );
}
