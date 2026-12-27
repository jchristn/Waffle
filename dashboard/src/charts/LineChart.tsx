import { useId, useMemo, useState, type KeyboardEvent, type PointerEvent } from 'react';
import ChartFrame, { ChartTip } from './ChartFrame.tsx';
import type { TipRow } from './Tip.tsx';
import { linear, niceTicks, spacedTicks, seriesColor } from './scale.ts';
import { useWidth } from '../hooks/useWidth.ts';
import { NO_VALUE } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';

export interface LinePoint { x: number; y: number | null; low?: number | null; high?: number | null; /** More values for the readout. Shown when no other line has a point there. */ details?: readonly TipRow[] }
export interface LineSeries { name: string; points: readonly LinePoint[]; /** Color slot. A series keeps its slot when others are filtered out. */ slot?: number }

interface Props {
  title: string;
  note?: string;
  /** What the chart shows, on its title. Without it, `note` stands there. */
  help?: string;
  series: readonly LineSeries[];
  xName: string;
  formatX: (x: number) => string;
  formatY: (y: number) => string;
  /** Longer form of a value for the readout. */
  formatFull?: (y: number) => string;
  formatXAxis?: (x: number) => string;
  /** Fixed vertical range, such as 0 to 1 for scores. */
  range?: readonly [number, number];
  reference?: { name: string; value: number };
  onPick?: (x: number) => void;
  height?: number;
}

const EDGE = { top: 14, right: 18, bottom: 28 };

/** Lines over time or size, with a crosshair that reads every series at once. Arrow keys move it. */
export default function LineChart({ title, note, help, series, xName, formatX, formatY, formatFull = formatY, formatXAxis = formatX, range, reference, onPick, height = 240 }: Props) {
  const { t } = useText();
  const [ref, width] = useWidth();
  const clip = useId();
  const [at, setAt] = useState<number | null>(null);
  const xs = useMemo(() => [...new Set(series.flatMap((s) => s.points.map((p) => p.x)))].sort((a, b) => a - b), [series]);
  const ys = series.flatMap((s) => s.points.flatMap((p) => [p.y, p.low, p.high])).filter((v): v is number => typeof v === 'number');
  // Axes without a line would look like a value of zero.
  const measured = ys.length > 0;
  if (reference) ys.push(reference.value);
  const ticks = range ? niceTicks(range[0], range[1]) : niceTicks(0, Math.max(...ys, 0) || 1);
  // Room for the longest label, whatever its unit is called in the active language.
  const PAD = { ...EDGE, left: Math.max(44, ...ticks.map((v) => formatY(v).length * 6.6 + 14)) };
  const x = linear(xs.length > 1 ? [xs[0]!, xs.at(-1)!] : [(xs[0] ?? 0) - 1, (xs[0] ?? 0) + 1], [PAD.left, width - PAD.right]);
  const y = linear([ticks[0]!, ticks.at(-1)!], [height - PAD.bottom, PAD.top]);
  const color = (s: LineSeries, i: number) => seriesColor(s.slot ?? i);
  const lookup = useMemo(() => series.map((s) => new Map(s.points.map((p) => [p.x, p]))), [series]);

  const move = (e: PointerEvent<SVGSVGElement>) => {
    const px = e.clientX - e.currentTarget.getBoundingClientRect().left;
    let best = 0;
    xs.forEach((v, i) => { if (Math.abs(x(v) - px) < Math.abs(x(xs[best]!) - px)) best = i; });
    setAt(xs.length ? best : null);
  };
  const key = (e: KeyboardEvent) => {
    const step = e.key === 'ArrowRight' ? 1 : e.key === 'ArrowLeft' ? -1 : 0;
    if (step !== 0) { e.preventDefault(); setAt((old) => Math.min(xs.length - 1, Math.max(0, (old ?? (step > 0 ? -1 : xs.length)) + step))); }
    else if (e.key === 'Enter' && at !== null) onPick?.(xs[at]!);
    else if (e.key === 'Escape') setAt(null);
  };
  const current = at === null ? undefined : xs[at];
  const readout = (v: number): TipRow[] => {
    const here = lookup.map((m) => m.get(v));
    const drawn = here.filter((p) => typeof p?.y === 'number');
    const only = drawn.length === 1 ? drawn[0] : undefined;
    const interval = (p: LinePoint) => (typeof p.low === 'number' && typeof p.high === 'number' ? `${formatFull(p.low)} - ${formatFull(p.high)}` : null);
    // Lines without a point here would fill the readout with dashes when each has its own times.
    const rows = series.flatMap((s, i) => {
      const p = here[i];
      if (!p || (typeof p.y !== 'number' && drawn.length > 0)) return [];
      const range = only ? null : interval(p);
      return [{ name: s.name, value: typeof p.y === 'number' ? `${formatFull(p.y)}${range ? ` (${range})` : ''}` : NO_VALUE, color: color(s, i) }];
    });
    const range = only ? interval(only) : null;
    return [...rows, ...(range ? [{ name: t('chart.interval'), value: range }] : []), ...(only?.details ?? [])];
  };

  return (
    <ChartFrame
      title={title}
      note={note}
      help={help}
      legend={series.map((s, i) => ({ name: s.name, color: color(s, i), shape: 'line' }))}
      table={{ head: [xName, ...series.map((s) => s.name)], rows: (measured ? xs : []).map((v) => [formatX(v), ...lookup.map((m) => { const p = m.get(v)?.y; return typeof p === 'number' ? formatY(p) : NO_VALUE; })]), values: xs.map((v) => [v, ...lookup.map((m) => m.get(v)?.y ?? null)]) }}
    >
      <div className="plot" ref={ref} dir="ltr">
        <svg width={width} height={height} role="img" aria-label={title} tabIndex={0} onPointerMove={move} onPointerLeave={() => setAt(null)} onBlur={() => setAt(null)} onKeyDown={key} onClick={() => { if (current !== undefined) onPick?.(current); }} style={{ cursor: onPick ? 'pointer' : undefined }}>
          <clipPath id={clip}><rect x={PAD.left - 6} y={PAD.top - 6} width={Math.max(0, width - PAD.left - PAD.right + 12)} height={height - PAD.top - PAD.bottom + 12} /></clipPath>
          {ticks.map((v) => <g key={v}><line className="grid" x1={PAD.left} x2={width - PAD.right} y1={y(v)} y2={y(v)} /><text className="axis" x={PAD.left - 8} y={y(v) + 4} textAnchor="end">{formatY(v)}</text></g>)}
          <line className="base" x1={PAD.left} x2={width - PAD.right} y1={height - PAD.bottom} y2={height - PAD.bottom} />
          {spacedTicks(xs, x, 80).map((v, i, all) => <text key={v} className="axis" x={x(v)} y={height - 9} textAnchor={all.length > 1 && i === 0 ? 'start' : all.length > 1 && i === all.length - 1 ? 'end' : 'middle'}>{formatXAxis(v)}</text>)}
          {reference && <g><line className="reference" x1={PAD.left} x2={width - PAD.right} y1={y(reference.value)} y2={y(reference.value)} /><text className="axis" x={width - PAD.right} y={y(reference.value) - 5} textAnchor="end">{`${reference.name} ${formatY(reference.value)}`}</text></g>}
          <g clipPath={`url(#${clip})`}>
            {series.map((s, i) => {
              const band = s.points.filter((p) => typeof p.low === 'number' && typeof p.high === 'number');
              const parts: LinePoint[][] = [[]];
              for (const p of s.points) { if (p.y === null) parts.push([]); else parts.at(-1)!.push(p); }
              return (
                <g key={s.name}>
                  {series.length <= 3 && band.length > 1 && <path className="band" style={{ fill: color(s, i) }} d={`M${band.map((p) => `${x(p.x)},${y(p.high!)}`).join('L')}L${[...band].reverse().map((p) => `${x(p.x)},${y(p.low!)}`).join('L')}Z`} />}
                  {parts.filter((p) => p.length > 0).map((part, k) => <path key={k} className="line" style={{ stroke: color(s, i) }} d={`M${part.map((p) => `${x(p.x)},${y(p.y!)}`).join('L')}`} />)}
                  {s.points.length <= 24 && s.points.map((p) => p.y !== null && <circle key={p.x} className="dot" style={{ fill: color(s, i) }} cx={x(p.x)} cy={y(p.y)} r={4} />)}
                </g>
              );
            })}
          </g>
          {current !== undefined && <line className="cross" x1={x(current)} x2={x(current)} y1={PAD.top} y2={height - PAD.bottom} />}
          {current !== undefined && series.map((s, i) => { const v = lookup[i]!.get(current)?.y; return typeof v === 'number' ? <circle key={s.name} className="dot" style={{ fill: color(s, i) }} cx={x(current)} cy={y(v)} r={5} /> : null; })}
        </svg>
        {current !== undefined && <ChartTip x={x(current)} width={width} title={formatX(current)} rows={readout(current)} />}
      </div>
    </ChartFrame>
  );
}
