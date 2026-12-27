import { useState } from 'react';
import ChartFrame, { ChartTip, type LegendItem } from './ChartFrame.tsx';
import { linear, niceTicks, sampleEvenly } from './scale.ts';
import { useWidth } from '../hooks/useWidth.ts';
import { NO_VALUE } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';

export interface ColumnPart { name: string; color: string }
/** A value of null is not known. It is shown as such and not as zero. */
export interface ColumnDatum { key: string; label: string; axis: string; values: readonly (number | null)[]; extra?: readonly { name: string; value: string }[] }

interface Props {
  title: string;
  note?: string;
  /** What the chart shows, on its title. Without it, `note` stands there. */
  help?: string;
  parts: readonly ColumnPart[];
  data: readonly ColumnDatum[];
  xName: string;
  format: (value: number) => string;
  /** Longer form of a value for the readout. */
  formatFull?: (value: number) => string;
  onPick?: (datum: ColumnDatum) => void;
  height?: number;
  tools?: React.ReactNode;
}

const PAD = { top: 12, right: 10, bottom: 28, left: 52 };

/** A column with a rounded top and a square base. */
function column(x: number, y: number, w: number, h: number, round: boolean): string {
  const r = round ? Math.min(4, w / 2, h) : 0;
  return `M${x},${y + h}V${y + r}Q${x},${y} ${x + r},${y}H${x + w - r}Q${x + w},${y} ${x + w},${y + r}V${y + h}Z`;
}

/** Stacked columns: activity over time and distributions. */
export default function ColumnChart({ title, note, help, parts, data, xName, format, formatFull = format, onPick, height = 220, tools }: Props) {
  const { t } = useText();
  const [ref, width] = useWidth();
  const [at, setAt] = useState<number | null>(null);
  const totals = data.map((d) => d.values.reduce<number>((a, b) => a + (b ?? 0), 0));
  const show = (v: number | null) => (v === null ? NO_VALUE : format(v));
  // Counts have no half steps.
  const whole = data.every((d) => d.values.every((v) => v === null || Number.isInteger(v)));
  const ticks = niceTicks(0, Math.max(...totals, 0) || 1).filter((v) => !whole || Number.isInteger(v));
  if (whole && ticks.length < 2) ticks.push(1);
  const slot = (width - PAD.left - PAD.right) / Math.max(1, data.length);
  const bar = Math.max(1.5, Math.min(24, slot - 2));
  const y = linear([0, ticks.at(-1)!], [height - PAD.bottom, PAD.top]);
  const labelled = new Set(sampleEvenly(data.map((d) => d.key), Math.max(2, Math.floor((width - PAD.left) / 92))));
  const full = (v: number | null) => (v === null ? NO_VALUE : formatFull(v));
  const readout = (d: ColumnDatum) => [
    ...d.values.map((v, k) => ({ name: parts[k]!.name, value: full(v), color: parts[k]!.color })),
    // A total with a part that is not known would be too small.
    ...(d.values.length > 1 && d.values.every((v) => v !== null) ? [{ name: t('chart.total'), value: full(d.values.reduce<number>((a, b) => a + (b ?? 0), 0)) }] : []),
    ...(d.extra ?? []),
  ];
  const legend: LegendItem[] = parts.map((p) => ({ ...p, shape: 'box' }));
  const current = at === null ? undefined : data[at];
  return (
    <ChartFrame title={title} note={note} help={help} legend={legend} tools={tools} table={{ head: [xName, ...parts.map((p) => p.name)], rows: totals.some((n) => n > 0) ? data.map((d) => [d.label, ...d.values.map(show)]) : [], values: data.map((d, i) => [i, ...d.values]) }}>
      <div className="plot" ref={ref} dir="ltr">
        <svg width={width} height={height} role="group" aria-label={title}>
          {ticks.map((v) => <g key={v}><line className={v === 0 ? 'base' : 'grid'} x1={PAD.left} x2={width - PAD.right} y1={y(v)} y2={y(v)} /><text className="axis" x={PAD.left - 8} y={y(v) + 4} textAnchor="end">{format(v)}</text></g>)}
          {data.map((d, i) => {
            const left = PAD.left + i * slot + (slot - bar) / 2;
            let base = y(0);
            const topPart = d.values.reduce<number>((last, v, k) => ((v ?? 0) > 0 ? k : last), -1);
            const names = d.values.map((v, k) => `${parts[k]!.name} ${show(v)}`).join(', ');
            return (
              <g key={d.key} className="column" tabIndex={totals[i]! > 0 ? 0 : -1} role={onPick ? 'button' : 'img'} aria-label={`${d.label}: ${names}`} style={{ cursor: onPick ? 'pointer' : undefined }}
                onPointerEnter={() => setAt(i)} onPointerLeave={() => setAt(null)} onFocus={() => setAt(i)} onBlur={() => setAt(null)} onClick={() => onPick?.(d)} onKeyDown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); onPick?.(d); } }}>
                <rect x={PAD.left + i * slot} y={PAD.top} width={slot} height={height - PAD.top - PAD.bottom} fill="transparent" />
                {d.values.map((v, k) => {
                  if (v === null || v <= 0) return null;
                  const h = Math.max(1, y(0) - y(v));
                  const gap = k !== topPart && h > 4 ? 2 : 0;
                  base -= h;
                  return <path key={k} d={column(left, base + gap, bar, h - gap, k === topPart && bar > 6)} style={{ fill: parts[k]!.color }} />;
                })}
              </g>
            );
          })}
          {data.map((d, i) => labelled.has(d.key) && <text key={d.key} className="axis" x={i === 0 ? PAD.left : i === data.length - 1 ? width - PAD.right : PAD.left + (i + 0.5) * slot} y={height - 9} textAnchor={data.length < 3 ? 'middle' : i === 0 ? 'start' : i === data.length - 1 ? 'end' : 'middle'}>{d.axis}</text>)}
        </svg>
        {current && at !== null && <ChartTip x={PAD.left + (at + 0.5) * slot} width={width} title={current.label} rows={readout(current)} />}
      </div>
    </ChartFrame>
  );
}
