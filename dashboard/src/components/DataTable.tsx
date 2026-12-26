import { useCallback, useEffect, useMemo, useRef, useState, type MouseEvent, type ReactNode } from 'react';
import ActionMenu, { type Action } from './ActionMenu.tsx';
import Icon, { type IconName } from './Icon.tsx';
import { Empty, ErrorState, Loading, Notice } from './States.tsx';
import { PAGE_SIZES, pageQuery, type Query } from '../api/query.ts';
import type { Page } from '../api/types.ts';
import { errorText } from '../utils/errorText.ts';
import { fromWire, toWire, validateField } from '../utils/validate.ts';
import { useCover } from '../hooks/useCover.ts';
import { useNarrow } from '../hooks/useNarrow.ts';
import { useRemote } from '../hooks/useRemote.ts';
import { isStringList, useStored } from '../hooks/useStored.ts';
import { useTableState } from '../hooks/useTableState.ts';
import { formatNumber } from '../i18n/formatters.ts';
import i18next from '../i18n/index.ts';
import { useText } from '../i18n/useText.ts';

export interface Column<T> {
  key: string;
  label: string;
  render: (row: T) => ReactNode;
  /** Name of the server's sort field. Without it the column cannot be sorted. */
  sort?: string;
  /** Always shown, and left out of the column picker. */
  pinned?: boolean;
  hidden?: boolean;
  numeric?: boolean;
  /** Longer explanation, shown on the heading. */
  help?: string;
}

export interface Filter {
  name: string;
  label: string;
  type: 'text' | 'select' | 'number' | 'percent' | 'datetime';
  choices?: readonly { value: string; label: string }[];
  min?: number;
  max?: number;
  integer?: boolean;
}

/** An action for the chosen rows. `done` clears the choice and loads the table again. `problem` says why it is not possible for these rows. */
export interface BulkAction<T> { label: string; icon?: IconName; danger?: boolean; min?: number; max?: number; problem?: (rows: T[]) => string | null; onSelect: (rows: T[], done: () => void) => void }

export interface DataTableProps<T> {
  /** Identifies saved columns and page size. */
  id: string;
  title?: string;
  columns: readonly Column<T>[];
  filters?: readonly Filter[];
  load: (query: Query, signal: AbortSignal) => Promise<Page<T>>;
  rowId: (row: T) => string;
  rowName: (row: T) => string;
  onOpen?: (row: T) => void;
  actions?: (row: T) => Action[];
  bulk?: readonly BulkAction<T>[];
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
    <label className="filter">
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
  const { id, title, columns, filters = [], load, rowId, rowName, onOpen, actions, bulk, defaultSort = '', empty, tools, version = 0, refreshMs = 0, prefix = '' } = props;
  const { t } = useText();
  const state = useTableState(id, filters.map((f) => f.name), defaultSort, prefix);
  const { page, size, sort } = state;
  // A link can hold anything. Values that are not valid stay visible at their filter and are not sent.
  const filterKey = JSON.stringify(Object.fromEntries(filters.map((f) => { const value = state.filters[f.name] ?? ''; return [f.name, addressProblem(f, value) ? '' : value]; })));

  const fetchPage = useCallback((signal: AbortSignal) => {
    void version;
    const query: Query = { ...pageQuery(page, size), ...(JSON.parse(filterKey) as Record<string, string>) };
    const column = columns.find((c) => c.key === sort.replace(/^-/, ''));
    if (column?.sort) query.ordering = column.sort + (sort.startsWith('-') ? 'Descending' : 'Ascending');
    return load(query, signal);
    // Columns are rebuilt on every render, and only their sort names matter here.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [load, page, size, sort, filterKey, version]);
  const { data, error, loading, reload } = useRemote(fetchPage, refreshMs);

  const [saved, setSaved] = useStored<string[] | null>(`waffle.table.${id}.columns`, null, (v): v is string[] | null => v === null || isStringList(v));
  const [picking, setPicking] = useState(false);
  const [showFilters, setShowFilters] = useState(false);
  const isShown = (c: Column<T>) => c.pinned === true || (saved ? saved.includes(c.key) : !c.hidden);
  const visible = columns.filter(isShown);
  const [selected, setSelected] = useState<ReadonlySet<string>>(new Set());
  useEffect(() => setSelected(new Set()), [page, size, sort, filterKey]);

  const rows = useMemo(() => data?.objects ?? [], [data]);
  const total = data?.totalRecords ?? 0;
  const pages = Math.max(1, Math.ceil(total / size));
  const active = Object.values(state.filters).filter((v) => v !== '').length;
  useEffect(() => { if (data && page > pages) state.setPage(pages); }, [data, page, pages, state]);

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
  const chosen = rows.filter((r) => selected.has(rowId(r)));
  const refusals = (chosen.length > 0 ? bulk ?? [] : []).map((b) => b.problem?.(chosen) ?? null);
  const allIds = rows.map(rowId);
  const allSelected = allIds.length > 0 && allIds.every((x) => selected.has(x));
  const toggle = (key: string) => setSelected((old) => { const next = new Set(old); if (!next.delete(key)) next.add(key); return next; });
  const open = (e: MouseEvent, row: T) => { if (!(e.target instanceof Element && e.target.closest(INTERACTIVE)) && !window.getSelection()?.toString()) onOpen?.(row); };
  const span = visible.length + (bulk ? 1 : 0) + (actions ? 1 : 0);
  const pager = (name: IconName, label: string, target: number, disabled: boolean) => (
    <button type="button" className="icon-btn icon-btn-sm" aria-label={label} title={label} disabled={disabled} onClick={() => state.setPage(target)}><Icon name={name} /></button>
  );

  return (
    <section className="table-card" aria-label={title}>
      {(title || tools) && <div className="table-title">{title && <h2>{title}</h2>}<div className="row">{tools}</div></div>}
      <div className="table-bar">
        <div className="row-tight">
          {pager('first', t('table.first'), 1, page <= 1)}
          {pager('prev', t('table.previous'), page - 1, page <= 1)}
          <PageJump page={Math.min(page, pages)} pages={pages} onJump={state.setPage} />
          {pager('next', t('table.next'), page + 1, page >= pages)}
          {pager('last', t('table.last'), pages, page >= pages)}
        </div>
        <span className="table-count" aria-live="polite">
          {data && (total === 0 ? t('table.none') : t('table.range', { from: formatNumber((page - 1) * size + 1), to: formatNumber(Math.min(total, page * size)), count: total, total: formatNumber(total) }))}
        </span>
        <div className="row-tight table-bar-end">
          <label className="row-tight small"><span className="hide-small muted">{t('table.perPage')}</span>
            <select className="size-select" aria-label={t('table.perPage')} value={size} onChange={(e) => state.setSize(Number(e.target.value))}>{PAGE_SIZES.map((s) => <option key={s} value={s}>{formatNumber(s)}</option>)}</select>
          </label>
          {filters.length > 0 && <button type="button" className="btn btn-small filter-toggle" aria-expanded={showFilters} onClick={() => setShowFilters((v) => !v)}><Icon name="search" size={13} />{t('table.filters')}{active > 0 ? ` (${formatNumber(active)})` : ''}</button>}
          <button type="button" className="btn btn-small" aria-expanded={picking} aria-label={t('table.columns')} title={t('table.columns')} onClick={() => setPicking((v) => !v)}><Icon name="columns" size={13} /><span className="hide-small">{t('table.columns')}</span></button>
          <button type="button" className="icon-btn icon-btn-sm" onClick={reload} aria-label={t('common.refresh')} title={t('common.refresh')}><Icon name="refresh" size={14} /></button>
        </div>
      </div>
      {picking && (
        <fieldset className="column-picker">
          <legend>{t('table.chooseColumns')}</legend>
          {columns.filter((c) => !c.pinned).map((c) => (
            <label key={c.key} className="check"><input type="checkbox" checked={isShown(c)} onChange={(e) => setSaved(columns.filter((x) => (x.key === c.key ? e.target.checked : isShown(x)) && !x.pinned).map((x) => x.key))} /><span>{c.label}</span></label>
          ))}
          <button type="button" className="btn btn-small" onClick={() => setSaved(null)}>{t('table.defaultColumns')}</button>
        </fieldset>
      )}
      {filters.length > 0 && (
        <div className={showFilters ? 'filters filters-open' : 'filters'}>
          {filters.map((f) => <FilterInput key={f.name} filter={f} value={state.filters[f.name] ?? ''} onChange={(v) => state.setFilter(f.name, v)} />)}
          {active > 0 && <button type="button" className="btn btn-small" onClick={state.clearFilters}><Icon name="close" size={13} />{t('table.clearFilters')}</button>}
        </div>
      )}
      {cards && rows.length > 0 && (bulk || sortable.length > 0) && (
        <div className="card-bar">
          {bulk && <label className="check"><input type="checkbox" checked={allSelected} onChange={() => setSelected(new Set(allSelected ? [] : allIds))} /><span>{t('table.selectAll')}</span></label>}
          {sortable.length > 0 && (
            <label className="row-tight"><span className="muted">{t('table.sort')}</span>
              <select value={sort} onChange={(e) => state.setSort(e.target.value)}>
                {!sortable.some((c) => c.key === sort.replace(/^-/, '')) && <option value={sort}>{t('form.choose')}</option>}
                {sortable.flatMap((c) => [<option key={c.key} value={c.key}>{t('table.ascending', { name: c.label })}</option>, <option key={`-${c.key}`} value={`-${c.key}`}>{t('table.descending', { name: c.label })}</option>])}
              </select>
            </label>
          )}
        </div>
      )}
      {bulk && chosen.length > 0 && (
        <div className="bulk" role="status">
          <span>{t('table.selected', { count: chosen.length, value: formatNumber(chosen.length) })}</span>
          {bulk.map((b, i) => {
            const refused = refusals[i] ?? null;
            // A button with a reason stays reachable by keyboard, so that the reason is read with it.
            return <button key={b.label} type="button" className={`btn btn-small ${b.danger ? 'btn-danger' : ''}`} disabled={refused === null && (chosen.length < (b.min ?? 1) || chosen.length > (b.max ?? Infinity))} aria-disabled={refused === null ? undefined : true} aria-describedby={refused === null ? undefined : `${id}-bulk-${i}`} onClick={() => { if (refused === null) b.onSelect(chosen, () => { setSelected(new Set()); reload(); }); }}>{b.icon && <Icon name={b.icon} size={13} />}{b.label}</button>;
          })}
          <button type="button" className="btn btn-small btn-ghost" onClick={() => setSelected(new Set())}>{t('table.clearSelection')}</button>
          {refusals.map((reason, i) => reason && <span key={bulk[i]!.label} id={`${id}-bulk-${i}`} className="bulk-reason small"><b>{bulk[i]!.label}</b>: {reason}</span>)}
        </div>
      )}
      {error && data && <Notice tone="danger" action={<button type="button" className="btn btn-small" onClick={reload}>{t('common.retry')}</button>}>{errorText(error)}</Notice>}
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : rows.length === 0 ? (
        active > 0
          ? <Empty title={t('table.noMatches')} icon="search" action={<button type="button" className="btn" onClick={state.clearFilters}>{t('table.clearFilters')}</button>}>{t('table.noMatchesHelp')}</Empty>
          : <Empty title={empty.title} icon={empty.icon} action={empty.action}>{empty.body}</Empty>
      ) : (
        <div ref={scroller} className={windowed ? 'table-scroll table-windowed' : 'table-scroll'} onScroll={onScroll} aria-busy={loading} tabIndex={0} role="region" aria-label={title ?? t('table.rows')}>
          {/* The roles keep the meaning of a table for screen readers when its parts are laid out as cards. */}
          <table className={cards ? `data cards${bulk ? ' cards-check' : ''}` : 'data'} role={cards ? 'table' : undefined}>
            <thead>
              <tr>
                {bulk && <th scope="col" className="cell-check"><input type="checkbox" aria-label={t('table.selectAll')} checked={allSelected} onChange={() => setSelected(new Set(allSelected ? [] : allIds))} /></th>}
                {visible.map((c) => {
                  const dir = sort === c.key ? 'ascending' : sort === `-${c.key}` ? 'descending' : 'none';
                  return (
                    <th key={c.key} scope="col" className={c.numeric ? 'end' : undefined} title={c.help} aria-sort={c.sort ? dir : undefined}>
                      {c.sort ? <button type="button" className="sort" onClick={() => state.setSort(dir === 'descending' ? c.key : dir === 'ascending' ? `-${c.key}` : c.numeric ? `-${c.key}` : c.key)}>{c.label}<span aria-hidden="true" className={dir === 'none' ? 'sort-mark sort-idle' : 'sort-mark'}>{dir === 'ascending' ? '▲' : '▼'}</span></button> : c.label}
                    </th>
                  );
                })}
                {actions && <th scope="col" className="cell-actions"><span className="sr-only">{t('table.actions')}</span></th>}
              </tr>
            </thead>
            <tbody role={cards ? 'rowgroup' : undefined}>
              {from > 0 && <tr aria-hidden="true"><td colSpan={span} style={{ height: from * ROW, padding: 0 }} /></tr>}
              {rows.slice(from, to).map((row) => {
                const key = rowId(row);
                return (
                  <tr key={key} role={cards ? 'row' : undefined} className={onOpen ? 'clickable' : undefined} aria-selected={bulk ? selected.has(key) : undefined} onClick={(e) => open(e, row)}>
                    {bulk && <td role={cards ? 'cell' : undefined} className="cell-check"><input type="checkbox" aria-label={t('table.select', { name: rowName(row) })} checked={selected.has(key)} onChange={() => toggle(key)} /></td>}
                    {visible.map((c) => <td key={c.key} role={cards ? 'cell' : undefined} data-label={cards && !c.pinned ? c.label : undefined} className={cards ? (c.pinned ? 'cell-main' : undefined) : c.numeric ? 'end num' : undefined}>{c.pinned && onOpen ? <PrimaryCell onOpen={() => onOpen(row)}>{c.render(row)}</PrimaryCell> : c.render(row)}</td>)}
                    {actions && <td role={cards ? 'cell' : undefined} className="cell-actions"><ActionMenu name={rowName(row)} actions={actions(row)} /></td>}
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
function PrimaryCell({ children, onOpen }: { children: ReactNode; onOpen: () => void }) {
  return typeof children === 'string' || typeof children === 'number' ? <button type="button" className="btn btn-link" onClick={onOpen}><bdi>{children}</bdi></button> : <>{children}</>;
}

function PageJump({ page, pages, onJump }: { page: number; pages: number; onJump: (page: number) => void }) {
  const { t } = useText();
  const [draft, setDraft] = useState(String(page));
  useEffect(() => setDraft(String(page)), [page]);
  const problem = validateField(draft, { type: 'number', required: true, integer: true, min: 1, max: pages });
  const go = () => { if (problem) setDraft(String(page)); else if (Number(draft) !== page) onJump(Number(draft)); };
  return (
    <span className="row-tight small">
      <span className="hide-small">{t('table.page')}</span>
      <input className="page-input" inputMode="numeric" aria-label={t('table.goToPage')} aria-invalid={problem ? true : undefined} title={problem ?? t('table.goToPage')} value={draft} onChange={(e) => setDraft(e.target.value)} onBlur={go} onKeyDown={(e) => { if (e.key === 'Enter') go(); }} />
      <span className="nowrap">{t('table.ofPages', { count: pages, total: formatNumber(pages) })}</span>
    </span>
  );
}
