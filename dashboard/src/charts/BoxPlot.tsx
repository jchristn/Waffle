import { useState } from 'react';
import ChartFrame from './ChartFrame.tsx';
import { linear, logTicks, niceTicks, spacedTicks, timeTicks } from './scale.ts';
import { tipText, useTip, type TipRow } from './Tip.tsx';
import type { ValueSpread } from '../api/types.ts';
import { useWidth } from '../hooks/useWidth.ts';
import { NO_VALUE } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';

export interface BoxRow { key: string; name: string; spread: ValueSpread; details?: readonly TipRow[]; onPick?: () => void }

const PARTS = ['minimum', 'p05', 'p25', 'median', 'p75', 'p95', 'maximum', 'mean'] as const;

/** Ends of the thin line: the 5th and 95th percentile, or the extremes of a few values. */
export const whiskers = (s: ValueSpread): readonly [number, number] => [s.p05 ?? s.minimum, s.p95 ?? s.maximum];

/** Whether values lie so far apart that most of them would be squeezed at the start of an even scale. */
export function farApart(rows: readonly { spread: ValueSpread }[]): boolean {
  const middles = rows.map((r) => r.spread.median).filter((v) => v > 0);
  return middles.length > 1 && Math.max(...rows.map((r) => whiskers(r.spread)[1])) > 25 * Math.min(...middles);
}

/** How a measurement is spread, one row per model: the box holds the middle half, the mark in it is the median. */
export default function BoxPlot({ title, note, help, rows, format, nameHead, time = false }: { title: string; note?: string; help?: string; rows: readonly BoxRow[]; format: (v: number) => string; nameHead: string; /** Whether the values are milliseconds. */ time?: boolean }) {
  const { t, label } = useText();
  const { on, tip } = useTip();
  const [ref, width] = useWidth(320);
  const [asked, setAsked] = useState<boolean | null>(null);
  const log = asked ?? farApart(rows);
  const ends = rows.flatMap((r) => whiskers(r.spread));
  const top = Math.max(...ends, 0) || 1;
  const positive = ends.concat(rows.map((r) => r.spread.median)).filter((v) => v > 0);
  const low = Math.min(...positive, top);
  const ticks = time ? timeTicks(log ? low : 0, top, log) : log ? logTicks(low, top) : niceTicks(0, top);
  const first = ticks[0]!, last = ticks.at(-1)!;
  const place = log ? (v: number) => linear([Math.log10(first), Math.log10(last)], [0, 100])(Math.log10(Math.max(v, first))) : linear([first, last], [0, 100]);
  const at = (v: number) => `${Math.min(100, Math.max(0, place(v)))}%`;
  const shown = spacedTicks(ticks, (v) => (place(v) / 100) * width, Math.max(48, ...ticks.map((v) => format(v).length * 6.8 + 8)));
  const grid = shown.map((v) => <i key={v} style={{ left: at(v) }} />);
  return (
    <ChartFrame title={title} note={note} help={help} tools={rows.length > 0 && <button type="button" className="btn btn-ghost btn-small" data-hint={t('hint.logScale')} aria-pressed={log} onClick={() => setAsked(!log)}>{t('chart.logScale')}</button>}
      table={{ head: [nameHead, ...PARTS.map((p) => label('spread', p)), label('field', 'count')], rows: rows.map((r) => [r.name, ...PARTS.map((p) => { const v = r.spread[p]; return v === null ? NO_VALUE : format(v); }), String(r.spread.count)]), values: rows.map((r) => [r.name, ...PARTS.map((p) => r.spread[p]), r.spread.count]) }}>
      <div className="scores">
        <div className="score-axis" aria-hidden="true"><span /><span className="score-scale" dir="ltr" ref={ref}>{shown.map((v) => <span key={v} style={{ left: at(v) }}>{format(v)}</span>)}</span><span /></div>
        {rows.map((r) => {
          const s = r.spread, [from, to] = whiskers(s);
          const content = { title: r.name, rows: [...PARTS.filter((p) => s[p] !== null).map((p) => ({ name: label('spread', p), value: format(s[p]!), color: p === 'median' ? 'var(--series-1)' : undefined })), { name: label('field', 'count'), value: String(s.count) }, ...(r.details ?? [])] };
          const inner = (
            <>
              <span className="score-name">{r.name}</span>
              <span className="score-track box-track" dir="ltr">
                {grid}
                <b style={{ left: at(from), right: `${100 - Number.parseFloat(at(to))}%` }} />
                <span className="box-body" style={{ left: at(s.p25), right: `${100 - Number.parseFloat(at(s.p75))}%` }} />
                <span className="box-median" style={{ left: at(s.median) }} />
              </span>
              <span className="score-value num">{format(s.median)}</span>
            </>
          );
          return r.onPick
            ? <button key={r.key} type="button" className="score-row box-row" aria-description={tipText(content)} {...on(content)} onClick={r.onPick}>{inner}</button>
            : <div key={r.key} className="score-row box-row" role="group" tabIndex={0} aria-label={tipText(content)} {...on(content)}>{inner}</div>;
        })}
      </div>
      {tip}
    </ChartFrame>
  );
}
