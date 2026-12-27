import { useState, type ReactNode } from 'react';
import ChartFrame, { ChartTip } from './ChartFrame.tsx';
import { meet, type Box } from './place.ts';
import { labelPlace, linear, logTicks, niceTicks, spacedTicks, timeTicks } from './scale.ts';
import { tipText, type TipRow } from './Tip.tsx';
import { useWidth } from '../hooks/useWidth.ts';
import { useText } from '../i18n/useText.ts';

export interface ScatterPoint { key: string; name: string; x: number; y: number; details?: readonly TipRow[]; onPick?: () => void }
export interface ScatterAxis { name: string; format: (v: number) => string; /** Shorter form for the axis. */ tick?: (v: number) => string; /** Whether more is better. */ more: boolean; /** Whether the values are milliseconds. */ time?: boolean; /** Largest possible value, such as 1 for a share. */ limit?: number }

/** Points that no other one beats in both values. They are the choices worth weighing against each other. */
export function frontier<T extends { x: number; y: number }>(points: readonly T[], moreX: boolean, moreY: boolean): T[] {
  const better = (a: number, b: number, more: boolean) => (more ? a > b : a < b);
  const beaten = (p: T) => points.some((q) => q !== p && !better(p.x, q.x, moreX) && !better(p.y, q.y, moreY) && (better(q.x, p.x, moreX) || better(q.y, p.y, moreY)));
  return points.filter((p) => !beaten(p)).sort((a, b) => a.x - b.x);
}

/** Places for the names next to their points. A name without room is left out: its readout and the table have it. */
export function placeNames(points: readonly { px: number; py: number; name: string }[], area: Box): ({ x: number; y: number; anchor: 'start' | 'middle' | 'end' } | null)[] {
  const taken: Box[] = points.map((p) => ({ x: p.px - 7, y: p.py - 7, w: 14, h: 14 }));
  return points.map((p, i) => {
    const w = [...p.name].reduce((n, c) => n + (c.codePointAt(0)! > 0x2e80 ? 12 : 6.6), 4), h = 14;
    const tries = [
      { box: { x: p.px + 9, y: p.py - 7, w, h }, x: p.px + 10, y: p.py + 4, anchor: 'start' as const },
      { box: { x: p.px - 9 - w, y: p.py - 7, w, h }, x: p.px - 10, y: p.py + 4, anchor: 'end' as const },
      { box: { x: p.px - w / 2, y: p.py - 23, w, h }, x: p.px, y: p.py - 12, anchor: 'middle' as const },
      { box: { x: p.px - w / 2, y: p.py + 9, w, h }, x: p.px, y: p.py + 20, anchor: 'middle' as const },
    ];
    const free = tries.find(({ box }) => box.x >= area.x && box.x + box.w <= area.x + area.w && box.y >= area.y && box.y + box.h <= area.y + area.h && !taken.some((o, k) => k !== i && meet(o, box)));
    if (!free) return null;
    taken.push(free.box);
    return { x: free.x, y: free.y, anchor: free.anchor };
  });
}

const PAD = { top: 14, right: 30, bottom: 28, left: 62 };

function domain(values: readonly number[], { limit, time = false }: ScatterAxis): number[] {
  const min = Math.min(...values), max = Math.max(...values), room = (max - min || Math.abs(max) || 1) * 0.12;
  // Shares that lie close together would be one heap on a scale from zero.
  const from = Math.max(0, min - room), ticks = time ? timeTicks(from, max + room, false, 5) : niceTicks(from, max + room, 5);
  const inside = limit === undefined ? ticks : ticks.filter((v) => v <= limit + 1e-9);
  return inside.length > 1 ? inside : ticks;
}

/** Two measurements of each model against each other, with a line through those that no other model beats in both. */
export default function ScatterPlot({ title, note, help, points, x, y, nameHead, height = 360, tools, frontierName }: { title: string; note?: string; help?: string; points: readonly ScatterPoint[]; x: ScatterAxis; y: ScatterAxis; nameHead: string; height?: number; tools?: ReactNode; frontierName: string }) {
  const { t } = useText();
  const [ref, width] = useWidth();
  const [at, setAt] = useState<number | null>(null);
  const [asked, setAsked] = useState<boolean | null>(null);
  const xs = points.map((p) => p.x);
  const canLog = xs.length > 1 && xs.every((v) => v > 0) && x.limit === undefined;
  const log = canLog && (asked ?? Math.max(...xs) > 25 * Math.min(...xs));
  const xTicks = points.length === 0 ? [0, 1] : log ? (x.time ? timeTicks(Math.min(...xs), Math.max(...xs), true) : logTicks(Math.min(...xs), Math.max(...xs))) : domain(xs, x);
  const yTicks = points.length === 0 ? [0, 1] : domain(points.map((p) => p.y), y);
  const scale = (v: number) => (log ? Math.log10(v) : v);
  const xText = x.tick ?? x.format;
  const px = linear([scale(xTicks[0]!), scale(xTicks.at(-1)!)], [PAD.left, width - PAD.right]), py = linear([yTicks[0]!, yTicks.at(-1)!], [height - PAD.bottom, PAD.top]);
  const best = frontier(points, x.more, y.more), top = new Set(best.map((p) => p.key));
  const placed = placeNames(points.map((p) => ({ px: px(scale(p.x)), py: py(p.y), name: p.name })), { x: PAD.left, y: 0, w: width - PAD.left, h: height - PAD.bottom });
  const readout = (p: ScatterPoint) => ({ title: p.name, rows: [{ name: x.name, value: x.format(p.x), color: top.has(p.key) ? 'var(--series-1)' : 'var(--chart-muted)' }, { name: y.name, value: y.format(p.y) }, ...(p.details ?? [])], note: top.has(p.key) ? frontierName : undefined });
  const current = at === null ? undefined : points[at];
  const better = (axis: ScatterAxis, arrow: readonly [string, string]) => `${axis.name} (${t(axis.more ? 'chart.moreBetter' : 'chart.lessBetter')} ${axis.more ? arrow[0] : arrow[1]})`;
  return (
    <ChartFrame title={title} note={note} help={help} legend={points.length > 0 ? [{ name: frontierName, color: 'var(--series-1)' }, { name: t('chart.beaten'), color: 'var(--chart-muted)' }] : []}
      tools={<>{tools}{canLog && <button type="button" className="btn btn-ghost btn-small" data-hint={t('hint.logScale')} aria-pressed={log} onClick={() => setAsked(!log)}>{t('chart.logScale')}</button>}</>}
      table={{ head: [nameHead, x.name, y.name], rows: points.map((p) => [p.name, x.format(p.x), y.format(p.y)]), values: points.map((p) => [p.name, p.x, p.y]) }}>
      <div className="plot" ref={ref} dir="ltr">
        <svg width={width} height={height} role="group" aria-label={title}>
          {yTicks.map((v) => <g key={v}><line className="grid" x1={PAD.left} x2={width - PAD.right} y1={py(v)} y2={py(v)} /><text className="axis" x={PAD.left - 8} y={py(v) + 4} textAnchor="end">{(y.tick ?? y.format)(v)}</text></g>)}
          {spacedTicks(xTicks, (v) => px(scale(v)), Math.max(48, ...xTicks.map((v) => xText(v).length * 6.8 + 10))).map((v) => <g key={v}><line className="grid" x1={px(scale(v))} x2={px(scale(v))} y1={PAD.top} y2={height - PAD.bottom} /><text className="axis" x={labelPlace(px(scale(v)), xText(v), width)} y={height - PAD.bottom + 16} textAnchor="middle">{xText(v)}</text></g>)}
          <line className="base" x1={PAD.left} x2={width - PAD.right} y1={height - PAD.bottom} y2={height - PAD.bottom} />
          {best.length > 1 && <polyline className="line frontier" points={best.map((p) => `${px(scale(p.x))},${py(p.y)}`).join(' ')} />}
          {points.map((p, i) => (
            <g key={p.key} className="spot" role={p.onPick ? 'button' : 'img'} tabIndex={0} aria-label={tipText(readout(p))} style={{ cursor: p.onPick ? 'pointer' : undefined }}
              onPointerEnter={() => setAt(i)} onPointerLeave={() => setAt(null)} onFocus={() => setAt(i)} onBlur={() => setAt(null)} onClick={() => p.onPick?.()} onKeyDown={(e) => { if (e.key === 'Escape') setAt(null); if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); p.onPick?.(); } }}>
              <circle cx={px(scale(p.x))} cy={py(p.y)} r={14} fill="transparent" />
              <circle className="dot" cx={px(scale(p.x))} cy={py(p.y)} r={6} style={{ fill: top.has(p.key) ? 'var(--series-1)' : 'var(--chart-muted)' }} />
              {placed[i] && <text className="spot-name" x={placed[i].x} y={placed[i].y} textAnchor={placed[i].anchor}>{p.name}</text>}
            </g>
          ))}
        </svg>
        {current && <ChartTip x={px(scale(current.x))} width={width} {...readout(current)} />}
      </div>
      <p className="muted small">{t('charts.y')}: {better(y, ['↑', '↓'])}<br />{t('charts.x')}: {better(x, ['→', '←'])}</p>
    </ChartFrame>
  );
}
