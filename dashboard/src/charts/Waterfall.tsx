import { useEffect, useMemo, useRef, useState, type KeyboardEvent } from 'react';
import Icon from '../components/Icon.tsx';
import { formatDuration, formatNumber } from '../i18n/formatters.ts';
import { hint, valueHelp } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { useTip } from './Tip.tsx';
import { useWidth } from '../hooks/useWidth.ts';
import { niceTicks, spacedTicks } from './scale.ts';

export interface Bar { id: string; kind: string; name: string; status?: string | null; start: number | null; duration: number | null; depth?: number }
export interface Range { from: number; to: number }

/** Colors by kind of work. A kind keeps its color whichever kinds are shown. */
export const KIND_COLOR: Readonly<Record<string, string>> = {
  phase: 'var(--chart-muted)', trial: 'var(--series-1)', turn: 'var(--series-1)', request: 'var(--series-2)', attempt: 'var(--series-3)', toolCall: 'var(--series-4)', command: 'var(--series-5)', check: 'var(--series-6)', judgeVote: 'var(--series-7)',
};
const ROW = 26;
const OVERSCAN = 10;

/** Zoom around the middle, inside the whole range. */
export function zoomRange(range: Range, whole: Range, factor: number): Range {
  const span = Math.min(whole.to - whole.from, Math.max((range.to - range.from) * factor, Math.min(1, whole.to - whole.from)));
  const middle = (range.from + range.to) / 2;
  const from = Math.max(whole.from, Math.min(whole.to - span, middle - span / 2));
  return { from, to: from + span };
}

export function panRange(range: Range, whole: Range, share: number): Range {
  const span = range.to - range.from;
  const from = Math.max(whole.from, Math.min(whole.to - span, range.from + span * share));
  return { from, to: from + span };
}

/** Bars on a shared clock with zoom. Only visible rows are drawn. */
export default function Waterfall({ title, bars, selected, onSelect, maxHeight = 460 }: { title: string; bars: readonly Bar[]; selected?: string | null; onSelect: (id: string) => void; maxHeight?: number }) {
  const { t, label } = useText();
  const { on, tip } = useTip();
  const placed = useMemo(() => bars.filter((b) => b.start !== null), [bars]);
  const whole = useMemo<Range>(() => {
    let from = Infinity;
    let to = -Infinity;
    for (const b of placed) { from = Math.min(from, b.start!); to = Math.max(to, b.start! + (b.duration ?? 0)); }
    return Number.isFinite(from) ? { from, to: Math.max(to, from + 1) } : { from: 0, to: 1 };
  }, [placed]);
  const [zoom, setZoom] = useState<Range | null>(null);
  const [top, setTop] = useState(0);
  const box = useRef<HTMLDivElement>(null);
  const range = zoom ?? whole;
  const span = range.to - range.from;
  const at = (ms: number) => ((ms - range.from) / span) * 100;
  const [axis, axisWidth] = useWidth(480);
  // The rows are narrower than the frame when it has a scroll bar. The axis has to be as wide as the rows.
  const [body, bodyWidth] = useWidth(0);
  // Labels such as "3 min, 20 sec" need room on a phone.
  const ticks = spacedTicks(niceTicks(0, span, 5).filter((v) => v <= span), (v) => (v / span) * axisWidth, 88);
  const kinds = [...new Set(bars.map((b) => b.kind))];
  const first = Math.max(0, Math.floor(top / ROW) - OVERSCAN);
  const last = Math.min(bars.length, Math.ceil((top + maxHeight) / ROW) + OVERSCAN);

  // A selection made elsewhere scrolls into view here.
  useEffect(() => {
    const index = bars.findIndex((b) => b.id === selected);
    const node = box.current;
    if (index < 0 || !node) return;
    const y = index * ROW;
    if (y < node.scrollTop || y + ROW > node.scrollTop + node.clientHeight) node.scrollTop = Math.max(0, y - node.clientHeight / 2);
  }, [selected, bars]);

  const key = (e: KeyboardEvent) => {
    const index = bars.findIndex((b) => b.id === selected);
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      e.preventDefault();
      const next = bars[Math.min(bars.length - 1, Math.max(0, index + (e.key === 'ArrowDown' ? 1 : -1)))];
      if (next) onSelect(next.id);
    } else if (e.key === '+' || e.key === '=') setZoom(zoomRange(range, whole, 0.5));
    else if (e.key === '-') setZoom(zoomRange(range, whole, 2));
    else if (e.key === 'ArrowRight') { e.preventDefault(); setZoom(panRange(range, whole, 0.25)); }
    else if (e.key === 'ArrowLeft') { e.preventDefault(); setZoom(panRange(range, whole, -0.25)); }
  };
  const tool = (icon: 'plus' | 'minus' | 'prev' | 'next', name: string, help: string, next: Range | null) => <button type="button" className="icon-btn icon-btn-sm" aria-label={name} {...hint(help, name)} onClick={() => setZoom(next)}><Icon name={icon} size={14} /></button>;
  // Some work is timed without a place on the clock, such as a check.
  const unplaced = (b: Bar) => (b.duration === null ? t('missing.notRecorded') : formatDuration(b.duration));
  const readout = (b: Bar) => ({
    title: b.name,
    rows: [
      { name: label('field', 'kind'), value: label('kind', b.kind), color: KIND_COLOR[b.kind] ?? 'var(--series-8)' },
      ...(b.start === null ? [] : [{ name: label('field', 'startOffsetMs'), value: formatDuration(b.start - whole.from) }]),
      { name: label('field', 'durationMs'), value: unplaced(b) },
      ...(b.status ? [{ name: label('field', 'status'), value: label('status', b.status) }] : []),
    ],
  });
  const chosen = bars.find((b) => b.id === selected);
  return (
    <figure className="chart waterfall">
      <figcaption className="chart-head">
        <h3 data-hint={t('hint.timeline')}>{title}</h3>
        {placed.length > 0 && <div className="row-tight ltr">
          {tool('prev', t('waterfall.earlier'), t('hint.timelineEarlier'), panRange(range, whole, -0.5))}
          {tool('next', t('waterfall.later'), t('hint.timelineLater'), panRange(range, whole, 0.5))}
          {tool('minus', t('waterfall.zoomOut'), t('hint.timelineOut'), zoomRange(range, whole, 2))}
          {tool('plus', t('waterfall.zoomIn'), t('hint.timelineIn'), zoomRange(range, whole, 0.5))}
          {chosen?.start != null && <button type="button" className="btn btn-ghost btn-small" data-hint={t('hint.timelineFit')} onClick={() => { const pad = Math.max(1, (chosen.duration ?? 0) * 0.1); setZoom({ from: Math.max(whole.from, chosen.start! - pad), to: Math.min(whole.to, chosen.start! + (chosen.duration ?? 0) + pad) }); }}>{t('waterfall.fit')}</button>}
          <button type="button" className="btn btn-ghost btn-small" data-hint={t('hint.timelineAll')} disabled={zoom === null} onClick={() => setZoom(null)}>{t('waterfall.all')}</button>
        </div>}
      </figcaption>
      <ul className="legend">{kinds.map((k) => <li key={k} {...hint(valueHelp('kind', k) || t('hint.legend'), label('kind', k))}><span className="key-box" style={{ background: KIND_COLOR[k] ?? 'var(--series-8)' }} aria-hidden="true" />{label('kind', k)}</li>)}</ul>
      {bars.length === 0 ? <p className="chart-none muted">{t('chart.noData')}</p> : (
        <>
          {placed.length > 0 && <div className="wf-row wf-axis" aria-hidden="true" style={bodyWidth > 0 ? { width: bodyWidth } : undefined}><span /><span ref={axis} className="wf-track" dir="ltr">{ticks.map((v, i) => <span key={v} className="wf-tick" style={{ left: `${(v / span) * 100}%`, transform: i === 0 ? 'none' : undefined }}>{formatDuration(range.from - whole.from + v)}</span>)}</span></div>}
          <div ref={box} className="wf-body" style={{ maxHeight }} tabIndex={0} role="listbox" aria-label={title} aria-activedescendant={selected ? `wf-${selected}` : undefined} onScroll={(e) => setTop(e.currentTarget.scrollTop)} onKeyDown={key}>
            <div ref={body} style={{ height: bars.length * ROW, position: 'relative' }}>
              {bars.slice(first, last).map((b, i) => {
                const text = `${label('kind', b.kind)}: ${b.name}, ${b.start === null ? unplaced(b) : `${formatDuration(b.start - whole.from)} + ${b.duration === null ? t('missing.notRecorded') : formatDuration(b.duration)}`}`;
                const visible = b.start !== null && b.start <= range.to && b.start + (b.duration ?? 0) >= range.from;
                const left = visible ? Math.max(0, at(b.start!)) : 0;
                const bad = b.status === 'failed' || b.status === 'error';
                return (
                  <div key={b.id} id={`wf-${b.id}`} role="option" aria-selected={b.id === selected} aria-label={text} {...on(readout(b))} className="wf-row wf-item" style={{ top: (first + i) * ROW, height: ROW }} onClick={() => onSelect(b.id)}>
                    <span className="wf-name" style={{ paddingInlineStart: (b.depth ?? 0) * 12 }}>{bad && <Icon name="alert" size={12} />}<span dir="auto">{b.name}</span></span>
                    {/* The name of the row says the same in words. */}
                    {/* The space keeps the name and a duration apart for programs that read the row as one text. */}
                    {' '}
                    <span className="wf-track" dir="ltr" aria-hidden="true">
                      {visible ? <span className={b.duration === null ? 'wf-bar wf-point' : 'wf-bar'} style={{ left: `min(${left}%, calc(100% - ${b.duration === null ? 9 : 3}px))`, width: `max(3px, ${Math.min(100, at(b.start! + (b.duration ?? 0))) - left}%)`, background: KIND_COLOR[b.kind] ?? 'var(--series-8)' }} /> : b.start === null ? <span className="muted small">{unplaced(b)}</span> : null}
                    </span>
                  </div>
                );
              })}
            </div>
          </div>
          {placed.length > 0 && <p className="muted small">{t('waterfall.range', { from: formatDuration(range.from - whole.from), to: formatDuration(range.to - whole.from), count: bars.length, value: formatNumber(bars.length) })}</p>}
        </>
      )}
      {tip}
    </figure>
  );
}
