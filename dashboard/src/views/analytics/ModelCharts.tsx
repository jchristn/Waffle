import { useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { aloneInFront, entryKey, entryName, leaders } from './leaderboard.ts';
import { exactly, facts, MEASURES, measure, measureHelp, ofBest, partRows, ranked, type Measure, type PartRow } from './measures.ts';
import type { LeaderboardEntry, ModelProfile, ModelProfilePart, ValueSpread } from '../../api/types.ts';
import BarList from '../../charts/BarList.tsx';
import BoxPlot from '../../charts/BoxPlot.tsx';
import HeatGrid from '../../charts/HeatGrid.tsx';
import RadarChart, { type RadarSeries } from '../../charts/RadarChart.tsx';
import { seriesColor } from '../../charts/scale.ts';
import ScatterPlot from '../../charts/ScatterPlot.tsx';
import ScorePlot from '../../charts/ScorePlot.tsx';
import StackBars from '../../charts/StackBars.tsx';
import LocalTable from '../../components/LocalTable.tsx';
import { Notice } from '../../components/States.tsx';
import Tile from '../../components/Tile.tsx';
import { formatCompact, formatCompactCount, formatCount, formatDuration, formatList, formatNumber, formatPercent, NO_VALUE } from '../../i18n/formatters.ts';
import { hint, valueHelp } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';

/** Models of a chart, and rows of a grid. The tables behind the charts have the same ones. */
const MODELS = 25, TESTS = 15;
/** More shapes than this on one wheel hide each other. */
const SIDE_BY_SIDE = 4;

interface Props { profiles: readonly ModelProfile[] }

/** Opens the run that the numbers of a model come from. */
function useOpen(): (p: ModelProfile) => (() => void) | undefined {
  const navigate = useNavigate();
  return (p) => (p.runIds[0] ? () => void navigate(`/runs/${p.runIds[0]}`) : undefined);
}

/** One measurement of every model, the best first. Nothing when no model has it. */
export function MeasureBars({ profiles, of, note }: Props & { of: string; note?: string }) {
  const { t, label } = useText();
  const open = useOpen();
  const m = measure(of), rows = ranked(profiles, m);
  if (rows.length === 0) return null;
  return <BarList title={m.text(t)} help={measureHelp(m, t)} note={note ?? t(m.more ? 'charts.moreFirst' : 'charts.lessFirst')} nameHead={label('field', 'model')} valueHead={m.text(t)} format={m.format} formatFull={(v) => exactly(m, v)} max={m.limit === 1 && m.more ? 1 : undefined}
    rows={rows.slice(0, MODELS).map(({ profile: p, value }) => ({ key: entryKey(p), name: entryName(p), value, details: facts(p, t, [of]), onPick: open(p) }))} />;
}

function SpreadPlot({ profiles, title, help, note, of, format, more, time }: Props & { title: string; help: string; note?: string; of: (p: ModelProfile) => ValueSpread | null; format: (v: number) => string; more: boolean; time?: boolean }) {
  const { t, label } = useText();
  const open = useOpen();
  const rows = profiles.flatMap((p) => { const spread = of(p); return spread ? [{ p, spread }] : []; }).sort((a, b) => (more ? b.spread.median - a.spread.median : a.spread.median - b.spread.median));
  if (rows.length === 0) return null;
  return <BoxPlot title={title} help={help} note={`${note ? `${note} ` : ''}${t('charts.boxNote')}`} nameHead={label('field', 'model')} format={format} time={time} rows={rows.slice(0, MODELS).map(({ p, spread }) => ({ key: entryKey(p), name: entryName(p), spread, details: facts(p, t).slice(0, 1), onPick: open(p) }))} />;
}

/** The best in a few disciplines. For the score that is one model only when the data can tell it from all others. */
export function BestTiles({ profiles }: Props) {
  const { t } = useText();
  const tiles = ['score', 'speed', 'answer', 'tokensPerSolved', 'costPerSolved'].flatMap((k) => { const m = measure(k), first = ranked(profiles, m)[0]; return first ? [{ k, m, first }] : []; });
  const front = leaders(profiles);
  const shared = front.length > 1 && !front.some(aloneInFront);
  return <div className="tiles">{tiles.map(({ k, m, first }) => (k === 'score' && shared
    ? <Tile key={k} label={t('charts.best.score')} hint={`${t('hint.bestShared', { names: formatList(front.map(entryName)) })}\n${measureHelp(m, t)}`} value={t('charts.best.shared')} note={t('charts.best.sharedNote')} />
    : <Tile key={k} label={t(`charts.best.${k}`)} hint={`${t('hint.best', { name: entryName(first.profile), value: exactly(m, first.value) })}\n${measureHelp(m, t)}`} value={entryName(first.profile)} note={m.format(first.value)} to={first.profile.runIds[0] ? `/runs/${first.profile.runIds[0]}` : undefined} />))}</div>;
}

/** Two measurements against each other. */
export function Weigh({ profiles, x, y, title, height }: Props & { x: Measure; y: Measure; title?: string; height?: number }) {
  const { t, label } = useText();
  const open = useOpen();
  const points = profiles.flatMap((p) => { const a = x.value(p), b = y.value(p); return a === null || b === null ? [] : [{ key: entryKey(p), name: entryName(p), x: a, y: b, details: facts(p, t, [x.key, y.key]), onPick: open(p) }]; });
  const axis = (m: Measure) => ({ name: m.text(t), format: (v: number) => exactly(m, v), tick: m.axis ?? m.format, time: m.time, more: m.more, limit: m.limit });
  return <ScatterPlot title={title ?? t('charts.against', { x: x.text(t), y: y.text(t) })} help={`${t('hint.scatter', { x: x.text(t), y: y.text(t) })}\n${x.text(t)}: ${measureHelp(x, t)}\n${y.text(t)}: ${measureHelp(y, t)}`} note={t('charts.frontierNote')} points={points} x={axis(x)} y={axis(y)} nameHead={label('field', 'model')} frontierName={t('charts.frontier')} height={height} />;
}

/** Scores of the parts of the tests: rows are the parts, columns the models. */
function PartGrid({ profiles, rows, title, help, note, by }: Props & { rows: readonly PartRow[]; title: string; help: string; note: string; by: 'subDimension' | 'template' }) {
  const { t, label } = useText();
  if (rows.length === 0) return null;
  const cell = (p: ModelProfile, r: PartRow): { part: ModelProfilePart; run: string | undefined } | null => { const part = p[by === 'template' ? 'tests' : 'subDimensions'].find((x) => x.id === r.id); return part ? { part, run: p.runIds.length === 1 ? p.runIds[0] : undefined } : null; };
  return <HeatGrid title={title} help={help} note={note} rowHead={label('field', by)} format={(v) => formatPercent(v, 0)} columns={profiles.map((p) => ({ key: entryKey(p), name: entryName(p) }))} rows={rows.map((r) => ({
    key: r.id, name: r.id,
    cells: profiles.map((p) => {
      const found = cell(p, r);
      if (!found || found.part.score === null) return null;
      const { part, run } = found;
      return { value: part.score!, shade: part.score!, to: run && `/runs/${run}/cases?${by}=${encodeURIComponent(r.id)}`, tip: { title: `${entryName(p)}, ${r.id}`, rows: [
        { name: label('field', 'score'), value: formatPercent(part.score) }, { name: label('field', 'dimension'), value: label('dimension', r.dimension) }, { name: label('field', 'trials'), value: formatNumber(part.trials) }, { name: label('field', 'solved'), value: formatNumber(part.solved) },
        ...(part.medianAnswerMs === null ? [] : [{ name: t('measure.answer'), value: formatDuration(part.medianAnswerMs) }]), ...(part.meanOutputTokens === null ? [] : [{ name: label('field', 'meanOutputTokens'), value: formatCount(part.meanOutputTokens, 'tokens') }]),
      ] } };
    }),
  }))} />;
}

/** A measurement in each dimension, shaded by its size. */
function DimensionGrid({ profiles, title, help, of, format, formatFull = format }: Props & { title: string; help: string; of: (d: ModelProfilePart) => number | null; format: (v: number) => string; /** Longer form of the value for the readout. */ formatFull?: (v: number) => string }) {
  const { t, label } = useText();
  const ids = [...new Set(profiles.flatMap((p) => p.dimensions.map((d) => d.id)))].sort();
  const top = Math.max(...profiles.flatMap((p) => p.dimensions.map((d) => of(d) ?? 0)), 0);
  if (top <= 0) return null;
  return <HeatGrid title={title} help={help} note={t('charts.shadeNote')} rowHead={label('field', 'model')} format={format} columns={ids.map((id) => ({ key: id, name: label('dimension', id), help: valueHelp('dimension', id) || undefined }))} rows={profiles.map((p) => ({
    key: entryKey(p), name: entryName(p),
    cells: ids.map((id) => { const d = p.dimensions.find((x) => x.id === id), v = d ? of(d) : null; return d && v !== null ? { value: v, shade: v / top, tip: { title: `${entryName(p)}, ${label('dimension', id)}`, rows: [{ name: title, value: formatFull(v) }, { name: label('field', 'score'), value: formatPercent(d.score) }, { name: label('field', 'trials'), value: formatNumber(d.trials) }] } } : null; }),
  }))} />;
}

export function QualityCharts({ profiles, entries }: Props & { entries: readonly LeaderboardEntry[] }) {
  const { t, label } = useText();
  const open = useOpen(), navigate = useNavigate();
  const dimensions = [...new Set(entries.flatMap((e) => e.dimensions.filter((d) => d.ranked).map((d) => d.dimension)))].sort();
  const shown = profiles.slice(0, MODELS);
  const tests = partRows(shown, 'tests'), parts = partRows(shown, 'subDimensions');
  const apart = tests.filter((r) => r.gap > 0).sort((a, b) => b.gap - a.gap || a.mean - b.mean).slice(0, TESTS);
  return (
    <>
      <StackBars title={t('charts.outcomes')} help={t('hint.outcomes')} note={t('charts.outcomesNote')} share nameHead={label('field', 'model')} format={(v) => formatNumber(v)} endText={(r) => formatPercent(r.values[0]! / Math.max(1, r.values.reduce((a, b) => a + b, 0)))}
        parts={[{ name: t('outcome.solved'), color: 'var(--status-good)' }, { name: t('outcome.partial'), color: 'var(--status-warning)' }, { name: t('outcome.failed'), color: 'var(--status-critical)' }, { name: t('outcome.error'), color: 'var(--chart-muted)' }]}
        rows={ranked(shown, measure('solved')).map(({ profile: p }) => ({ key: entryKey(p), name: entryName(p), values: [p.solved, p.partial, p.failed, p.errors], details: facts(p, t).slice(0, 1), onPick: open(p) }))} />
      <div className="charts">
        {dimensions.map((id) => <ScorePlot key={id} title={label('dimension', id)} help={t('hint.dimensionScores', { help: valueHelp('dimension', id) }).trim()} rows={entries.flatMap((e) => { const d = e.dimensions.find((x) => x.dimension === id && x.ranked); return d ? [{ e, d }] : []; }).sort((a, b) => b.d.score - a.d.score).slice(0, MODELS).map(({ e, d }) => ({ key: entryKey(e), name: entryName(e), entries: [d], details: [{ name: label('field', 'cases'), value: formatNumber(d.cases) }], onPick: () => void navigate(`/runs/${d.runId}/cases?dimension=${encodeURIComponent(id)}`) }))} />)}
      </div>
      <PartGrid profiles={shown} rows={parts} by="subDimension" title={t('charts.behaviors')} help={t('hint.behaviors')} note={t('leaderboard.tableNote')} />
      <PartGrid profiles={shown} rows={apart} by="template" title={t('charts.apart')} help={t('hint.apart')} note={t('charts.apartNote')} />
      {tests.length > 0 && <BarList title={t('charts.hardest')} help={t('hint.hardest')} note={t('charts.hardestNote')} nameHead={label('field', 'template')} valueHead={t('charts.meanScore')} max={1} format={(v) => formatPercent(v)} rows={[...tests].sort((a, b) => a.mean - b.mean).slice(0, TESTS).map((r) => ({ key: r.id, name: r.id, value: r.mean, details: [{ name: label('field', 'dimension'), value: label('dimension', r.dimension) }, { name: t('charts.gap'), value: formatPercent(r.gap) }] }))} />}
      <div className="charts">
        <MeasureBars profiles={profiles} of="checks" />
        <MeasureBars profiles={profiles} of="steady" note={t('charts.steadyNote')} />
      </div>
    </>
  );
}

/** Says that speeds and times come from different computers. Stands wherever they are compared. Nothing when one computer served all, or when no time is known. */
export function HostsNotice({ profiles }: Props) {
  const { t } = useText();
  const timed = profiles.filter((p) => p.tokensPerSecond !== null || p.answerMs !== null), hosts = [...new Set(timed.flatMap((p) => p.endpointHosts))].sort();
  return timed.length > 1 && hosts.length > 1 ? <Notice>{t('charts.hosts', { names: formatList(hosts) })}</Notice> : null;
}

export function SpeedCharts({ profiles }: Props) {
  const { t, label } = useText();
  if (ranked(profiles, measure('speed')).length + ranked(profiles, measure('answer')).length === 0) return <Notice>{t('charts.noTimes')}</Notice>;
  const some = (key: string) => profiles.some((p) => (measure(key).value(p) ?? 0) > 0);
  return (
    <>
      <HostsNotice profiles={profiles} />
      <div className="charts">
        <MeasureBars profiles={profiles} of="speed" note={t('charts.speedNote')} />
        <SpreadPlot profiles={profiles} title={label('field', 'answerTokensPerSecond')} help={t('hint.spreadAnswerTokensPerSecond')} of={(p) => p.answerTokensPerSecond} format={(v) => formatNumber(v, 1)} more />
        <SpreadPlot profiles={profiles} title={label('field', 'answerMs')} help={t('hint.spreadAnswerMs')} of={(p) => p.answerMs} format={(v) => formatDuration(v)} more={false} time />
        <SpreadPlot profiles={profiles} title={t('charts.firstPerTrial')} help={t('hint.spreadFirstOutputMs')} of={(p) => p.firstOutputMs} format={(v) => formatDuration(v)} more={false} time />
        <MeasureBars profiles={profiles} of="slow" note={t('analytics.p95Note')} />
        <MeasureBars profiles={profiles} of="timePerSolved" note={t('charts.timePerSolvedNote')} />
        {some('errors') && <MeasureBars profiles={profiles} of="errors" />}
        {some('retries') && <MeasureBars profiles={profiles} of="retries" />}
      </div>
      <DimensionGrid profiles={profiles.slice(0, MODELS)} title={t('charts.timeByDimension')} help={t('hint.timeByDimension')} of={(d) => d.medianAnswerMs} format={(v) => formatDuration(v)} />
    </>
  );
}

export function UseCharts({ profiles }: Props) {
  const { t, label } = useText();
  const open = useOpen();
  const priced = profiles.some((p) => p.costUsd !== null), reasoning = profiles.some((p) => p.reasoningTokens !== null);
  const used = profiles.filter((p) => p.inputTokens + p.outputTokens > 0).sort((a, b) => a.inputTokens + a.outputTokens - b.inputTokens - b.outputTokens).slice(0, MODELS);
  if (used.length === 0) return <Notice>{t('charts.noTokens')}</Notice>;
  const parts = [{ name: label('field', 'inputTokens'), color: seriesColor(0) }, { name: label('field', reasoning ? 'reasoningTokens' : 'outputTokens'), color: seriesColor(1) }, ...(reasoning ? [{ name: t('charts.otherOutput'), color: seriesColor(2) }] : [])];
  return (
    <>
      <div className="charts">
        <SpreadPlot profiles={profiles} title={label('field', 'answerTokens')} help={t('hint.spreadAnswerTokens')} of={(p) => p.answerTokens} format={(v) => formatCompact(v)} more={false} />
        <MeasureBars profiles={profiles} of="tokensPerSolved" note={t('charts.tokensPerSolvedNote')} />
        <StackBars title={t('charts.split')} help={t('hint.split')} note={t('charts.splitNote')} parts={parts} nameHead={label('field', 'model')} format={(v) => formatCompactCount(v, 'tokens')}
          rows={used.map((p) => { const thought = Math.min(p.reasoningTokens ?? 0, p.outputTokens); return { key: entryKey(p), name: entryName(p), values: reasoning ? [p.inputTokens, thought, p.outputTokens - thought] : [p.inputTokens, p.outputTokens], details: facts(p, t).slice(0, 1), onPick: open(p) }; })} />
        <MeasureBars profiles={profiles} of="costPerSolved" />
        <MeasureBars profiles={profiles} of="cost" />
      </div>
      {!priced && <Notice>{t('charts.noPrices')}</Notice>}
      <DimensionGrid profiles={profiles.slice(0, MODELS)} title={t('charts.tokensByDimension')} help={t('hint.tokensByDimension')} of={(d) => d.meanOutputTokens} format={(v) => formatCompact(v)} formatFull={(v) => formatCount(v, 'tokens')} />
    </>
  );
}

const PAIRS: readonly (readonly [string, string])[] = [['speed', 'score'], ['answer', 'score'], ['tokensPerSolved', 'score'], ['costPerSolved', 'score'], ['speed', 'tokens']];

export function WeighCharts({ profiles, value, set }: Props & { value: (name: string) => string; set: (name: string, value: string) => void }) {
  const { t } = useText();
  const known = MEASURES.filter((m) => ranked(profiles, m).length > 0);
  const pick = (name: string, other: string) => known.find((m) => m.key === value(name)) ?? known.find((m) => m.key === other) ?? known[0];
  const x = pick('x', 'speed'), y = pick('y', 'score');
  if (!x || !y) return <Notice>{t('chart.noData')}</Notice>;
  const choice = (name: 'x' | 'y', m: Measure) => <label className="filter" {...hint(`${t(name === 'x' ? 'hint.axisX' : 'hint.axisY')}\n${m.text(t)}: ${measureHelp(m, t)}`, t(`charts.${name}`))}><span>{t(`charts.${name}`)}</span><select value={m.key} onChange={(e) => set(name, e.target.value)}>{known.map((k) => <option key={k.key} value={k.key}>{k.text(t)}</option>)}</select></label>;
  const others = PAIRS.filter(([a, b]) => known.some((m) => m.key === a) && known.some((m) => m.key === b) && !(a === x.key && b === y.key));
  return (
    <>
      <HostsNotice profiles={profiles} />
      <div className="row filter-row">{choice('x', x)}{choice('y', y)}</div>
      <Weigh profiles={profiles} x={x} y={y} height={460} />
      {others.length > 0 && <div className="charts">{others.map(([a, b]) => <Weigh key={`${a} ${b}`} profiles={profiles} x={measure(a)} y={measure(b)} height={400} />)}</div>}
    </>
  );
}

/** Slots of the chosen models. One that stays keeps its color when another leaves. */
function useSlots(first: readonly string[]): { slots: readonly (string | null)[]; toggle: (key: string) => void } {
  const start = useRef(first);
  const [slots, setSlots] = useState<readonly (string | null)[]>(() => Array.from({ length: SIDE_BY_SIDE }, (_, i) => start.current[i] ?? null));
  return { slots, toggle: (key) => setSlots((old) => { if (old.includes(key)) return old.map((k) => (k === key ? null : k)); const free = old.indexOf(null); return free < 0 ? old : old.map((k, i) => (i === free ? key : k)); }) };
}

export function SideBySide({ profiles, entries }: Props & { entries: readonly LeaderboardEntry[] }) {
  const { t, label } = useText();
  const { slots, toggle } = useSlots(profiles.slice(0, 3).map(entryKey));
  const chosen = slots.flatMap((key, slot) => { const p = profiles.find((x) => entryKey(x) === key); return p ? [{ p, slot, e: entries.find((x) => entryKey(x) === key) }] : []; });
  const full = chosen.length >= SIDE_BY_SIDE;
  const ids = [...new Set(entries.flatMap((e) => e.dimensions.filter((d) => d.ranked).map((d) => d.dimension)))].sort();
  const known = MEASURES.filter((m) => chosen.some(({ p }) => m.value(p) !== null));
  const traits = ['score', 'solved', 'speed', 'answer', 'first', 'tokens', 'costPerSolved', 'steady'].map(measure).filter((m) => chosen.length > 0 && chosen.every(({ p }) => m.value(p) !== null));
  const shape = (points: (x: (typeof chosen)[number]) => RadarSeries['points']) => chosen.map((x) => ({ key: entryKey(x.p), name: entryName(x.p), color: seriesColor(x.slot), points: points(x) }));
  const score = (x: (typeof chosen)[number], id: string) => x.e?.dimensions.find((d) => d.dimension === id && d.ranked) ?? null;
  return (
    <>
      <section className="panel stack-sm">
        <h2 {...hint(t('hint.chooseModels'), t('charts.choose'))}>{t('charts.choose')}</h2>
        <p className="muted small">{t('charts.chooseNote', { count: SIDE_BY_SIDE })}</p>
        <div className="model-picks" role="group" aria-label={t('charts.choose')}>{profiles.map((p) => { const key = entryKey(p), slot = slots.indexOf(key); return <button key={key} type="button" className="pick" {...hint(t(slot < 0 && full ? 'hint.chooseFull' : 'hint.chooseModel'), entryName(p))} aria-pressed={slot >= 0} disabled={slot < 0 && full} onClick={() => toggle(key)}>{slot >= 0 && <span className="key-box" style={{ background: seriesColor(slot) }} aria-hidden="true" />}{entryName(p)}</button>; })}</div>
      </section>
      {chosen.length === 0 ? <Notice>{t('charts.chooseFirst')}</Notice> : (
        <>
          <HostsNotice profiles={chosen.map((x) => x.p)} />
          <div className="charts">
            {ids.length > 2 && <RadarChart title={t('leaderboard.table')} help={t('hint.sideDimensions')} axes={ids.map((id) => ({ key: id, name: label('dimension', id) }))} series={shape((x) => ids.map((id) => { const d = score(x, id); return d && { place: d.score, value: d.score, text: formatPercent(d.score) }; }))} />}
            {traits.length > 2 && <RadarChart title={t('charts.traits')} help={t('hint.traits')} note={t('charts.traitsNote')} axes={traits.map((m) => ({ key: m.key, name: m.text(t) }))} series={shape(({ p }) => traits.map((m) => { const v = m.value(p); return v === null ? null : { place: ofBest(m, v, profiles), value: v, text: m.format(v) }; }))} />}
          </div>
          {ids.length > 0 && <ScorePlot title={t('charts.withIntervals')} help={t('hint.sideIntervals')} series={chosen.map(({ p }) => entryName(p))} slots={chosen.map((x) => x.slot)} rows={ids.map((id) => ({ key: id, name: label('dimension', id), entries: chosen.map((x) => score(x, id)) }))} />}
          <section className="table-card" aria-label={t('charts.numbers')}>
            <div className="table-title"><h2 {...hint(t('hint.sideNumbers'), t('charts.numbers'))}>{t('charts.numbers')}</h2></div>
            <p className="muted small">{t('charts.numbersNote')}</p>
            <LocalTable label={t('charts.numbers')} rows={known} rowId={(m) => m.key} columns={[
              { key: 'name', label: t('charts.measure'), help: t('hint.sideMeasure'), hint: (m: Measure) => measureHelp(m, t), pinned: true, render: (m: Measure) => m.text(t) },
              ...chosen.map(({ p }) => ({ key: `model ${entryKey(p)}`, label: entryName(p), help: t('hint.sideModel'), hint: (m: Measure) => { const v = m.value(p); return `${v === null ? '' : `${m.text(t)}: ${exactly(m, v)}\n`}${measureHelp(m, t)}`; }, numeric: true, render: (m: Measure) => { const v = m.value(p), best = ranked(chosen.map((x) => x.p), m)[0]?.value; return v === null ? NO_VALUE : v === best && chosen.length > 1 && (m.key !== 'score' || aloneInFront(p)) ? <strong>{m.format(v)}</strong> : m.format(v); } })),
            ]} />
          </section>
        </>
      )}
    </>
  );
}
