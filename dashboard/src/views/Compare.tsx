import { useCallback, useState } from 'react';
import { useNavigate, useParams, useSearchParams } from 'react-router-dom';
import Badge from '../components/Badge.tsx';
import { columnsFor, searchFilter, withCell, withTenant, yesNoFilter } from '../components/columns.tsx';
import type { FieldSpec } from '../components/Form.tsx';
import Icon from '../components/Icon.tsx';
import { ResourceForm } from '../components/ResourcePage.tsx';
import DataTable from '../components/DataTable.tsx';
import PageHeader from '../components/PageHeader.tsx';
import { RecordFields } from '../components/RecordInspector.tsx';
import { ErrorState, Loading, Notice } from '../components/States.tsx';
import Tile from '../components/Tile.tsx';
import ScorePlot from '../charts/ScorePlot.tsx';
import type { Comparison, RunMessage } from '../api/types.ts';
import { useFeedback } from '../context/FeedbackContext.tsx';
import { useSession } from '../context/SessionContext.tsx';
import { useChoices } from '../hooks/useChoices.ts';
import { useLiveReload } from '../hooks/useLive.ts';
import { useRemote } from '../hooks/useRemote.ts';
import { splitTenant, useTenantField, useTenantNames } from '../hooks/useTenantField.ts';
import { formatNumber, formatPercent, NO_VALUE } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';
import { sentenceText } from '../utils/messages.ts';

/** One row of the library's comparison report. */
export interface Difference { id: string; baseline: number | null; candidate: number | null; delta: number | null; low: number | null; high: number | null; matchedCases: number; discordant: number; signTestP: number | null; significant: boolean; regression: boolean; improvement: boolean; tooFewCases?: boolean }
interface Report { baselineModel?: string; candidateModel?: string; dimensions?: Difference[]; subDimensions?: Difference[]; unmatchedCases?: string[]; messages?: RunMessage[] }

/** Points, not percent of a percent: 0.8 to 0.9 is +10 points. */
export function pointsText(delta: number | null): string {
  if (delta === null) return NO_VALUE;
  const text = formatNumber(Math.abs(delta) * 100, 1);
  return `${delta > 0 ? '+' : delta < 0 ? '-' : ''}${text}`;
}

/** A probability. Zero would claim a certainty that no test has. */
export function chanceText(p: number | null): string {
  return p !== null && p < 0.001 ? `< ${formatNumber(0.001, 3)}` : formatNumber(p, 3);
}

export default function Compare() {
  const { id } = useParams();
  return id ? <ComparisonPage id={id} /> : <ComparisonList />;
}

function ComparisonList() {
  const { t, label } = useText();
  const { api, can } = useSession();
  const { confirm, notify, notifyError } = useFeedback();
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const [version, setVersion] = useState(0);
  const reload = useCallback(() => setVersion((n) => n + 1), []);
  useLiveReload(['comparison.updated'], reload);
  const admin = can('tenantAdministrator');
  const runs = useChoices('runs');
  const baselines = useChoices('baselines');
  const creating = admin && params.get('new') === '1';
  const setCreating = (open: boolean) => setParams(open ? { new: '1' } : {}, { replace: true });
  const scored = runs.filter((r) => r.overallScore !== null).map((r) => ({ value: r.id, label: r.model ? `${r.name} (${r.model})` : r.name, tenantId: r.tenantId }));
  const nameOf = (runId: string) => runs.find((r) => r.id === runId)?.name ?? runId;
  const create = admin && <button type="button" className="btn btn-primary" onClick={() => setCreating(true)}><Icon name="plus" />{t('compare.new')}</button>;
  const against = params.has('baselineId') ? 'baseline' : 'run';
  const tenantField = useTenantField();
  // A comparison that starts from a run or a baseline belongs to its tenant.
  const tenantOf = runs.find((r) => r.id === params.get('candidateRunId') || r.id === params.get('baselineRunId'))?.tenantId ?? baselines.find((b) => b.id === params.get('baselineId'))?.tenantId;
  const specs: FieldSpec[] = [
    ...(tenantField ? [tenantField] : []),
    { name: 'candidateRunId', label: label('field', 'candidateRunId'), type: 'select', required: true, choices: scored, help: t('compare.candidateHelp') },
    { name: 'against', label: t('compare.against'), type: 'select', required: true, choices: [{ value: 'run', label: t('compare.aRun') }, { value: 'baseline', label: t('compare.aBaseline') }], initial: against },
    { name: 'baselineRunId', label: label('field', 'baselineRunId'), type: 'select', required: true, choices: scored, visible: (v) => v.against === 'run' },
    { name: 'baselineId', label: label('field', 'baselineId'), type: 'select', required: true, choices: baselines.map((b) => ({ value: b.id, label: b.name, tenantId: b.tenantId })), visible: (v) => v.against === 'baseline' },
    { name: 'tolerance', label: label('field', 'tolerance'), type: 'number', required: true, min: 0, max: 1, initial: '0.02', help: t('compare.toleranceHelp') },
    { name: 'name', label: label('field', 'name'), type: 'text', maxLength: 256 },
  ];
  const remove = async (c: Comparison) => {
    if (!(await confirm({ title: t('resource.deleteTitle', { name: c.name }), message: t('resource.deleteBody'), action: t('common.delete'), danger: true }))) return;
    try { await api.remove('comparisons', c.id); notify('success', t('resource.deleted', { name: c.name })); reload(); } catch (e) { notifyError(e); }
  };
  let columns = columnsFor<Comparison>('!name=name', 'result', 'baselineRunId', 'candidateRunId', 'tolerance', 'createdUtc=created');
  columns = withCell(columns, 'result', (c) => <Badge status={c.regression ? 'regressed' : 'ok'} />);
  columns = withCell(columns, 'baselineRunId', (c) => nameOf(c.baselineRunId));
  columns = withCell(columns, 'candidateRunId', (c) => nameOf(c.candidateRunId));
  columns = withTenant(columns, useTenantNames());
  return (
    <>
      <PageHeader page="compare">{create}</PageHeader>
      <DataTable
        id="comparisons" version={version} defaultSort="-createdUtc" columns={columns} load={useCallback((q, s) => api.list('comparisons', q, s), [api])} rowId={(c) => c.id} rowName={(c) => c.name} onOpen={(c) => void navigate(`/compare/${c.id}`)}
        filters={[searchFilter(), yesNoFilter('regression')]}
        actions={(c) => [{ label: t('common.view'), icon: 'eye', onSelect: () => void navigate(`/compare/${c.id}`) }, ...(admin ? [{ label: t('common.delete'), icon: 'close' as const, danger: true, onSelect: () => void remove(c) }] : [])]}
        empty={{ title: t('resource.none', { page: t('nav.compare') }), body: t('about.compare'), action: create, icon: 'compare' }}
      />
      {/* The choices arrive after the page, and the form keeps what it is given first. */}
      {creating && runs.length > 0 && (
        <ResourceForm
          title={t('compare.new')} action={t('compare.create')} specs={specs} onClose={() => setCreating(false)}
          source={{ tenantId: tenantOf, candidateRunId: params.get('candidateRunId') ?? '', baselineRunId: params.get('baselineRunId') ?? '', baselineId: params.get('baselineId') ?? '' }}
          onSave={async (v) => { const { tenantId, rest } = splitTenant(v); const c = await api.create('comparisons', Object.fromEntries(Object.entries(rest).filter(([k]) => k !== 'against')), tenantId); void navigate(`/compare/${c.id}`); }}
        />
      )}
    </>
  );
}

function ComparisonPage({ id }: { id: string }) {
  const { t, label } = useText();
  const { api } = useSession();
  const navigate = useNavigate();
  const runs = useChoices('runs');
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.get('comparisons', id, s), [api, id]));
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  const report = (data.report ?? {}) as Report;
  const dims = report.dimensions ?? [];
  const subs = report.subDimensions ?? [];
  const nameOf = (runId: string) => runs.find((r) => r.id === runId)?.name ?? runId;
  const matched = dims.reduce((n, d) => n + d.matchedCases, 0);
  return (
    <>
      <PageHeader title={data.name} crumbs={[{ label: t('nav.compare'), to: '/compare' }]} summary={<div className="row"><Badge status={data.regression ? 'regressed' : 'ok'} /><span>{t('compare.verdict', { tolerance: formatNumber(data.tolerance * 100, 1) })}</span></div>} />
      {data.warnings.map((w) => <Notice key={w} tone="warning"><span dir="auto">{sentenceText(w, report.messages)}</span></Notice>)}
      <div className="tiles">
        <Tile label={label('field', 'baselineRunId')} value={nameOf(data.baselineRunId)} note={report.baselineModel} to={`/runs/${data.baselineRunId}`} />
        <Tile label={label('field', 'candidateRunId')} value={nameOf(data.candidateRunId)} note={report.candidateModel} to={`/runs/${data.candidateRunId}`} />
        <Tile label={t('compare.regressions')} value={formatNumber(dims.filter((d) => d.regression).length)} />
        <Tile label={t('compare.improvements')} value={formatNumber(dims.filter((d) => d.improvement).length)} />
        <Tile label={t('compare.matched')} value={formatNumber(matched)} note={report.unmatchedCases?.length ? t('compare.unmatched', { count: report.unmatchedCases.length }) : undefined} />
      </div>
      <ScorePlot
        title={t('compare.scores')} note={t('compare.scoresNote')} series={[t('compare.baseline'), t('compare.candidate')]}
        rows={dims.map((d) => ({ key: d.id, name: label('dimension', d.id), entries: [{ score: d.baseline, low: null, high: null }, { score: d.candidate, low: null, high: null }], onPick: () => void navigate(`/runs/${data.candidateRunId}/cases?dimension=${encodeURIComponent(d.id)}`) }))}
      />
      <Differences title={t('compare.byDimension')} rows={dims} group="dimension" />
      {subs.length > 0 && <Differences title={t('compare.bySubDimension')} rows={subs} />}
      {report.unmatchedCases && report.unmatchedCases.length > 0 && <details className="panel"><summary>{t('compare.unmatched', { count: report.unmatchedCases.length })}</summary><ul className="plain ltr">{report.unmatchedCases.slice(0, 500).map((c) => <li key={c}><code>{c}</code></li>)}</ul></details>}
      <details className="panel"><summary>{t('inspector.allFields')}</summary><RecordFields kind="Comparison" record={data} /></details>
    </>
  );
}

function Differences({ title, rows, group }: { title: string; rows: readonly Difference[]; group?: string }) {
  const { t, label } = useText();
  return (
    <section className="table-card" aria-label={title}>
      <div className="table-title"><h2>{title}</h2><span className="muted small">{t('compare.points')}</span></div>
      <div className="table-scroll" tabIndex={0} role="region" aria-label={title}>
        <table className="data">
          <thead><tr><th scope="col">{label('field', group ?? 'subDimension')}</th>{[t('compare.baseline'), t('compare.candidate'), t('compare.difference'), t('compare.interval'), t('compare.matched'), t('compare.changedCases'), t('compare.p')].map((h) => <th key={h} scope="col" className="end">{h}</th>)}<th scope="col">{label('field', 'result')}</th></tr></thead>
          <tbody>{rows.map((d) => (
            <tr key={d.id}>
              <td>{group ? label(group, d.id) : <span className="ltr">{d.id}</span>}</td>
              <td className="end num">{formatPercent(d.baseline)}</td><td className="end num">{formatPercent(d.candidate)}</td><td className="end num"><span className="ltr">{pointsText(d.delta)}</span></td>
              <td className="end num nowrap"><span className="ltr">{d.low === null || d.high === null ? NO_VALUE : `${pointsText(d.low)} ... ${pointsText(d.high)}`}</span></td>
              <td className="end num">{formatNumber(d.matchedCases)}</td><td className="end num">{formatNumber(d.discordant)}</td><td className="end num"><span className="ltr">{chanceText(d.signTestP)}</span></td>
              <td><Badge status={d.regression ? 'regressed' : d.improvement ? 'improved' : d.tooFewCases ? 'tooFewCases' : 'noChange'} />{d.significant && <span className="muted small"> {t('compare.significant')}</span>}</td>
            </tr>
          ))}</tbody>
        </table>
      </div>
    </section>
  );
}
