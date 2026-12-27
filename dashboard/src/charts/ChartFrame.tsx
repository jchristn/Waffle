import { useState, type ReactNode } from 'react';
import Icon from '../components/Icon.tsx';
import LocalTable from '../components/LocalTable.tsx';
import { hint } from '../i18n/hints.ts';
import type { SortValue } from '../utils/sortRows.ts';
import { useText } from '../i18n/useText.ts';
import { TipBody, type TipContent } from './Tip.tsx';

export interface LegendItem { name: string; color: string; shape?: 'line' | 'box' }
export interface ChartTable { head: readonly string[]; rows: readonly (readonly string[])[]; /** The numbers behind the texts of `rows`, so that the headings sort by them. */ values: readonly (readonly SortValue[])[] }

interface Line { cells: readonly string[]; values: readonly SortValue[] }

/** Title, legend and a table with the same numbers around every chart. */
export default function ChartFrame({ title, note, help, legend = [], table, children, tools }: { title: string; note?: string; /** What the chart shows, on its title. Without it, `note` stands there. */ help?: string; legend?: readonly LegendItem[]; table: ChartTable; children: ReactNode; tools?: ReactNode }) {
  const { t } = useText();
  const [asTable, setAsTable] = useState(false);
  const none = table.rows.length === 0;
  return (
    <figure className="chart">
      <figcaption className="chart-head">
        <div><h3 {...hint(help || note || t('hint.chart'), title)}>{title}</h3>{note && <p className="muted small">{note}</p>}</div>
        <div className="row-tight">{tools}{!none && <button type="button" className="btn btn-ghost btn-small" data-hint={t(asTable ? 'hint.showChart' : 'hint.showTable')} aria-pressed={asTable} onClick={() => setAsTable((v) => !v)}><Icon name="table" size={13} />{asTable ? t('chart.showChart') : t('chart.showTable')}</button>}</div>
      </figcaption>
      {legend.length > 1 && !asTable && !none && (
        <ul className="legend">{legend.map((l) => <li key={l.name} {...hint(t('hint.legend'), l.name)}><span className={l.shape === 'line' ? 'key-line' : 'key-box'} style={{ background: l.color }} aria-hidden="true" />{l.name}</li>)}</ul>
      )}
      {none ? <p className="chart-none muted">{t('chart.noData')}</p> : asTable ? (
        <LocalTable
          className="chart-table" label={title} rows={table.rows.map((cells, i) => ({ cells, values: table.values[i] ?? [] }))} rowId={(_, i) => String(i)} pageSize={100} asCards={false}
          columns={table.head.map((h, i) => ({ key: `${i} ${h}`, label: h, help: t(i === 0 ? 'hint.chartNames' : 'hint.chartValues'), pinned: i === 0, numeric: i > 0, sortBy: (r: Line) => r.values[i] ?? null, render: (r: Line) => <span className="num">{r.cells[i]}</span> }))}
        />
      ) : children}
    </figure>
  );
}

/** Readout next to the pointer in a drawn chart. */
export function ChartTip({ x, width, ...content }: { x: number; width: number } & TipContent) {
  const right = x > width / 2;
  return <div className="tip" role="status" data-testid="tip" dir={document.documentElement.dir || undefined} style={right ? { right: width - x + 12 } : { left: x + 12 }}><TipBody {...content} /></div>;
}
