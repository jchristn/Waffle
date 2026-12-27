import { useEffect, useState, type ReactNode } from 'react';
import ColumnChooser from './ColumnChooser.tsx';
import Icon, { type IconName } from './Icon.tsx';
import { PAGE_SIZES } from '../api/query.ts';
import type { ColumnChoice, ColumnChoices } from '../hooks/useColumns.ts';
import { formatNumber } from '../i18n/formatters.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { validateField } from '../utils/validate.ts';

/** The bar above every table: pages, number of records, page size and columns. */
export default function TableBar<C extends ColumnChoice>({ page, size, total, onPage, onSize, choices, before, after }: {
  page: number; size: number;
  /** Not known while the first page loads. */
  total: number | null;
  onPage: (page: number) => void; onSize: (size: number) => void; choices: ColumnChoices<C>;
  /** Controls before and after the button for the columns. */
  before?: ReactNode; after?: ReactNode;
}) {
  const { t } = useText();
  const count = total ?? 0;
  const pages = Math.max(1, Math.ceil(count / size));
  const step = (name: IconName, label: string, help: string, target: number, disabled: boolean) => (
    <button type="button" className="icon-btn icon-btn-sm" aria-label={label} {...hint(help, label)} disabled={disabled} onClick={() => onPage(target)}><Icon name={name} /></button>
  );
  return (
    <div className="table-bar">
      <div className="row-tight">
        {step('first', t('table.first'), t('hint.firstPage'), 1, page <= 1)}
        {step('prev', t('table.previous'), t('hint.previousPage'), page - 1, page <= 1)}
        <PageJump page={Math.min(page, pages)} pages={pages} onJump={onPage} />
        {step('next', t('table.next'), t('hint.nextPage'), page + 1, page >= pages)}
        {step('last', t('table.last'), t('hint.lastPage'), pages, page >= pages)}
      </div>
      <span className="table-count" aria-live="polite" data-hint={t('hint.tableCount')}>
        {total !== null && (count === 0 ? t('table.none') : t('table.range', { from: formatNumber((page - 1) * size + 1), to: formatNumber(Math.min(count, page * size)), count, total: formatNumber(count) }))}
      </span>
      <div className="row-tight table-bar-end">
        <label className="row-tight small" data-hint={t('hint.perPage')}><span className="hide-small muted">{t('table.perPage')}</span>
          <select className="size-select" aria-label={t('table.perPage')} value={size} onChange={(e) => onSize(Number(e.target.value))}>{PAGE_SIZES.map((s) => <option key={s} value={s}>{formatNumber(s)}</option>)}</select>
        </label>
        {before}
        <ColumnChooser choices={choices} />
        {after}
      </div>
    </div>
  );
}

function PageJump({ page, pages, onJump }: { page: number; pages: number; onJump: (page: number) => void }) {
  const { t } = useText();
  const [draft, setDraft] = useState(String(page));
  useEffect(() => setDraft(String(page)), [page]);
  const problem = validateField(draft, { type: 'number', required: true, integer: true, min: 1, max: pages });
  const go = () => { if (problem) setDraft(String(page)); else if (Number(draft) !== page) onJump(Number(draft)); };
  return (
    <span className="row-tight small" data-hint={t('hint.goToPage')}>
      <span className="hide-small">{t('table.page')}</span>
      <input className="page-input" inputMode="numeric" aria-label={t('table.goToPage')} aria-invalid={problem ? true : undefined} data-hint={problem ?? t('hint.goToPage')} value={draft} onChange={(e) => setDraft(e.target.value)} onBlur={go} onKeyDown={(e) => { if (e.key === 'Enter') go(); }} />
      <span className="nowrap">{t('table.ofPages', { count: pages, total: formatNumber(pages) })}</span>
    </span>
  );
}
