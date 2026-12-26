import { useState, type ReactNode } from 'react';
import Icon from '../components/Icon.tsx';
import LocalTable from '../components/LocalTable.tsx';
import { useText } from '../i18n/useText.ts';

export interface LegendItem { name: string; color: string; shape?: 'line' | 'box' }
export interface ChartTable { head: readonly string[]; rows: readonly (readonly string[])[] }

/** Title, legend and a table with the same numbers around every chart. */
export default function ChartFrame({ title, note, legend = [], table, children, tools }: { title: string; note?: string; legend?: readonly LegendItem[]; table: ChartTable; children: ReactNode; tools?: ReactNode }) {
  const { t } = useText();
  const [asTable, setAsTable] = useState(false);
  const none = table.rows.length === 0;
  return (
    <figure className="chart">
      <figcaption className="chart-head">
        <div><h3>{title}</h3>{note && <p className="muted small">{note}</p>}</div>
        <div className="row-tight">{tools}{!none && <button type="button" className="btn btn-ghost btn-small" aria-pressed={asTable} onClick={() => setAsTable((v) => !v)}><Icon name="table" size={13} />{asTable ? t('chart.showChart') : t('chart.showTable')}</button>}</div>
      </figcaption>
      {legend.length > 1 && !asTable && !none && (
        <ul className="legend">{legend.map((l) => <li key={l.name}><span className={l.shape === 'line' ? 'key-line' : 'key-box'} style={{ background: l.color }} aria-hidden="true" />{l.name}</li>)}</ul>
      )}
      {none ? <p className="chart-none muted">{t('chart.noData')}</p> : asTable ? (
        <LocalTable
          className="chart-table" label={title} rows={table.rows} rowId={(_, i) => String(i)} pageSize={100} asCards={false}
          columns={table.head.map((h, i) => ({ key: `${i} ${h}`, label: h, pinned: i === 0, render: (r: readonly string[]) => <span className="num">{r[i]}</span> }))}
        />
      ) : children}
    </figure>
  );
}

export interface TipRow { name?: string; value: string; color?: string }

/** Readout next to the pointer. Values come first; names explain them. */
export function ChartTip({ x, width, title, rows }: { x: number; width: number; title: string; rows: readonly TipRow[] }) {
  const right = x > width / 2;
  return (
    <div className="tip" role="status" style={right ? { right: width - x + 12 } : { left: x + 12 }}>
      <div className="tip-title">{title}</div>
      {rows.map((r, i) => (
        <div key={i} className="tip-row">{r.color && <span className="key-line" style={{ background: r.color }} aria-hidden="true" />}<strong>{r.value}</strong>{r.name && <span>{r.name}</span>}</div>
      ))}
    </div>
  );
}
