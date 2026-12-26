import { Fragment } from 'react';
import ChartFrame from './ChartFrame.tsx';
import { seriesColor } from './scale.ts';
import Badge from '../components/Badge.tsx';
import { formatPercent, NO_VALUE } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';

export interface ScoreEntry { score: number | null; low: number | null; high: number | null }
export interface ScoreRow { key: string; name: string; entries: readonly (ScoreEntry | null)[]; confidence?: string | null; note?: string; onPick?: () => void }

const pct = (v: number) => `${Math.min(100, Math.max(0, v * 100))}%`;

/** Scores from 0 to 100% with their 95% intervals. One entry per run, so the same plot compares runs. */
export default function ScorePlot({ title, note, rows, series, slots }: { title: string; note?: string; rows: readonly ScoreRow[]; series?: readonly string[]; /** Color slots of the series, when another chart of the page shows the same ones. */ slots?: readonly number[] }) {
  const { t, label } = useText();
  const text = (e: ScoreEntry | null | undefined) => (e && e.score !== null ? `${formatPercent(e.score)} (${formatPercent(e.low, 0)} - ${formatPercent(e.high, 0)})` : NO_VALUE);
  const names = series ?? [t('chart.score')];
  const color = (i: number) => seriesColor(slots?.[i] ?? i);
  return (
    <ChartFrame title={title} note={note} legend={names.map((n, i) => ({ name: n, color: color(i) }))} table={{ head: [t('chart.name'), ...names], rows: rows.map((r) => [r.name, ...r.entries.map(text)]) }}>
      <div className="scores">
        <div className="score-axis" aria-hidden="true"><span /><span className="score-scale" dir="ltr">{[0, 0.25, 0.5, 0.75, 1].map((v) => <span key={v} style={{ left: pct(v) }}>{formatPercent(v, 0)}</span>)}</span><span /></div>
        {rows.map((r) => {
          const inner = (
            <>
              <span className="score-name">{r.name}</span>
              <span className="score-track" dir="ltr" style={{ height: 10 + r.entries.length * 14 }}>
                {[0, 0.25, 0.5, 0.75, 1].map((v) => <i key={v} style={{ left: pct(v) }} />)}
                {r.entries.map((e, i) => (e && e.score !== null ? (
                  <Fragment key={i}>
                    {e.low !== null && e.high !== null && <b style={{ left: pct(e.low), width: pct(e.high - e.low), top: 11 + i * 14, background: color(i) }} />}
                    <em style={{ left: pct(e.score), top: 7 + i * 14, background: color(i) }} />
                  </Fragment>
                ) : null))}
              </span>
              <span className="score-value num">{r.entries.map((e, i) => <span key={i}>{formatPercent(e?.score)}</span>)}</span>
              {r.confidence !== undefined && <span className="score-badge">{r.confidence ? <Badge status={r.confidence} group="confidence" /> : <span className="muted small">{r.note ?? label('confidence', 'none')}</span>}</span>}
            </>
          );
          const hint = r.entries.map((e, i) => `${names[i] ?? ''}: ${text(e)}`).join('\n');
          return r.onPick
            ? <button key={r.key} type="button" className="score-row" title={hint} onClick={r.onPick}>{inner}</button>
            : <div key={r.key} className="score-row" title={hint}>{inner}</div>;
        })}
      </div>
    </ChartFrame>
  );
}
