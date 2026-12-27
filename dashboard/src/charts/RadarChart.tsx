import { useState } from 'react';
import ChartFrame, { ChartTip } from './ChartFrame.tsx';
import { meet, type Box } from './place.ts';
import { useWidth } from '../hooks/useWidth.ts';
import { formatNumber, NO_VALUE } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';

export interface RadarAxis { key: string; name: string }
/** `place` is the distance from the middle, 0 to 1, and `text` the value as it is shown. */
export interface RadarSeries { key: string; name: string; color: string; points: readonly ({ place: number; text: string; value: number } | null)[] }

/** Lines of a name that fit next to the wheel. */
function lines(name: string, most: number): string[] {
  const out: string[] = [];
  for (const word of name.split(/\s+/)) {
    const last = out.at(-1);
    if (last !== undefined && last.length + word.length < most) out[out.length - 1] = `${last} ${word}`;
    else out.push(word);
  }
  return out;
}

const LINE = 13;

/** Where the names around the wheel stand, or null when they would cover each other or leave the chart. */
export function namePlaces(names: readonly string[], cx: number, cy: number, radius: number, width: number): { x: number; y: number; anchor: 'start' | 'middle' | 'end'; text: string[] }[] | null {
  const boxes: Box[] = [];
  const places = names.map((name, i) => {
    const angle = (i / names.length) * 2 * Math.PI - Math.PI / 2, side = Math.cos(angle), text = lines(name, 14);
    const anchor: 'start' | 'middle' | 'end' = Math.abs(side) < (names.length > 12 ? 0.05 : 0.2) ? 'middle' : side > 0 ? 'start' : 'end';
    const x = cx + side * (radius + 12), y = cy + Math.sin(angle) * (radius + 16) + 4 - ((text.length - 1) * LINE * (1 - Math.sin(angle))) / 2;
    const w = Math.max(...text.map((l) => l.length)) * 6;
    boxes.push({ x: anchor === 'start' ? x : anchor === 'end' ? x - w : x - w / 2, y: y - 9, w, h: text.length * LINE - 4 });
    return { x, y, anchor, text };
  });
  const crowded = boxes.some((a, i) => a.x < 0 || a.x + a.w > width || boxes.slice(i + 1).some((b) => meet(a, b)));
  return crowded ? null : places;
}

/** The shape of a few models over the same axes. The rim is always the better end. */
export default function RadarChart({ title, note, help, axes, series }: { title: string; note?: string; help?: string; axes: readonly RadarAxis[]; series: readonly RadarSeries[] }) {
  const { t } = useText();
  const [ref, width] = useWidth(420);
  const [at, setAt] = useState<number | null>(null);
  const height = Math.min(520, Math.max(300, width * 0.6));
  const cx = width / 2, cy = height / 2, radius = Math.max(40, Math.min(width / 2 - 92, height / 2 - 38));
  // Without room for the names, the axes have numbers and a list below says what they mean.
  const named = namePlaces(axes.map((a) => a.name), cx, cy, radius, width);
  const places = named ?? namePlaces(axes.map((_, i) => formatNumber(i + 1)), cx, cy, radius, width) ?? [];
  const angle = (i: number) => (i / axes.length) * 2 * Math.PI - Math.PI / 2;
  const point = (i: number, r: number): readonly [number, number] => [cx + Math.cos(angle(i)) * r * radius, cy + Math.sin(angle(i)) * r * radius];
  const ring = (r: number) => axes.map((_, i) => point(i, r).join(',')).join(' ');
  const readout = (i: number) => ({ title: axes[i]!.name, rows: series.map((s) => ({ name: s.name, value: s.points[i]?.text ?? NO_VALUE, color: s.color })) });
  const drawn = axes.length > 2 && series.some((s) => s.points.some((p) => p !== null));
  return (
    <ChartFrame title={title} note={note} help={help} legend={series.map((s) => ({ name: s.name, color: s.color, shape: 'line' }))}
      table={{ head: [t('chart.name'), ...series.map((s) => s.name)], rows: drawn ? axes.map((a, i) => [a.name, ...series.map((s) => s.points[i]?.text ?? NO_VALUE)]) : [], values: axes.map((a, i) => [a.name, ...series.map((s) => s.points[i]?.value ?? null)]) }}>
      <div className="plot" ref={ref} dir="ltr">
        <svg width={width} height={height} role="group" aria-label={title}>
          {[0.25, 0.5, 0.75, 1].map((r) => <polygon key={r} className="grid" fill="none" points={ring(r)} />)}
          {axes.map((a, i) => { const [x, y] = point(i, 1); return <line key={a.key} className="grid" x1={cx} y1={cy} x2={x} y2={y} />; })}
          {series.map((s) => {
            const known = s.points.flatMap((p, i) => (p ? [point(i, Math.max(0, Math.min(1, p.place)))] : []));
            const text = known.map((p) => p.join(',')).join(' ');
            // A shape with a gap would claim a value where there is none.
            return <g key={s.key}>{known.length === axes.length && <><polygon points={text} style={{ fill: s.color }} className="band" /><polygon points={text} style={{ stroke: s.color }} className="line" /></>}{known.map(([x, y], i) => <circle key={i} className="dot" cx={x} cy={y} r={4.5} style={{ fill: s.color }} />)}</g>;
          })}
          {places.map((p, i) => <text key={axes[i]!.key} className="axis" x={p.x} y={p.y} textAnchor={p.anchor}>{p.text.map((l, k) => <tspan key={k} x={p.x} dy={k === 0 ? 0 : LINE}>{l}</tspan>)}</text>)}
          {axes.map((a, i) => {
            const half = Math.PI / axes.length, reach = radius + 30, p = (d: number) => `${cx + Math.cos(angle(i) + d) * reach},${cy + Math.sin(angle(i) + d) * reach}`;
            const { title: name, rows } = readout(i);
            return <path key={a.key} className="wedge" d={`M${cx},${cy}L${p(-half)}L${p(0)}L${p(half)}Z`} role="img" tabIndex={0} aria-label={`${name}: ${rows.map((r) => `${r.name} ${r.value}`).join(', ')}`} onPointerEnter={() => setAt(i)} onPointerLeave={() => setAt(null)} onFocus={() => setAt(i)} onBlur={() => setAt(null)} onKeyDown={(e) => { if (e.key === 'Escape') setAt(null); }} />;
          })}
        </svg>
        {at !== null && axes[at] && <ChartTip x={point(at, 1)[0]} width={width} {...readout(at)} />}
      </div>
      {!named && <ol className="axis-names muted small">{axes.map((a) => <li key={a.key}>{a.name}</li>)}</ol>}
    </ChartFrame>
  );
}
