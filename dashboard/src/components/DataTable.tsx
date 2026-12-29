import { useCallback, useEffect, useMemo, useRef, useState, type MouseEvent, type ReactNode } from 'react';
import ActionMenu, { type Action } from './ActionMenu.tsx';
import Icon, { type IconName } from './Icon.tsx';
import { directionOf, SortButton, SortSelect } from './Sort.tsx';
import TableBar from './TableBar.tsx';
import { Empty, ErrorState, Loading, Notice } from './States.tsx';
import { pageQuery, type Query } from '../api/query.ts';
import type { Page } from '../api/types.ts';
import { errorText } from '../utils/errorText.ts';
import { fromWire, toWire, validateField } from '../utils/validate.ts';
import { useColumns } from '../hooks/useColumns.ts';
import { useCover } from '../hooks/useCover.ts';
import { useNarrow } from '../hooks/useNarrow.ts';
import { useRemote } from '../hooks/useRemote.ts';
import { useTableState } from '../hooks/useTableState.ts';
import { formatNumber } from '../i18n/formatters.ts';
import { fieldHelp, hint } from '../i18n/hints.ts';
import i18next from '../i18n/index.ts';
import { useText } from '../i18n/useText.ts';

export interface Column<T> {
  key: string;
  label: string;
  render: (row: T) => ReactNode;
  /** Name of the server's sort field. Without it the column cannot be sorted. */
  sort?: string;
  /** Always shown, and cannot be hidden. */
  pinned?: boolean;
  hidden?: boolean;
  numeric?: boolean;
  /** What the column holds, shown on its heading and its cells. */
  help: string;
}

export interface Filter {
  name: string;
  label: string;
  /** What the filter keeps. Without it, the explanation of the field with this name is shown. */
  help?: string;
  type: 'text' | 'select' | 'number' | 'percent' | 'datetime';
  choices?: readonly { value: string; label: string }[];
  min?: number;
  max?: number;
  integer?: boolean;
}

/** An action for the chosen rows. `done` clears the choice and loads the table again. `problem` says why it is not possible for these rows. */
export interface BulkAction<T> { label: string; /** What the action does. */ hint: string; icon?: IconName; danger?: boolean; min?: number; max?: number; problem?: (rows: T[]) => string | null; onSelect: (rows: T[], done: () => void) => void }

export interface DataTableProps<T> {
  /** Identifies saved columns and page size. */
  id: string;
  title?: string;
  /** What the table lists, shown on its title. */
  about?: string;
  columns: readonly Column<T>[];
  filters?: readonly Filter[];
  load: (query: Query, signal: AbortSignal) => Promise<Page<T>>;
  rowId: (row: T) => string;
  rowName: (row: T) => string;
  onOpen?: (row: T) => void;
  actions?: (row: T) => Action[];
  bulk?: readonly BulkAction<T>[];
  /** The choice stays while people look at other pages. Without it, only rows in view can be chosen. */
  keepChoice?: boolean;
  defaultSort?: string;
  empty: { title: string; body?: string; action?: ReactNode; icon?: IconName };
  tools?: ReactNode;
  /** Change it to load again after an edit. */
  version?: number;
  refreshMs?: number;
  /** Keeps two tables on one page apart in the address. */
  prefix?: string;
}

const ROW = 37;
const WINDOW_FROM = 120;
const OVERSCAN = 12;
const INTERACTIVE = 'a, button, input, select, textarea, label, [data-no-row]';

/** The text of a filter's input for a value of the address. */
function filterText(filter: Filter, value: string): string {
  if (filter.type === 'datetime') return value === '' ? '' : toLocalInput(value);
  return filter.type === 'percent' && value.trim() !== '' ? String(fromWire(value, { type: 'percent' })) : value;
}

/** The value for the address from the text of an input without a problem. */
function filterValue(filter: Filter, text: string): string {
  if (filter.type === 'datetime') return text === '' ? '' : new Date(text).toISOString();
  return filter.type === 'percent' ? String(toWire(text, { type: 'percent' }) ?? '') : text.trim();
}

/** Problem with what is typed at a filter. */
function filterProblem(filter: Filter, value: string): string | null {
  if (filter.type === 'datetime') return value !== '' && Number.isNaN(Date.parse(value)) ? i18next.t('error.validationFailed') : null;
  return validateField(value, { type: filter.type === 'select' || filter.type === 'text' ? 'text' : filter.type, min: filter.min, max: filter.max, integer: filter.integer, maxLength: 500 });
}

/** Problem with a value of the address. A link can hold anything, and an address has ratios where people type percent. */
function addressProblem(filter: Filter, value: string): string | null {
  return filterProblem(filter.type === 'percent' ? { ...filter, type: 'number' } : filter, value);
}

function FilterInput({ filter, value, onChange }: { filter: Filter; value: string; onChange: (v: string) => void }) {
  const { t } = useText();
  const local = filterText(filter, value);
  const [draft, setDraft] = useState(local);
  const [problem, setProblem] = useState<string | null>(() => (filter.type === 'datetime' ? null : addressProblem(filter, value)));
  const sent = useRef(local);
  // The address holds what this input sent. Then "90.0" stays as typed, although the address has no zero to give back.
  const given = useRef(value);
  useEffect(() => { if (local !== sent.current && value !== given.current) { given.current = value; sent.current = local; setDraft(local); setProblem(filter.type === 'datetime' ? null : addressProblem(filter, value)); } }, [local, value, filter]);
  const commit = (text: string) => {
    const issue = filterProblem(filter, text);
    setProblem(issue);
    if (issue || text === sent.current) return;
    sent.current = text;
    const next = filterValue(filter, text);
    given.current = next;
    onChange(next);
  };
  // Typing waits a moment before asking the server.
  useEffect(() => {
    if (draft === sent.current || filter.type === 'select') return undefined;
    const timer = setTimeout(() => commit(draft), 350);
    return () => clearTimeout(timer);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [draft]);
  return (
    <label className="filter" {...hint(filter.help ?? (fieldHelp(filter.name) || t('hint.filter', { name: filter.label })), filter.label)}>
      <span>{filter.label}</span>
      {filter.type === 'select' ? (
        <select value={value} onChange={(e) => onChange(e.target.value)}>
          <option value="">{t('table.any')}</option>
          {value !== '' && !filter.choices?.some((c) => c.value === value) && <option value={value}>{value}</option>}
          {filter.choices?.map((c) => <option key={c.value} value={c.value}>{c.label}</option>)}
        </select>
      ) : (
        <input
          type={filter.type === 'datetime' ? 'datetime-local' : 'text'}
          inputMode={filter.type === 'number' || filter.type === 'percent' ? 'decimal' : undefined}
          value={draft}
          aria-invalid={problem ? true : undefined}
          onChange={(e) => setDraft(e.target.value)}
          onKeyDown={(e) => { if (e.key === 'Enter') commit(draft); }}
        />
      )}
      {problem && <span className="field-error" role="alert">{problem}</span>}
    </label>
  );
}

function toLocalInput(iso: string): string {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '';
  return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
}

/** Server-driven table: filters, sorting and paging are sent to the server and kept in the address. */
export default function DataTable<T>(props: DataTableProps<T>) {
  const { id, title, about, columns, filters = [], load, rowId, rowName, onOpen, actions, bulk, keepChoice = false, defaultSort = '', empty, tools, version = 0, refreshMs = 0, prefix = '' } = props;
  const { t } = useText();
  const state = useTableState(id, filters.map((f) => f.name), defaultSort, prefix);
  const { page, size, sort } = state;
  // A link can hold anything. Values that are not valid stay visible at their filter and are not sent.
  // An empty filter is left out, because it would take the place of a default that the page sets, such as all origins.
  const filterKey = JSON.stringify(Object.fromEntries(filters.flatMap((f) => { const value = state.filters[f.name] ?? ''; return value === '' || addressProblem(f, value) ? [] : [[f.name, value]]; })));

  const fetchPage = useCallback((signal: AbortSignal) => {
    void version;
    const query: Query = { ...pageQuery(page, size), ...(JSON.parse(filterKey) as Record<string, string>) };
    const column = columns.find((c) => c.key === sort.replace(/^-/, ''));
    if (column?.sort) query.ordering = column.sort + (sort.startsWith('-') ? 'Descending' : 'Ascending');
    return load(query, signal).then((found) => ({ ...found, size }));
    // Columns are rebuilt on every render, and only their sort names matter here.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [load, page, size, sort, filterKey, version]);
  const { data, error, loading, reload } = useRemote(fetchPage, refreshMs);

  const choices = useColumns(id, columns);
  const visible = choices.visible;
  const [showFilters, setShowFilters] = useState(false);
  const [selected, setSelected] = useState<ReadonlyMap<string, T>>(new Map());
  // The closed action that somebody pressed last. Its reason is then written out; otherwise it is only a hint.
  const [asked, setAsked] = useState<string | null>(null);
  // Another filter asks for other rows, so a choice that nobody sees any more must not stay.
  const place = keepChoice ? '' : `${page} ${size} ${sort}`;
  useEffect(() => setSelected(new Map()), [place, filterKey]);

  const rows = useMemo(() => data?.objects ?? [], [data]);
  const total = data?.totalRecords ?? 0;
  const pages = Math.max(1, Math.ceil(total / size));
  const active = Object.values(state.filters).filter((v) => v !== '').length;
  // The size changes a moment before the page in the address, so only records that came with this size say which page is the last.
  useEffect(() => { if (data && data.size === size && page > pages) state.setPage(pages); }, [data, page, pages, size, state]);

  // On a phone each row is a card. Columns side by side would hide numbers behind the edge or the row menu.
  const cards = useNarrow();
  const sortable = visible.filter((c) => c.sort);
  // Long pages draw only the rows in view. Cards differ in height, so the browser skips those out of view instead.
  const scroller = useRef<HTMLDivElement>(null);
  const [view, setView] = useState({ top: 0, height: 700 });
  const windowed = !cards && rows.length > WINDOW_FROM;
  const from = windowed ? Math.max(0, Math.floor(view.top / ROW) - OVERSCAN) : 0;
  const to = windowed ? Math.min(rows.length, Math.ceil((view.top + view.height) / ROW) + OVERSCAN) : rows.length;
  const cover = useCover(scroller, !cards);
  const onScroll = () => { cover(); if (windowed && scroller.current) setView({ top: scroller.current.scrollTop, height: scroller.current.clientHeight }); };

  // A row that left the page since it was chosen is not acted on, so the number in a question is right.
  // With a choice over several pages, a row in view counts as it is now, and one of another page as it was seen last.
  const inView = new Map(rows.map((r) => [rowId(r), r]));
  const chosen = keepChoice ? [...selected].map(([key, row]) => inView.get(key) ?? row) : rows.filter((r) => selected.has(rowId(r)));
  const refusals = (chosen.length > 0 ? bulk ?? [] : []).map((b) => b.problem?.(chosen) ?? null);
  const allSelected = rows.length > 0 && rows.every((x) => selected.has(rowId(x)));
  const toggle = (row: T) => setSelected((old) => { const next = new Map(old); if (!next.delete(rowId(row))) next.set(rowId(row), row); return next; });
  const toggleAll = () => setSelected((old) => { const next = new Map(keepChoice ? old : []); for (const row of rows) if (allSelected) next.delete(rowId(row)); else next.set(rowId(row), row); return next; });
  const open = (e: MouseEvent, row: T) => { if (!(e.target instanceof Element && e.target.closest(INTERACTIVE)) && !window.getSelection()?.toString()) onOpen?.(row); };
  const span = visible.length + (bulk ? 1 : 0) + (actions ? 1 : 0);

  return (
    <section className="table-card" aria-label={title}>
      {(title || tools) && <div className="table-title">{title && <h2 {...hint(about ?? t('hint.tableTitle'), title)}>{title}</h2>}<div className="row">{tools}</div></div>}
      <TableBar
        page={page} size={size} total={data ? total : null} onPage={state.setPage} onSize={state.setSize} choices={choices}
        before={filters.length > 0 && <button type="button" className="btn btn-small filter-toggle" data-hint={t('hint.filters')} aria-expanded={showFilters} onClick={() => setShowFilters((v) => !v)}><Icon name="search" size={13} />{t('table.filters')}{active > 0 ? ` (${formatNumber(active)})` : ''}</button>}
        after={<button type="button" className="icon-btn icon-btn-sm" onClick={reload} aria-label={t('common.refresh')} data-hint={t('hint.refresh')}><Icon name="refresh" size={14} /></button>}
      />
      {filters.length > 0 && (
        <div className={showFilters ? 'filters filters-open' : 'filters'}>
          {filters.map((f) => <FilterInput key={f.name} filter={f} value={state.filters[f.name] ?? ''} onChange={(v) => state.setFilter(f.name, v)} />)}
          {active > 0 && <button type="button" className="btn btn-small" data-hint={t('hint.clearFilters')} onClick={state.clearFilters}><Icon name="close" size={13} />{t('table.clearFilters')}</button>}
        </div>
      )}
      {cards && rows.length > 0 && (bulk || sortable.length > 0) && (
        <div className="card-bar">
          {bulk && <label className="check" data-hint={t('hint.selectAll')}><input type="checkbox" checked={allSelected} onChange={toggleAll} /><span>{t('table.selectAll')}</span></label>}
          {sortable.length > 0 && (
            <SortSelect columns={sortable} sort={sort} onSort={state.setSort} />
          )}
        </div>
      )}
      {bulk && chosen.length > 0 && (
        <div className="bulk" role="status">
          <span>{t('table.selected', { count: chosen.length, value: formatNumber(chosen.length) })}</span>
          {bulk.map((b, i) => {
            const refused = refusals[i] ?? null;
            // A button with a reason stays reachable by keyboard, so that the reason is read with it.
            return <button key={b.label} {...hint(refused ?? b.hint, b.label)} type="button" className={`btn btn-small ${b.danger ? 'btn-danger' : ''}`} disabled={refused === null && (chosen.length < (b.min ?? 1) || chosen.length > (b.max ?? Infinity))} aria-disabled={refused === null ? undefined : true} aria-describedby={refused === null ? undefined : `${id}-bulk-${i}`} onClick={() => { setAsked(refused === null ? null : b.label); if (refused === null) b.onSelect(chosen, () => { setSelected(new Map()); reload(); }); }}>{b.icon && <Icon name={b.icon} size={13} />}{b.label}</button>;
          })}
          <button type="button" className="btn btn-small btn-ghost" data-hint={t('hint.clearSelection')} onClick={() => setSelected(new Map())}>{t('table.clearSelection')}</button>
          {refusals.map((reason, i) => reason && <span key={bulk[i]!.label} id={`${id}-bulk-${i}`} className={bulk[i]!.label === asked ? 'bulk-reason small' : 'sr-only'}><b>{bulk[i]!.label}</b>: {reason}</span>)}
        </div>
      )}
      {error && data && <Notice tone="danger" action={<button type="button" className="btn btn-small" data-hint={t('hint.retry')} onClick={reload}>{t('common.retry')}</button>}>{errorText(error)}</Notice>}
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : rows.length === 0 ? (
        active > 0
          ? <Empty title={t('table.noMatches')} icon="search" action={<button type="button" className="btn" data-hint={t('hint.clearFilters')} onClick={state.clearFilters}>{t('table.clearFilters')}</button>}>{t('table.noMatchesHelp')}</Empty>
          : <Empty title={empty.title} icon={empty.icon} action={empty.action}>{empty.body}</Empty>
      ) : (
        <div ref={scroller} className={windowed ? 'table-scroll table-windowed' : 'table-scroll'} onScroll={onScroll} aria-busy={loading} tabIndex={0} role="region" aria-label={title ?? t('table.rows')}>
          {/* The roles keep the meaning of a table for screen readers when its parts are laid out as cards. */}
          <table className={cards ? `data cards${bulk ? ' cards-check' : ''}` : 'data'} role={cards ? 'table' : undefined}>
            <thead>
              <tr>
                {bulk && <th scope="col" className="cell-check" data-hint={t('hint.selectAll')}><input type="checkbox" aria-label={t('table.selectAll')} checked={allSelected} onChange={toggleAll} /></th>}
                {visible.map((c) => {
                  const dir = directionOf(sort, c.key);
                  return (
                    <th key={c.key} scope="col" className={c.numeric ? 'end' : undefined} {...hint(c.help, c.label)} aria-sort={c.sort ? dir : undefined}>
                      {c.sort ? <SortButton column={c} sort={sort} onSort={state.setSort} /> : c.label}
                    </th>
                  );
                })}
                {actions && <th scope="col" className="cell-actions" data-hint={t('hint.rowActions')}><span className="sr-only">{t('table.actions')}</span></th>}
              </tr>
            </thead>
            <tbody role={cards ? 'rowgroup' : undefined}>
              {from > 0 && <tr aria-hidden="true"><td colSpan={span} style={{ height: from * ROW, padding: 0 }} /></tr>}
              {rows.slice(from, to).map((row) => {
                const key = rowId(row);
                return (
                  <tr key={key} role={cards ? 'row' : undefined} className={onOpen ? 'clickable' : undefined} aria-selected={bulk ? selected.has(key) : undefined} onClick={(e) => open(e, row)}>
                    {bulk && <td role={cards ? 'cell' : undefined} className="cell-check" data-hint={t('hint.selectRow')}><input type="checkbox" aria-label={t('table.select', { name: rowName(row) })} checked={selected.has(key)} onChange={() => toggle(row)} /></td>}
                    {visible.map((c) => <td key={c.key} {...hint(c.help, c.label)} role={cards ? 'cell' : undefined} data-label={cards && !c.pinned ? c.label : undefined} className={cards ? (c.pinned ? 'cell-main' : undefined) : c.numeric ? 'end num' : undefined}>{c.pinned && onOpen ? <PrimaryCell onOpen={() => onOpen(row)}>{c.render(row)}</PrimaryCell> : c.render(row)}</td>)}
                    {actions && <td role={cards ? 'cell' : undefined} className="cell-actions" data-hint={t('hint.rowActions')}><RowActions name={rowName(row)} actions={actions(row)} /></td>}
                  </tr>
                );
              })}
              {to < rows.length && <tr aria-hidden="true"><td colSpan={span} style={{ height: (rows.length - to) * ROW, padding: 0 }} /></tr>}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}

/** Rows open with a click. This button gives the keyboard the same thing. */
/** The menu of a row, and beside it a button for the action that people look for most. */
function RowActions({ name, actions }: { name: string; actions: readonly Action[] }) {
  const quick = actions.find((a) => a.quick);
  if (!quick) return <ActionMenu name={name} actions={actions} />;
  return <span className="row-actions"><button type="button" className="btn btn-small" aria-label={`${quick.label}: ${name}`} {...hint(quick.hint, quick.label)} onClick={quick.onSelect}>{quick.label}</button><ActionMenu name={name} actions={actions} /></span>;
}

function PrimaryCell({ children, onOpen }: { children: ReactNode; onOpen: () => void }) {
  return typeof children === 'string' || typeof children === 'number' ? <button type="button" className="btn btn-link cell-open" onClick={onOpen}><bdi>{children}</bdi></button> : <>{children}</>;
}
