import { useCallback, useMemo, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import Badge from '../../components/Badge.tsx';
import FieldValue from '../../components/FieldValue.tsx';
import { choiceFilter, columnsFor, numberFilter, percentFilter, searchFilter, textFilter, withCell, yesNoFilter } from '../../components/columns.tsx';
import { JsonViewer, DiffViewer } from '../../components/CodeViewer.tsx';
import { CopyableId } from '../../components/CopyButton.tsx';
import Icon from '../../components/Icon.tsx';
import Modal from '../../components/Modal.tsx';
import { usePayload } from '../../components/PayloadView.tsx';
import { RecordFields } from '../../components/RecordInspector.tsx';
import ResolvedTable from '../../components/ResolvedTable.tsx';
import { Empty, ErrorState, Loading, Notice } from '../../components/States.tsx';
import Tile from '../../components/Tile.tsx';
import BarList from '../../charts/BarList.tsx';
import ColumnChart from '../../charts/ColumnChart.tsx';
import LineChart from '../../charts/LineChart.tsx';
import ScorePlot from '../../charts/ScorePlot.tsx';
import { tipText, useTip } from '../../charts/Tip.tsx';
import { histogram } from '../../charts/scale.ts';
import type { FileChange, JudgeVote, ModelRequest, PerformanceSample, PerformanceSummary, Run, RunCase, RunSubDimension, TaskResult, ToolCallRecord, Trial, UsageGroup, WorkspaceCommand } from '../../api/types.ts';
import { readAll } from '../../api/waffle.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useFeedback } from '../../context/FeedbackContext.tsx';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatCompact, formatCompactCount, formatCount, formatCurrency, formatDuration, formatNumber, formatOf, formatPercent, formatRate } from '../../i18n/formatters.ts';
import { fieldHelp, fieldHint, hint } from '../../i18n/hints.ts';
import { labelFor, useText } from '../../i18n/useText.ts';
import i18next from '../../i18n/index.ts';
import { saveBlob } from '../../utils/save.ts';
import { caseTitle } from '../../utils/caseTitle.ts';
import { trialStatus } from '../../utils/verdict.ts';
import { sentenceText } from '../../utils/messages.ts';
import { noScoreKey, onlyPacks } from '../../utils/runResult.ts';
import PackResults, { PackTile } from './PackResults.tsx';
import { RateTile, ReplayNote, TotalTiles } from '../../components/RunNotes.tsx';
import LocalTable from '../../components/LocalTable.tsx';
import { onlyMeasured, runTotals } from '../../utils/runNumbers.ts';
import { useRanParts } from './WhatRan.tsx';
import PerformanceOverview, { PerformanceNotices } from './PerformanceOverview.tsx';
import RequestInspector from './RequestInspector.tsx';
import RunTable from './RunTable.tsx';
import { isActive } from './runActions.tsx';
import { costHint, countHint, durationHint, ratioHint } from './exact.ts';
import { useLive } from '../../hooks/useLive.ts';
import { PartProgress, RunStanding, useRunProgress } from './RunProgressBar.tsx';
import { CASE_RESULTS, caseStatus, casesOf, isProvisional, partOf, pendingCase, scoreSoFar } from './standing.ts';

interface Props { run: Run }

export function Overview({ run, onExplain }: Props & { onExplain: () => void }) {
  const { t, label } = useText();
  const { api, can, epoch } = useSession();
  const navigate = useNavigate();
  const [sub, setSub] = useState<RunSubDimension | null>(null);
  const dims = useRemote(useCallback((s: AbortSignal) => { void run.updatedUtc; void epoch; return api.runList(run.id, 'dimensions', { maxResults: 1000 }, s); }, [api, run.id, run.updatedUtc, epoch]));
  const reloadDims = dims.reload;
  // The scores so far are written again every few seconds, without a change of the run itself.
  useLive((events) => { if (events.some((e) => e.type === 'run.results' && e.runId === run.id && Array.isArray(e.data.kinds) && e.data.kinds.includes('dimensions'))) reloadDims(); });
  const active = isActive(run), provisional = isProvisional(run);
  const at = useRunProgress(run);
  // Events are ahead of the record of the run, and one page must not show two counts.
  const trialsDone = Math.min(run.trialCount, active ? Math.max(run.completedTrials, at.p.completedTrials) : run.completedTrials);
  const soFar = active ? scoreSoFar(dims.data?.objects ?? []) : null;
  const base = `/runs/${run.id}`;
  const rate = run.checksTotal > 0 ? run.checksPassed / run.checksTotal : null;
  const measured = onlyMeasured(run);
  const lists = [['strengths', run.strengths, 'check'], ['weaknesses', run.weaknesses, 'alert'], ['warnings', run.warnings, 'info']] as const;
  // A low confidence that comes from the number of cases alone says so, because the score of the whole dimension can still be firm.
  const finalColumns = withCell(withCell(columnsFor<RunSubDimension>('!subDimension', 'dimension', 'score=score', 'low', 'high', 'confidence', 'cases', 'trials', '-trapScore', '-controlScore', '-indicative'), 'trials', (d) => formatNumber(d.trials)),
    'confidence', (d) => (d.indicative && d.confidence === 'low' ? <span className="muted" {...fieldHint('indicative')}>{label('field', 'indicative')}</span> : <Badge status={d.confidence} group="confidence" />));
  // What says how sure a score is belongs to a score that no longer changes.
  const subColumns = !provisional ? finalColumns : withCell(columnsFor<RunSubDimension>('!subDimension', 'dimension', 'completedCases', 'score=score', 'trials', '-trapScore', '-controlScore'), 'completedCases', (d) => <PartProgress part={partOf(d)} active={active} name={d.subDimension} />, { label: t('run.casesDone'), help: t('hint.casesDone'), numeric: false })
    .map((c) => (c.key === 'score' ? { ...c, label: t('run.overallSoFar'), help: t('hint.scoreSoFar') } : c));
  if (onlyPacks(run)) return <PackOverview run={run} lists={lists} />;
  return (
    <>
      <ReplayNote run={run} />
      {measured && <Notice>{t('run.onlyMeasured')} <Link to={`${base}/performance`} data-hint={t('runTabHelp.performance')}>{t('run.tab.performance')}</Link></Notice>}
      {active && <RunStanding run={run} at={at} cases={casesOf(dims.data?.objects ?? [])} />}
      <div className="tiles">
        {!measured && <>{soFar !== null ? <Tile label={t('run.overallSoFar')} hint={ratioHint(soFar, t('hint.overallSoFar'))} value={formatPercent(soFar)} note={t('run.soFarNote')} /> : <button type="button" className="tile" {...hint(ratioHint(run.overallScore, [t('hint.overallScore'), run.overallScore === null ? t(noScoreKey(run)) : t('hint.overallInterval')].join('\n')), t('run.overall'))} onClick={onExplain} disabled={run.overallScore === null}><span className="tile-label">{t('run.overall')}</span><span className="tile-value num">{formatPercent(run.overallScore)}</span><span className="tile-note ltr">{run.overallScore === null ? t(noScoreKey(run)) : `${formatPercent(run.overallLow)} - ${formatPercent(run.overallHigh)}`}</span></button>}
        {run.packTrials > 0 && <PackTile run={run} />}
        <Tile label={label('field', 'caseCount')} hint={t('hint.runCases')} value={formatNumber(run.caseCount)} note={<>{label('field', 'trialCount')}: {trialsDone < run.trialCount ? formatOf(trialsDone, run.trialCount) : formatNumber(run.trialCount)}{run.notApplicableCount > 0 && <><br />{t('newRun.notApplicable', { count: run.notApplicableCount })}</>}</>} to={`${base}/cases`} />
        <Tile label={t('run.checksPassed')} hint={ratioHint(rate, t('hint.checksPassed'))} value={formatPercent(rate)} note={formatOf(run.checksPassed, run.checksTotal)} />
        <Tile label={label('field', 'errorCount')} hint={t('hint.errorTrials')} value={formatNumber(run.errorCount)} to={`${base}/cases?t.status=error`} /></>}
        {measured && <Tile label={label('field', 'measurementRequests')} hint={t('hint.measurementRequests')} value={formatNumber(run.measurementRequests)} to={`${base}/performance`} />}
        <Tile label={label('field', 'durationMs')} hint={durationHint(run.durationMs, t('hint.runDuration'))} value={formatDuration(run.durationMs)} to={`${base}/timeline`} />
        {!measured && <RateTile run={run} />}
        <TotalTiles run={run} to={`${base}/usage`} />
      </div>
      {measured ? null : dims.error && !dims.data ? <ErrorState error={dims.error} onRetry={dims.reload} /> : !dims.data ? <Loading /> : active && dims.data.objects.length === 0 ? (
        <section className="panel"><h2 data-hint={t('run.scorePending')}>{t('run.dimensions')}</h2><Empty title={t('run.notScoredYet')} icon="clock">{t('run.scorePending')}</Empty></section>
      ) : (
        <ScorePlot
          title={t('run.dimensions')} note={t(provisional ? 'run.dimensionsSoFar' : 'run.dimensionsNote')}
          rows={dims.data.objects.map((d) => ({ key: d.id, name: label('dimension', d.dimension), ...(provisional ? { entries: [{ score: d.score, low: null, high: null }], progress: <PartProgress part={partOf(d)} active={active} name={label('dimension', d.dimension)} /> } : { entries: [{ score: d.score, low: d.low, high: d.high }], confidence: d.confidence }), details: [...(provisional ? [{ name: t('run.casesDone'), value: formatOf(partOf(d).done, partOf(d).planned) }] : []), { name: label('field', 'cases'), value: formatNumber(d.cases) }, { name: label('field', 'trials'), value: formatNumber(d.trials) }, { name: t('run.checksPassed'), value: formatOf(d.checksPassed, d.checksTotal) }], onPick: () => void navigate(`${base}/cases?dimension=${encodeURIComponent(d.dimension)}`) }))}
        />
      )}
      {run.packTrials > 0 && <PackResults run={run} />}
      <div className="grid-3">{lists.filter(([, items]) => !measured || items.length > 0).map((x) => <Sentences key={x[0]} run={run} list={x} />)}</div>
      {!provisional && dims.data && dims.data.objects.some((d) => d.confidenceReasons.length > 0) && (
        <details className="panel"><summary data-hint={t('hint.confidenceReasons')}>{t('run.confidenceReasons')}</summary><ul className="run-list">{dims.data.objects.filter((d) => d.confidenceReasons.length > 0).map((d) => <li key={d.id} {...hint(label('dimensionHelp', d.dimension), label('dimension', d.dimension))}><strong>{label('dimension', d.dimension)}</strong><span className="muted small" dir="auto">{d.confidenceReasons.join('; ')}</span><Badge status={d.confidence} group="confidence" /></li>)}</ul></details>
      )}
      {!measured && <RunTable
        runId={run.id} kind="subdimensions" record="RunSubDimension" title={t('run.subDimensions')} about={t('hint.subDimensions')} name={(d) => d.subDimension} onOpen={setSub} filters={[textFilter('dimension')]}
        tools={can('tenantAdministrator') && run.source !== 'import' && <Link className="btn btn-small" to={`/runs/new?from=${run.id}&subCases=${FIRM_CASES}`} data-hint={t('hint.moreCases')}><Icon name="plus" />{t('run.moreCases', { value: formatNumber(FIRM_CASES) })}</Link>}
        columns={subColumns} empty={active ? { title: t('run.notScoredYet'), body: t('run.scorePending'), icon: 'clock' } : undefined}
      />}
      {!measured && !provisional && <p className="muted small">{t('run.subConfidence', { label: label('field', 'indicative'), value: formatNumber(FEW_CASES) })}</p>}
      {sub && <SubDimension run={run} sub={sub} onClose={() => setSub(null)} />}
    </>
  );
}

/** Below this number of cases a score only shows a tendency, and from the second on it can have high confidence. The scoring of the library decides with the same numbers. */
const FEW_CASES = 20, FIRM_CASES = 30;

type SentenceList = readonly [string, readonly string[], 'check' | 'alert' | 'info'];

function Sentences({ run, list: [key, items, icon] }: Props & { list: SentenceList }) {
  const { t } = useText();
  return <section className="panel"><h2 {...hint(t(`sentenceHelp.${key}`), t(`run.${key}`))}>{t(`run.${key}`)}</h2>{items.length === 0 ? <p className="muted">{t(isActive(run) ? 'run.notScoredYet' : 'run.noItems')}</p> : <ul className="icon-list">{items.map((x, i) => <li key={i}><Icon name={icon} size={14} /><span className="wrap-anywhere" dir="auto">{sentenceText(x, run.messages)}</span></li>)}</ul>}</section>;
}

/** The overview of a run without cases: it has no score and no dimensions, so the results of its packs come first. */
function PackOverview({ run, lists }: Props & { lists: readonly SentenceList[] }) {
  const { t, label } = useText();
  const base = `/runs/${run.id}`;
  return (
    <>
      <div className="tiles">
        <PackTile run={run} />
        <Tile label={label('field', 'packTrials')} hint={t('hint.packTrials')} value={formatNumber(run.packTrials)} note={t('run.trialsDone', { count: run.completedPackTrials, value: formatNumber(run.completedPackTrials) })} to={`${base}/tasks`} />
        <Tile label={label('field', 'durationMs')} hint={durationHint(run.durationMs, t('hint.runDuration'))} value={formatDuration(run.durationMs)} to={`${base}/timeline`} />
        <RateTile run={run} />
        <TotalTiles run={run} to={`${base}/usage`} />
      </div>
      <PackResults run={run} />
      {lists.filter(([, items]) => items.length > 0).map((x) => <Sentences key={x[0]} run={run} list={x} />)}
    </>
  );
}

interface Curve { parameter?: string; points?: { x: number | string; compliance: number; trials: number; fullyCompliant: number }[]; knee?: number | null; threshold?: number }
interface Grid { rowParameter?: string; columnParameter?: string; cells?: { row: string | number; column: string | number; compliance: number; trials: number }[] }

/** A sub-dimension with its curve or grid, when the templates vary a size or position. */
function SubDimension({ run, sub, onClose }: { run: Run; sub: RunSubDimension; onClose: () => void }) {
  const { t, label } = useText();
  const { on, tip } = useTip();
  const curve = (sub.curve ?? null) as Curve | null;
  const grid = (sub.grid ?? null) as Grid | null;
  const points = (curve?.points ?? []).map((p) => ({ x: Number(p.x), y: p.compliance, details: [{ name: label('field', 'trials'), value: formatNumber(p.trials) }, { name: t('run.fullyCompliant'), value: formatNumber(p.fullyCompliant) }] })).filter((p) => Number.isFinite(p.x));
  const rows = [...new Set((grid?.cells ?? []).map((c) => String(c.row)))];
  const columns = [...new Set((grid?.cells ?? []).map((c) => String(c.column)))];
  return (
    <Modal title={sub.subDimension} subtitle={label('dimension', sub.dimension)} about={t('hint.subDimension')} size="large" onClose={onClose}>
      <div className="row"><Link className="btn" to={`/runs/${run.id}/cases?subDimension=${encodeURIComponent(sub.subDimension)}`} data-hint={t('hint.openCases')} onClick={onClose}>{t('run.openCases')}</Link></div>
      {points.length > 0 && <LineChart title={t('run.curve')} note={curve?.knee != null ? t('run.knee', { value: String(curve.knee) }) : undefined} xName={curve?.parameter ?? ''} range={[0, 1]} reference={curve?.threshold ? { name: t('run.threshold'), value: curve.threshold } : undefined} formatX={(v) => `${curve?.parameter ?? ''} ${formatNumber(v)}`} formatXAxis={(v) => formatCompact(v)} formatY={(v) => formatPercent(v, 0)} formatFull={(v) => formatPercent(v)} series={[{ name: label('field', 'score'), points }]} />}
      {rows.length > 0 && (
        <figure className="chart"><figcaption className="chart-head"><h3 data-hint={t('hint.grid')}>{t('run.grid', { row: grid?.rowParameter ?? '', column: grid?.columnParameter ?? '' })}</h3></figcaption>
          <LocalTable
            label={t('run.grid', { row: grid?.rowParameter ?? '', column: grid?.columnParameter ?? '' })} rows={rows} rowId={(r) => r} asCards={false}
            columns={[
              { key: 'row', label: grid?.rowParameter ?? '', help: t('hint.gridRow'), pinned: true, render: (r) => <strong>{r}</strong> },
              ...columns.map((c) => {
                const cellOf = (r: string) => grid?.cells?.find((x) => String(x.row) === r && String(x.column) === c);
                return {
                  key: `column ${c}`, label: c, help: t('hint.gridCell', { column: grid?.columnParameter ?? '', value: c }), numeric: true,
                  style: (r: string) => { const cell = cellOf(r); return cell ? { background: `color-mix(in srgb, var(--series-1) ${Math.round(cell.compliance * 45)}%, var(--surface))` } : undefined; },
                  render: (r: string) => { const cell = cellOf(r); if (!cell) return '-'; const content = { title: `${grid?.rowParameter ?? ''} ${r}, ${grid?.columnParameter ?? ''} ${c}`, rows: [{ name: label('field', 'score'), value: formatPercent(cell.compliance) }, { name: label('field', 'trials'), value: formatNumber(cell.trials) }] }; return <span className="heat-cell" role="group" tabIndex={0} aria-label={tipText(content)} {...on(content)}>{formatPercent(cell.compliance, 0)}</span>; },
                };
              }),
            ]}
          />
          {tip}
        </figure>
      )}
      <RecordFields kind="RunSubDimension" record={isProvisional(run) ? { ...sub, low: null, high: null, confidence: null, missing: { low: t('run.scorePending'), high: t('run.scorePending'), confidence: t('run.scorePending') } } : sub} />
    </Modal>
  );
}

export function Cases({ run }: Props) {
  const { t, label } = useText();
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const [open, setOpen] = useState<RunCase | null>(null);
  const [trials, setTrials] = useState(params.has('t.status'));
  const active = isActive(run);
  const openTrial = (x: Trial) => void navigate(`/runs/${run.id}/trials/${x.id}`);
  return (
    <>
      <div className="segmented" role="group" aria-label={t('run.tab.cases')}><button type="button" aria-pressed={!trials} {...hint(t('hint.showCases'), label('field', 'caseCount'))} onClick={() => setTrials(false)}>{label('field', 'caseCount')}</button><button type="button" aria-pressed={trials} {...hint(t('hint.showTrials'), label('field', 'trialCount'))} onClick={() => setTrials(true)}>{label('field', 'trialCount')}</button></div>
      <div className="run-cases">
      {!trials ? (
        <RunTable
          runId={run.id} kind="cases" record="RunCase" title={label('field', 'caseCount')} about={t('hint.showCases')} name={caseTitle} onOpen={setOpen} viewOpens={active}
          columns={caseColumns(active)}
          filters={[searchFilter(), textFilter('dimension'), textFilter('subDimension'), textFilter('template'), choiceFilter('kind', 'kind', ['trap', 'control', 'standard']), { ...choiceFilter('status', 'status', []), choices: ['graded', 'error', 'running', 'notRun', 'notApplicable'].map((status) => ({ value: status, label: label('status', caseStatus(active, { status })) })) }, ...scoreFilters(), yesNoFilter('passAll')]}
        />
      ) : (
        <RunTable
          runId={run.id} kind="trials" record="Trial" prefix="t." title={label('field', 'trialCount')} about={t('hint.showTrials')} name={(x) => `${caseTitle(x)} #${x.trialNumber}`} onOpen={openTrial}
          columns={withCell(withCell(columnsFor<Trial>('!caseKey', 'trialNumber', 'dimension', 'status', 'score=score', 'checksPassed', 'checksTotal', 'durationMs=duration', 'errorClass', 'inputTokens', 'outputTokens=tokens', '-totalMs', 'modelMs', '-queueMs', '-requestWaitMs', '-retryWaitMs', '-firstOutputWaitMs', '-generatingMs', '-toolMs', '-gradingMs', '-retries', '-stopReason', '-error'), 'status', (x) => <Badge status={trialStatus(x)} />), 'caseKey', caseTitle)}
          filters={[searchFilter(), textFilter('dimension'), textFilter('subDimension'), choiceFilter('status', 'status', ['graded', 'error', 'notApplicable', 'notRun']), textFilter('errorClass'), ...scoreFilters(), yesNoFilter('hasTranscript')]}
        />
      )}
      </div>
      {open && (
        <Modal title={caseTitle(open)} subtitle={`${label('dimension', open.dimension)}, ${label('kind', open.kind)}`} about={t('hint.caseDialog')} size="large" onClose={() => setOpen(null)}>
          <CaseTrials run={run} row={open} />
          <h3 data-hint={t('hint.fieldList')}>{t('inspector.allFields')}</h3>
          <RecordFields kind="RunCase" record={caseRecord(active, open)} />
        </Modal>
      )}
    </>
  );
}

const waitsFor = (what: 'first' | 'all'): string => (what === 'all' ? i18next.t('hint.trialsLeft') : i18next.t('hint.notScoredYet'));

/** A case with what is not known yet named as missing, with the reason, instead of 0 and No. */
function caseRecord(active: boolean, row: RunCase): object {
  const missing = CASE_RESULTS.flatMap((k) => { const why = pendingCase(active, row, k); return why === null ? [] : [[k, waitsFor(why)] as const]; });
  return { ...row, status: caseStatus(active, row), ...Object.fromEntries(missing.map(([k]) => [k, null])), ...(missing.length > 0 && { missing: Object.fromEntries(missing) }) };
}

function caseColumns(active: boolean) {
  const columns = columnsFor<RunCase>('!caseKey=name', 'dimension', 'subDimension', 'kind', 'status', 'score=score', 'passAll', 'trialCount', 'errorCount', 'durationMs=duration', '-parameters', '-template', '-variant', '-inputTokens', '-outputTokens=tokens', '-reason');
  return columns.map((c) => ({ ...c, render: (row: RunCase) => {
    if (c.key === 'caseKey') return caseTitle(row);
    if (c.key === 'status') return <Badge status={caseStatus(active, row)} />;
    if (c.key === 'trialCount' && row.trialCount > 1 && row.completedTrials < row.trialCount) return <span className="nowrap" {...fieldHint('completedTrials')}>{formatOf(row.completedTrials, row.trialCount)}</span>;
    const why = pendingCase(active, row, c.key);
    return why === null ? c.render(row) : <span className="muted" data-hint={waitsFor(why)}>-</span>;
  } }));
}

function CaseTrials({ run, row }: { run: Run; row: RunCase }) {
  const { t, label } = useText();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.runList(run.id, 'trials', { caseId: row.id, maxResults: 1000 }, s), [api, run.id, row.id]));
  if (error) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  const same = data.objects.length > 1 && new Set(data.objects.map((x) => x.score)).size === 1;
  return (
    <section>
      <h3 {...hint(t('hint.caseTrials'), t('run.trials'))}>{t('run.trials')}</h3>
      {data.objects.length > 1 && <p className="muted small">{t(same ? 'run.stable' : 'run.unstable')}</p>}
      <ul className="run-list">{data.objects.map((x) => <li key={x.id}><Link to={`/runs/${run.id}/trials/${x.id}`} {...hint(t('hint.goTrial'), t('explain.trial', { number: formatNumber(x.trialNumber) }))}>{t('explain.trial', { number: formatNumber(x.trialNumber) })}</Link><span className="num small" data-hint={t('hint.trialLine')}>{formatOf(x.checksPassed, x.checksTotal)}, {formatDuration(x.durationMs)}</span><b className="num" {...hint(ratioHint(x.score, t('hint.trialScore')), label('field', 'score'))}>{x.status === 'graded' ? formatPercent(x.score) : '-'}</b><Badge status={trialStatus(x)} /></li>)}</ul>
    </section>
  );
}

export function Requests({ run }: Props) {
  const { t, label } = useText();
  const [open, setOpen] = useState<ModelRequest | null>(null);
  return (
    <>
      <RunTable
        runId={run.id} kind="requests" record="ModelRequest" title={t('run.tab.requests')} about={t('runTabHelp.requests')} name={(r) => r.servedModel ?? r.requestedModel ?? r.id} onOpen={setOpen}
        specs={['startOffsetMs=position', 'purpose', '!requestedModel', 'status', 'durationMs=duration', 'attempts', 'inputTokens', 'outputTokens=tokens', 'tokensSource', 'finishReason', 'costUsd=cost', '-refusedBy', '-errorClass', '-cachedInputTokens', '-reasoningTokens', '-endpointHost', '-streamed', '-messageCount', '-toolDefinitionCount']}
        filters={[choiceFilter('purpose', 'purpose', ['subject', 'judge', 'performance', 'workspace']), choiceFilter('status', 'status', ['succeeded', 'failed', 'cancelled']), textFilter('requestedModel'), textFilter('finishReason'), textFilter('errorClass'), trialFilter()]}
      />
      <RunTable
        runId={run.id} kind="attempts" record="RequestAttempt" prefix="a." title={t('request.tab.attempts')} about={t('hint.attempts')} name={(a) => t('request.attempt', { number: formatNumber(a.number) })}
        specs={['startOffsetMs=position', '!number', 'statusCode', 'firstOutputMs', 'totalMs=duration', 'gapMaxMs', 'limiterWaitMs', '-rateLimitWaitMs', '-dnsMs', '-connectMs', '-tlsMs', '-headersMs', '-gapMedianMs', '-gapP95Ms', 'retryDecision', 'errorClass', '-requestBytes', '-responseBytes', '-httpVersion', '-requestId']}
        filters={[numberFilter('statusCode', 100, 599, true), textFilter('errorClass'), textFilter('requestId'), trialFilter()]}
      />
      {open && <RequestInspector request={open} onClose={() => setOpen(null)} />}
      <p className="muted small">{label('fieldHelp', 'tokensSource')}</p>
    </>
  );
}

const scoreFilters = () => [{ ...percentFilter('minScore'), help: i18next.t('hint.minScore') }, { ...percentFilter('maxScore'), help: i18next.t('hint.maxScore') }];
const trialFilter = () => ({ ...textFilter('trialId'), help: i18next.t('hint.trialFilter') });

const TOOL_COLUMNS = ['startOffsetMs=position', '!name=name', 'argumentsPreview', 'resultPreview', 'exitCode', 'isError', 'malformed', 'repeatedCount', 'durationMs=duration', '-turnIndex', '-step', '-resultBytes'];
const COMMAND_COLUMNS = ['startOffsetMs=position', '!executable', 'arguments', 'exitCode', 'timedOut', 'durationMs=duration', 'stdoutBytes', 'stderrBytes', '-cpuMs', '-peakMemoryBytes', '-workingDirectory', '-environmentNames', '-truncated'];

export function Tools({ run }: Props) {
  const { t } = useText();
  const [change, setChange] = useState<FileChange | null>(null);
  return (
    <>
      <RunTable runId={run.id} kind="tool-calls" record="ToolCallRecord" title={t('run.toolCalls')} about={t('hint.toolCalls')} name={(x: ToolCallRecord) => x.name} specs={TOOL_COLUMNS} filters={[searchFilter(), textFilter('name'), yesNoFilter('isError'), yesNoFilter('malformed'), trialFilter()]} />
      <RunTable runId={run.id} kind="commands" record="WorkspaceCommand" prefix="c." title={t('run.commands')} about={t('hint.commands')} name={(x: WorkspaceCommand) => x.executable} specs={COMMAND_COLUMNS} filters={[searchFilter(), textFilter('executable'), yesNoFilter('timedOut'), trialFilter()]} />
      <RunTable runId={run.id} kind="file-changes" record="FileChange" prefix="f." title={t('run.fileChanges')} about={t('hint.fileChanges')} name={(x) => x.path} onOpen={setChange} specs={['!path=name', 'operation', 'sizeBefore', 'sizeAfter', 'linesAdded', 'linesRemoved', '-linesBefore', '-linesAfter', 'lineEndings', '-byteOrderMark', '-hashBefore', '-hashAfter']} filters={[searchFilter(), choiceFilter('operation', 'operation', ['created', 'modified', 'deleted']), trialFilter()]} />
      {change && <Modal title={change.path} about={t('hint.fileDialog')} size="large" onClose={() => setChange(null)}><FileDiff change={change} /><RecordFields kind="FileChange" record={change} /></Modal>}
    </>
  );
}

/** What changed in a file, as the server stored it. Runs from before the server stored it have only the content before and after. */
export function FileDiff({ change }: { change: FileChange }) {
  return change.diffPayloadId ? <StoredDiff title={change.path} id={change.diffPayloadId} /> : <ComputedDiff change={change} />;
}

function StoredDiff({ title, id }: { title: string; id: string }) {
  const { t } = useText();
  const diff = usePayload(id);
  if (diff.error) return <ErrorState error={diff.error} />;
  if (diff.loading || !diff.data) return <Loading />;
  if (diff.data.payload.expiredUtc) return <Notice tone="warning">{t('error.contentExpired')}</Notice>;
  return <DiffViewer title={title} unified={diff.data.text} />;
}

function ComputedDiff({ change }: { change: FileChange }) {
  const { t } = useText();
  const before = usePayload(change.beforePayloadId);
  const after = usePayload(change.afterPayloadId);
  const error = before.error ?? after.error;
  if (error) return <ErrorState error={error} />;
  if (before.loading || after.loading) return <Loading />;
  if (!before.data && !after.data) return <p className="muted">{t('payload.none')}</p>;
  if (before.data?.payload.expiredUtc || after.data?.payload.expiredUtc) return <Notice tone="warning">{t('error.contentExpired')}</Notice>;
  return <DiffViewer title={change.path} before={before.data?.text ?? ''} after={after.data?.text ?? ''} />;
}

export function Performance({ run }: Props) {
  const { t, label } = useText();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => { void run.updatedUtc; return readAll((q) => api.runList(run.id, 'performance/samples', q, s), 5000); }, [api, run.id, run.updatedUtc]));
  const summary = useRemote(useCallback((s: AbortSignal) => { void run.updatedUtc; return api.runList(run.id, 'performance', { maxResults: 1000 }, s); }, [api, run.id, run.updatedUtc]));
  const overview = useRemote(useCallback((s: AbortSignal) => { void run.updatedUtc; return api.runPerformance(run.id, s); }, [api, run.id, run.updatedUtc]));
  const [probe, setProbe] = useState('');
  const samples = useMemo(() => data?.objects.filter((x) => !x.warmup && x.status === 'succeeded') ?? [], [data]);
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (overview.error && !overview.data) return <ErrorState error={overview.error} onRetry={overview.reload} />;
  if (!data || !overview.data) return <Loading />;
  const found = overview.data.measured ? overview.data : null;
  if (data.total === 0) return found ? <><PerformanceNotices found={found} /><PerformanceOverview found={found} /></> : <Empty title={t('performance.none')} icon="gauge">{isActive(run) ? t('performance.later') : t('performance.noneHelp')}</Empty>;
  const probes = [...new Set(data.objects.map((x) => x.probe))];
  const shown = probe === '' ? (probes.find((p) => p === 'latency') ?? probes[0]!) : probe;
  const of = samples.filter((x) => x.probe === shown);
  const median = (values: number[]) => { const v = [...values].sort((a, b) => a - b); const m = v.length >> 1; return v.length === 0 ? null : v.length % 2 ? v[m]! : (v[m - 1]! + v[m]!) / 2; };
  const by = (list: readonly PerformanceSample[], x: (s: PerformanceSample) => number | null, y: (s: PerformanceSample) => number | null) => [...new Set(list.map(x).filter((v): v is number => v !== null))].sort((a, b) => a - b).map((v) => { const values = list.filter((s) => x(s) === v).map(y).filter((n): n is number => n !== null); return { x: v, y: median(values), details: [{ name: label('field', 'sampleCount'), value: formatNumber(values.length) }] }; });
  const scaling = samples.filter((x) => x.probe === 'inputScaling' || x.probe === 'contextWindow');
  const parallel = samples.filter((x) => x.probe === 'concurrency');
  const first = of.map((x) => x.firstOutputMs).filter((v): v is number => v !== null);
  const total = of.map((x) => x.totalMs).filter((v): v is number => v !== null);
  const tps = of.map((x) => x.outputTokensPerSecond).filter((v): v is number => v !== null);
  const bins = histogram(first.length > 0 ? first : total);
  return (
    <>
      {found && <PerformanceNotices found={found} />}
      <div className="segmented" role="group" aria-label={label('field', 'probe')}>{probes.map((p) => <button key={p} type="button" aria-pressed={p === shown} {...hint(label('probeHelp', p), label('probe', p))} onClick={() => setProbe(p)}>{label('probe', p)}</button>)}</div>
      <div className="tiles">
        <Tile label={label('field', 'sampleCount')} hint={t('hint.sampleCount')} value={formatNumber(of.length)} />
        <Tile label={t('performance.medianFirst')} hint={durationHint(median(first), t('hint.medianFirst'))} value={formatDuration(median(first))} note={first.length === 0 ? t('missing.endpointDidNotStream') : undefined} />
        <Tile label={t('performance.medianTotal')} hint={durationHint(median(total), t('hint.medianTotal'))} value={formatDuration(median(total))} />
        <Tile label={t('performance.medianRate')} hint={t('hint.medianRate')} value={formatRate(median(tps))} />
        <Tile label={label('field', 'failureCount')} hint={t('hint.failureCount')} value={formatNumber(data.objects.filter((x) => x.probe === shown && x.status === 'failed').length)} />
      </div>
      <div className="grid-2">
        <ColumnChart title={t('performance.distribution', { name: label('field', first.length > 0 ? 'firstOutputMs' : 'totalMs') })} xName={label('field', first.length > 0 ? 'firstOutputMs' : 'totalMs')} format={(v) => formatNumber(v)} parts={[{ name: label('field', 'sampleCount'), color: 'var(--series-1)' }]} data={bins.map((b) => ({ key: String(b.from), label: `${formatDuration(b.from)} - ${formatDuration(b.to)}`, axis: formatDuration(b.from), values: [b.count] }))} />
        {scaling.length > 0 && <LineChart title={t('performance.byInput')} note={t('performance.medians')} xName={label('field', 'targetInputTokens')} formatX={(v) => formatCount(v, 'tokens')} formatXAxis={(v) => formatCompact(v)} formatY={(v) => formatDuration(v)} series={[{ name: label('field', 'firstOutputMs'), points: by(scaling, (s) => s.targetInputTokens, (s) => s.firstOutputMs) }, { name: label('field', 'totalMs'), points: by(scaling, (s) => s.targetInputTokens, (s) => s.totalMs) }]} />}
        {parallel.length > 0 && <LineChart title={t('performance.byConcurrency')} note={t('performance.medians')} xName={label('field', 'concurrency')} formatX={(v) => t('performance.parallel', { value: formatNumber(v) })} formatXAxis={(v) => formatNumber(v)} formatY={(v) => formatRate(v)} series={[{ name: label('field', 'outputTokensPerSecond'), points: by(parallel, (s) => s.concurrency, (s) => s.outputTokensPerSecond) }]} />}
      </div>
      {found && <PerformanceOverview found={found} />}
      {summary.data && summary.data.totalRecords > 0 && <RunTable runId={run.id} kind="performance" record="PerformanceSummary" title={t('performance.summary')} about={t('hint.performanceSummary')} name={(x) => x.metric} filters={[choiceFilter('probe', 'probe', probes)]} columns={performanceColumns()} />}
      <RunTable runId={run.id} kind="performance/samples" record="PerformanceSample" prefix="s." title={t('performance.samples')} about={t('hint.samples')} name={(x) => labelFor('probe', x.probe)} columns={sampleColumns()} filters={[choiceFilter('probe', 'probe', probes), yesNoFilter('warmup'), choiceFilter('status', 'status', ['succeeded', 'failed', 'cancelled'])]} />
    </>
  );
}

const sampleColumns = () => withCell(columnsFor<PerformanceSample>('!probe', 'workload', 'warmup', 'concurrency', 'targetInputTokens', 'firstOutputMs', 'totalMs=duration', 'outputTokensPerSecond', 'tokensSource', 'status', '-inputTokens', '-outputTokens', '-headersMs', '-firstByteMs', '-lastOutputMs', '-endToEndTokensPerSecond', '-exclusive', '-error'), 'probe', (x) => labelFor('probe', x.probe));

/** Summaries mix units, so each cell is formatted by the metric's own unit. */
function performanceColumns() {
  let columns = columnsFor<PerformanceSummary>('probe', '!metric', 'workload', 'concurrency', 'sampleCount', 'failureCount', 'minimum', 'median', 'mean', 'p95', 'maximum', '-p99', '-standardDeviation', '-unit');
  columns = withCell(columns, 'probe', (x) => labelFor('probe', x.probe));
  columns = withCell(columns, 'metric', (x) => labelFor('field', x.metric));
  for (const key of ['minimum', 'median', 'mean', 'p95', 'maximum', 'p99', 'standardDeviation'] as const) {
    columns = withCell(columns, key, (x) => (x.unit === 'ms' || x.metric.endsWith('Ms') ? <span {...hint(durationHint(x[key], fieldHelp(key)), labelFor('field', key))}>{formatDuration(x[key])}</span> : x.metric.endsWith('PerSecond') ? formatRate(x[key]) : formatNumber(x[key])), { numeric: true });
  }
  return columns;
}

export function Tasks({ run }: Props) {
  const { t } = useText();
  const [open, setOpen] = useState<TaskResult | null>(null);
  return (
    <>
      <RunTable runId={run.id} kind="tasks" record="TaskResult" title={t('run.tab.tasks')} about={t('runTabHelp.tasks')} sort="task" empty={{ title: t('tasksTab.none'), body: t('tasksTab.noneHelp'), icon: 'box' }} name={(x: TaskResult) => x.task} onOpen={setOpen} columns={withCell(columnsFor<TaskResult>('!task=name', 'packName', 'trialNumber', 'outcome', 'score=score', 'mutants', 'reason', 'durationMs', '-packHash', '-createdUtc=created'), 'mutants', (x) => (x.mutants.length === 0 ? <span className="muted">-</span> : <span className="num">{formatOf(x.mutants.filter((m) => m.killed).length, x.mutants.length)}</span>))} filters={[searchFilter(), textFilter('packName'), choiceFilter('outcome', 'status', ['passed', 'failed', 'couldNotRun', 'notGraded'])]} />
      {open && <Modal title={open.task} subtitle={open.packName} about={t('hint.taskDialog')} size="large" onClose={() => setOpen(null)}>{open.mutants.length > 0 && <Mutants list={open.mutants} />}<h3 data-hint={t('hint.fieldList')}>{t('inspector.allFields')}</h3><RecordFields kind="TaskResult" record={open} />{open.trialId && <div className="row"><Link className="btn" to={`/runs/${run.id}/trials/${open.trialId}`} data-hint={t('hint.goTrial')}>{t('request.openTrial')}</Link></div>}</Modal>}
    </>
  );
}

/** The mistakes that were put into the code on purpose, and whether the tests of the subject found them. */
function Mutants({ list }: { list: TaskResult['mutants'] }) {
  const { t, label } = useText();
  return (
    <section>
      <h3 {...hint(t('hint.mutants'), t('tasksTab.mutants'))}>{t('tasksTab.mutants')}</h3>
      <p className="muted small">{t('tasksTab.mutantsHelp')}</p>
      <ul className="run-list">{list.map((m) => <li key={m.id}><span><strong className="ltr">{m.id}</strong>{m.reason && <span className="muted small wrap-anywhere" dir="auto"> {m.reason}</span>}</span><Badge status={!m.applied ? 'couldNotRun' : m.killed ? 'passed' : 'failed'} text={label('mutant', !m.applied ? 'notApplied' : m.killed ? 'killed' : 'survived')} help={t(`mutantHelp.${!m.applied ? 'notApplied' : m.killed ? 'killed' : 'survived'}`)} /></li>)}</ul>
    </section>
  );
}

const JUDGED = { judged: 'true' };

export function JudgeTab({ run }: Props) {
  const { t, label } = useText();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => readAll((q) => api.runList(run.id, 'judge-votes', q, s), 5000), [api, run.id]));
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  if (data.total === 0 && run.judgeModel) {
    return (
      <>
        <Notice>{t('judgeTab.noVotes')}</Notice>
        <RunTable runId={run.id} kind="checks" record="Check" title={t('judgeTab.checks')} about={t('hint.judgedChecks')} extra={JUDGED} name={(c) => c.checkKey} specs={['!checkKey', 'dimension', 'status', 'grader', 'evidence', '-trialId']} filters={[choiceFilter('status', 'status', ['passed', 'failed', 'notGraded'])]} />
      </>
    );
  }
  if (data.total === 0) return <Empty title={t('judgeTab.none')} icon="scale">{t('judgeTab.noneHelp')}</Empty>;
  const votes = data.objects;
  const failures = votes.reduce((n, v) => n + v.parseFailures, 0);
  const agreements = votes.map((v) => v.agreement).filter((v): v is number => v !== null);
  const passed = votes.length > 0 ? votes.filter((v) => v.passed).length / votes.length : null;
  const agreement = agreements.length > 0 ? agreements.reduce((a, b) => a + b, 0) / agreements.length : null;
  return (
    <>
      <div className="tiles">
        <Tile label={label('field', 'judgeModel')} hint={t('hint.judgeModel')} value={<span className="ltr">{run.judgeModel ?? '-'}</span>} />
        <Tile label={t('judgeTab.votes')} hint={t('hint.judgeVotes')} value={formatNumber(data.total)} />
        <Tile label={t('judgeTab.passed')} hint={ratioHint(passed, t('hint.votesPassed'))} value={formatPercent(passed)} />
        <Tile label={t('judgeTab.agreement')} hint={ratioHint(agreement, t('hint.agreement'))} value={formatPercent(agreement)} />
        <Tile label={label('field', 'parseFailures')} hint={t('hint.parseFailures')} value={formatNumber(failures)} />
      </div>
      <RunTable runId={run.id} kind="judge-votes" record="JudgeVote" title={t('judgeTab.votes')} about={t('hint.judgeVotes')} sort="createdUtc" name={(v: JudgeVote) => t('judgeTab.vote', { number: formatNumber(v.voteNumber) })} specs={['createdUtc=created', '!voteNumber', 'judgeModel', 'passed', 'confidence', 'agreement', 'evidence', 'parseFailures', '-attempts', 'promptPayloadId', 'replyPayloadId', '-trialId', '-checkId']} filters={[textFilter('judgeModel'), yesNoFilter('passed'), trialFilter()]} />
    </>
  );
}

export function UsageTab({ run }: Props) {
  const { t, label } = useText();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.runUsage(run.id, s), [api, run.id]));
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  const tokens = (g: UsageGroup) => g.inputTokens + g.outputTokens;
  const chart = (title: string, group: string, rows: readonly UsageGroup[]) => <BarList title={title} nameHead={label('field', group)} valueHead={t('newRun.tokens')} format={(v) => formatCount(v, 'tokens')} rows={[...rows].sort((a, b) => tokens(b) - tokens(a)).slice(0, 20).map((g) => ({ key: g.key, name: group === 'template' ? g.key : labelFor(group, g.key), value: tokens(g), details: [{ name: label('field', 'inputTokens'), value: formatCount(g.inputTokens, 'tokens') }, { name: label('field', 'outputTokens'), value: formatCount(g.outputTokens, 'tokens') }, { name: label('field', 'requests'), value: formatNumber(g.requests) }, { name: label('field', 'costUsd'), value: formatCurrency(g.costUsd) }] }))} />;
  const total = runTotals(data);
  const repeated = data.retries > 0 ? t('run.retriesIncluded', { count: data.retries, value: formatNumber(data.retries) }) : undefined;
  // The figure with the judge is the big one, and that without it stands below, also when the judge has no prices.
  const own = (known: boolean, value: string) => (known && total.without ? t('usage.withoutJudge', { value }) : undefined);
  // Every part has tiles of its own, and their sum follows when there are several.
  const parts = total.parts.length > 0 ? total.parts : [{ part: 'cases', requests: 0, tokens: 0, costUsd: null } as const];
  const numbers = { cases: [data.inputTokens, data.outputTokens], measurements: [data.measurementInputTokens, data.measurementOutputTokens], packs: [data.packInputTokens, data.packOutputTokens], judge: [data.judgeInputTokens, data.judgeOutputTokens], earlier: [data.earlierInputTokens, data.earlierOutputTokens] } as const;
  const names = { cases: label('field', 'caseCount'), measurements: t('newRun.measurements'), packs: label('purpose', 'packs'), judge: label('purpose', 'judge'), earlier: label('purpose', 'earlier') };
  const links = { cases: 'requests?purpose=subject', measurements: 'performance', packs: 'tasks', judge: 'requests?purpose=judge', earlier: undefined };
  const source = label('tokensSource', data.tokensEstimated ? 'estimated' : 'reported');
  const price = (cost: number | null, tokens: number, judge: boolean) => (cost !== null ? label('tokensSource', 'estimated') : tokens === 0 ? undefined : judge ? t('usage.judgeNoPrices') : t('newRun.noPrices'));
  return (
    <>
      <ReplayNote run={run} />
      {parts.map((x) => {
        const [input, output] = numbers[x.part];
        const silent = x.tokens === 0 && x.requests > 0;
        const link = links[x.part];
        return (
          <section key={x.part} className="stack-sm">
            {(parts.length > 1 || x.part !== 'cases') && <h2 {...hint(t(`usagePartHelp.${x.part}`), names[x.part])}>{names[x.part]}</h2>}
            <div className="tiles" data-testid={`${x.part}-usage`}>
              <Tile label={label('field', 'inputTokens')} hint={countHint(silent ? null : input, 'tokens', t(`partInputHelp.${x.part}`))} value={silent ? '-' : formatCompactCount(input, 'tokens')} note={silent ? t('missing.notRecorded') : source} />
              <Tile label={label('field', 'outputTokens')} hint={countHint(silent ? null : output, 'tokens', t(`partOutputHelp.${x.part}`))} value={silent ? '-' : formatCompactCount(output, 'tokens')} note={silent ? t('missing.notRecorded') : source} />
              <Tile label={label('field', 'requests')} hint={t('hint.partRequests')} value={x.requests === 0 && x.tokens > 0 ? '-' : formatNumber(x.requests)} note={x.requests === 0 && x.tokens > 0 ? t('missing.notRecorded') : x.part === 'cases' ? repeated : undefined} to={link && `/runs/${run.id}/${link}`} />
              {x.part === 'cases' && <Tile label={label('field', 'retries')} hint={t('hint.runRetries')} value={formatNumber(data.retries)} />}
              <Tile label={label('field', 'estimatedCostUsd')} hint={costHint(x.costUsd, t(`partCostHelp.${x.part}`))} value={formatCurrency(x.costUsd)} note={price(x.costUsd, x.tokens, x.part === 'judge')} />
            </div>
          </section>
        );
      })}
      {parts.length > 1 && (
        <section className="stack-sm">
          <h2 {...hint(t('hint.together'), t('usage.together'))}>{t('usage.together')}</h2>
          <div className="tiles" data-testid="total-usage">
            <Tile label={t('newRun.tokens')} hint={countHint(data.totalTokens, 'tokens', t('hint.totalTokens'))} value={formatCompactCount(data.totalTokens, 'tokens')} note={own(true, formatCompactCount(data.totalTokensWithoutJudge, 'tokens'))} />
            <Tile label={label('field', 'requests')} hint={t('hint.totalRequests')} value={formatNumber(data.totalRequests)} note={[own(true, formatNumber(data.totalRequestsWithoutJudge)), data.retries > 0 ? t('run.caseRetriesIncluded', { count: data.retries, value: formatNumber(data.retries) }) : ''].filter(Boolean).join(', ') || undefined} />
            <Tile label={label('field', 'estimatedCostUsd')} hint={costHint(data.totalCostUsd, t('hint.totalCost'))} value={formatCurrency(data.totalCostUsd)} note={[price(data.totalCostUsd, data.totalTokens, total.unknown.every((p) => p === 'judge')), own(data.totalCostWithoutJudgeUsd !== null, formatCurrency(data.totalCostWithoutJudgeUsd))].filter(Boolean).join(', ') || undefined} />
          </div>
        </section>
      )}
      <div className="grid-2">{chart(t('usage.byDimension'), 'dimension', data.byDimension)}{chart(t('usage.byPurpose'), 'purpose', data.byPurpose)}{chart(t('usage.byTemplate'), 'template', data.byTemplate)}</div>
      <TokenKinds run={run} />
    </>
  );
}

/** Cache and reasoning tokens exist only on requests, so they are added up from those. */
function TokenKinds({ run }: Props) {
  const { t, label } = useText();
  const { api } = useSession();
  const { data } = useRemote(useCallback((s: AbortSignal) => readAll((q) => api.runList(run.id, 'requests', q, s), 5000), [api, run.id]));
  if (!data || data.total === 0) return null;
  const sum = (key: 'cachedInputTokens' | 'cacheWriteTokens' | 'reasoningTokens') => { const v = data.objects.map((r) => r[key]).filter((x): x is number => x !== null); return v.length ? v.reduce((a, b) => a + b, 0) : null; };
  return (
    <section className="panel"><h2 {...hint(t('hint.tokenKinds'), t('usage.kinds'))}>{t('usage.kinds')}</h2><p className="muted small">{t('usage.kindsNote', { count: data.objects.length, value: formatNumber(data.objects.length) })}</p>
      <dl className="facts">{(['cachedInputTokens', 'cacheWriteTokens', 'reasoningTokens'] as const).map((k) => <div key={k} {...hint(t(`tokenKindHelp.${k}`), label('field', k))}><dt>{label('field', k)}</dt><dd className="num">{sum(k) === null ? <span className="muted">{t('missing.notReportedByProvider')}</span> : formatCount(sum(k), 'tokens')}</dd></div>)}</dl>
    </section>
  );
}

export function Configuration({ run }: Props) {
  const { t, label } = useText();
  const { api } = useSession();
  const ran = useRanParts();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => readAll((q) => api.runList(run.id, 'settings', q, s), 5000), [api, run.id]));
  return (
    <>
      <section className="panel"><dl className="facts">
        <div {...fieldHint('configurationHash')}><dt>{label('field', 'configurationHash')}</dt><dd>{run.configurationHash ? <span className="row"><CopyableId value={run.configurationHash} short /><Link to={`/runs?configurationHash=${encodeURIComponent(run.configurationHash)}`} data-hint={t('hint.sameConfiguration')}>{t('run.sameConfiguration')}</Link></span> : '-'}</dd></div>
        <div {...hint(t('hint.whatRan'), t('run.whatRan'))}><dt>{t('run.whatRan')}</dt><dd>{ran(run).join(', ') || '-'}</dd></div>
        <div {...fieldHint('profileId')}><dt>{label('field', 'profileId')}</dt><dd>{run.profileId ? <Link to={`/profiles/${run.profileId}`} data-hint={t('hint.viewProfile')}>{run.profileId}</Link> : t('run.noProfile')}</dd></div>
        <div {...fieldHint('seed')}><dt>{label('field', 'seed')}</dt><dd className="num ltr">{run.seed ?? '-'}</dd></div>
        <div {...fieldHint('telemetryLevel')}><dt>{label('field', 'telemetryLevel')}</dt><dd>{label('choice', run.telemetryLevel) || '-'}</dd></div>
        <div {...fieldHint('captureContent')}><dt>{label('field', 'captureContent')}</dt><dd>{t(run.captureContent ? 'common.yes' : 'common.no')}</dd></div>
      </dl></section>
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : <ResolvedTable title={t('newRun.resolved')} settings={data.objects} />}
    </>
  );
}

export function Environment({ run }: Props) {
  const { t, label } = useText();
  const names = ['hardware', 'quantization', 'parameterSize', 'contextTokens', 'executor', 'executorName', 'runnerId', 'machine', 'operatingSystem', 'processor', 'runtime', 'waffleVersion', 'provider', 'endpointHost', 'model', 'servedModel', 'harness', 'judgeModel', 'commandLine', 'queuedUtc', 'startedUtc', 'completedUtc'] as const;
  return (
    <>
      <section className="panel"><h2 {...hint(t('runTabHelp.environment'), t('run.tab.environment'))}>{t('run.tab.environment')}</h2><dl className="facts">{names.map((n) => <div key={n} {...fieldHint(n)}><dt>{label('field', n)}</dt><dd className="wrap-anywhere">{run[n] === null || run[n] === '' ? <span className="muted">{t('missing.notRecorded')}</span> : <FieldValue name={n} value={run[n]} />}</dd></div>)}</dl></section>
      <section className="panel"><h2 {...hint(t('hint.suiteHashes'), label('field', 'suiteHashes'))}>{label('field', 'suiteHashes')}</h2>{Object.keys(run.suiteHashes).length === 0 ? <p className="muted">{t('missing.notRecorded')}</p> : <dl className="pairs">{Object.entries(run.suiteHashes).map(([k, v]) => <div key={k} {...hint(t('hint.suiteHash'), k)}><dt className="ltr">{k}</dt><dd><CopyableId value={v} short /></dd></div>)}</dl>}</section>
    </>
  );
}

export function Raw({ run }: Props) {
  const { t } = useText();
  const { api } = useSession();
  const { notifyError } = useFeedback();
  const [report, setReport] = useState<Record<string, unknown> | null>(null);
  const [busy, setBusy] = useState(false);
  const load = async (download: boolean) => {
    setBusy(true);
    try {
      const value = report ?? (await api.runReport(run.id));
      setReport(value);
      if (download) saveBlob(new Blob([JSON.stringify(value, null, 2)], { type: 'application/json' }), `${run.name}.json`);
    } catch (e) { notifyError(e); } finally { setBusy(false); }
  };
  return (
    <>
      <section className="panel stack-sm"><h2 {...hint(t('hint.report'), t('raw.report'))}>{t('raw.report')}</h2><p className="muted">{t('raw.about')}</p><div className="row"><button type="button" className="btn" disabled={busy || report !== null} data-hint={t('hint.showReport')} onClick={() => void load(false)}><Icon name="eye" />{t('raw.show')}</button><button type="button" className="btn" disabled={busy} data-hint={t('hint.downloadReport')} onClick={() => void load(true)}><Icon name="download" />{t('common.download')}</button></div></section>
      {report && <JsonViewer value={report} title={t('raw.report')} maxHeight={640} />}
      <section className="panel stack-sm"><h2 {...hint(t('hint.runRecord'), t('raw.record'))}>{t('raw.record')}</h2><RecordFields kind="Run" record={run} /></section>
    </>
  );
}
