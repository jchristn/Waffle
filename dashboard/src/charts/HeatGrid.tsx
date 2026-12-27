import { Link } from 'react-router-dom';
import { heat } from './heat.ts';
import { tipText, useTip, type TipContent } from './Tip.tsx';
import LocalTable from '../components/LocalTable.tsx';
import { NO_VALUE } from '../i18n/formatters.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

export interface HeatColumn { key: string; name: string; /** What the column stands for. */ help?: string }
export interface HeatCell { value: number; /** Strength of the color, 0 to 1. */ shade: number; tip: TipContent; to?: string }
export interface HeatRow { key: string; name: string; cells: readonly (HeatCell | null)[] }

/** A value for each pair of row and column, shaded by its size. It is a table, so its headings sort it. */
export default function HeatGrid({ title, note, help, rowHead, columns, rows, format }: { title: string; note?: string; help?: string; rowHead: string; columns: readonly HeatColumn[]; rows: readonly HeatRow[]; format: (v: number) => string }) {
  const { t } = useText();
  const { on, tip } = useTip();
  return (
    <section className="table-card" aria-label={title}>
      <div className="table-title"><h3 {...hint(help || note || t('hint.chart'), title)}>{title}</h3></div>
      {note && <p className="muted small">{note}</p>}
      <LocalTable label={title} rows={rows} rowId={(r) => r.key} tableClass="heat" columns={[
        { key: 'name', label: rowHead, help: t('hint.chartNames'), pinned: true, sortBy: (r: HeatRow) => r.name, render: (r: HeatRow) => <strong>{r.name}</strong> },
        ...columns.map((c, i) => ({
          key: `column ${c.key}`, label: c.name, help: c.help ?? t('hint.heatColumn', { name: c.name }), numeric: true, sortBy: (r: HeatRow) => r.cells[i]?.value ?? null,
          style: (r: HeatRow) => { const x = r.cells[i]; return x ? { background: heat(x.shade) } : undefined; },
          render: (r: HeatRow) => {
            const x = r.cells[i];
            if (!x) return <span className="muted">{NO_VALUE}</span>;
            return x.to
              ? <Link className="heat-cell" to={x.to} aria-description={tipText(x.tip)} {...on(x.tip)}>{format(x.value)}</Link>
              : <span className="heat-cell" role="group" tabIndex={0} aria-label={tipText(x.tip)} {...on(x.tip)}>{format(x.value)}</span>;
          },
        })),
      ]} />
      {tip}
    </section>
  );
}
