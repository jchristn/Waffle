import type { ReactNode } from 'react';
import ChartFrame from './ChartFrame.tsx';
import { tipText, useTip, type TipRow } from './Tip.tsx';

export interface BarRow { key: string; name: string; value: number; /** More values for the readout, below the one of the bar. */ details?: readonly TipRow[]; /** A sentence for the readout. */ hint?: string; onPick?: () => void }

/** Ranked horizontal bars in one color. Each bar carries its value, and its readout the details. */
export default function BarList({ title, note, help, rows, format, formatFull = format, nameHead, valueHead, max, tools }: { title: string; note?: string; help?: string; rows: readonly BarRow[]; format: (v: number) => string; /** Longer form of the value for the readout. */ formatFull?: (v: number) => string; nameHead: string; valueHead: string; max?: number; tools?: ReactNode }) {
  const top = max ?? Math.max(...rows.map((r) => r.value), 0);
  const { on, tip } = useTip();
  return (
    <ChartFrame title={title} note={note} help={help} tools={tools} table={{ head: [nameHead, valueHead], rows: rows.map((r) => [r.name, format(r.value)]), values: rows.map((r) => [r.name, r.value]) }}>
      <ul className="bars">
        {rows.map((r) => {
          const body = (
            <>
              <span className="bar-name wrap-anywhere">{r.name}</span>
              <span className="bar-track"><span className="bar-fill" style={{ width: `${top > 0 ? Math.min(100, (r.value / top) * 100) : 0}%` }} /></span>
              <span className="bar-value num">{format(r.value)}</span>
            </>
          );
          const content = { title: r.name, rows: [{ name: valueHead, value: formatFull(r.value), color: 'var(--series-1)' }, ...(r.details ?? [])], note: r.hint };
          return <li key={r.key}>{r.onPick ? <button type="button" className="bar-row" aria-description={tipText(content)} {...on(content)} onClick={r.onPick}>{body}</button> : <div className="bar-row" role="group" tabIndex={0} aria-label={tipText(content)} {...on(content)}>{body}</div>}</li>;
        })}
      </ul>
      {tip}
    </ChartFrame>
  );
}
