import type { ReactNode } from 'react';
import ChartFrame from './ChartFrame.tsx';

export interface BarRow { key: string; name: string; value: number; detail?: string; onPick?: () => void }

/** Ranked horizontal bars in one color. Each bar carries its value. */
export default function BarList({ title, note, rows, format, nameHead, valueHead, max, tools }: { title: string; note?: string; rows: readonly BarRow[]; format: (v: number) => string; nameHead: string; valueHead: string; max?: number; tools?: ReactNode }) {
  const top = max ?? Math.max(...rows.map((r) => r.value), 0);
  return (
    <ChartFrame title={title} note={note} tools={tools} table={{ head: [nameHead, valueHead], rows: rows.map((r) => [r.name, format(r.value)]) }}>
      <ul className="bars">
        {rows.map((r) => {
          const body = (
            <>
              <span className="bar-name wrap-anywhere">{r.name}</span>
              <span className="bar-track"><span className="bar-fill" style={{ width: `${top > 0 ? Math.min(100, (r.value / top) * 100) : 0}%` }} /></span>
              <span className="bar-value num">{format(r.value)}</span>
            </>
          );
          return <li key={r.key} title={r.detail}>{r.onPick ? <button type="button" className="bar-row" onClick={r.onPick}>{body}</button> : <div className="bar-row">{body}</div>}</li>;
        })}
      </ul>
    </ChartFrame>
  );
}
