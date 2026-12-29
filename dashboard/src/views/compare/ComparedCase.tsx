import { useCallback, useMemo, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import Badge from '../../components/Badge.tsx';
import Icon from '../../components/Icon.tsx';
import PageHeader from '../../components/PageHeader.tsx';
import { Empty, ErrorState, Loading, Notice } from '../../components/States.tsx';
import type { Trial } from '../../api/types.ts';
import { readAll } from '../../api/waffle.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatNumber, formatPercent } from '../../i18n/formatters.ts';
import { fieldHelp, hint } from '../../i18n/hints.ts';
import { dimensionText, labelFor, useText } from '../../i18n/useText.ts';
import { caseTitle } from '../../utils/caseTitle.ts';
import { trialStatus } from '../../utils/verdict.ts';
import { Conversation, type TrialRecords } from '../TrialPage.tsx';
import { caseAddress } from './ChangedCases.tsx';
import { ratioHint } from '../run/exact.ts';
import { firstDifferent, pointsText, type ComparisonReport } from './report.ts';

const LIMIT = 5000;

/** One case of a comparison: what each run answered, side by side, and the checks that decided its score. */
export default function ComparedCase() {
  const { id = '' } = useParams();
  const { t, label } = useText();
  const { api } = useSession();
  const [params, setParams] = useSearchParams();
  const key = params.get('key') ?? '';
  const comparison = useRemote(useCallback((s: AbortSignal) => api.get('comparisons', id, s), [api, id]));
  const { baselineRunId, candidateRunId } = comparison.data ?? {};
  const sides = useRemote(useMemo(() => (!baselineRunId || !candidateRunId || key === '' ? null : async (s: AbortSignal) => {
    const [baseline, candidate, baselineTrials, candidateTrials] = await Promise.all([
      api.get('runs', baselineRunId, s), api.get('runs', candidateRunId, s),
      api.runList(baselineRunId, 'trials', { caseKey: key, maxResults: 1000 }, s), api.runList(candidateRunId, 'trials', { caseKey: key, maxResults: 1000 }, s),
    ]);
    return { baseline, candidate, baselineTrials: baselineTrials.objects, candidateTrials: candidateTrials.objects };
  }), [api, baselineRunId, candidateRunId, key]));

  const failed = comparison.error ?? sides.error;
  if (failed && !(comparison.data && sides.data)) return <ErrorState error={failed} onRetry={() => { comparison.reload(); sides.reload(); }} />;
  if (!comparison.data || (key !== '' && !sides.data)) return <Loading />;
  const report = (comparison.data.report ?? {}) as ComparisonReport;
  const changed = report.changedCases ?? [];
  const at = changed.findIndex((c) => c.caseId === key);
  const row = changed[at];
  const crumbs = [{ label: t('nav.compare'), to: '/compare' }, { label: comparison.data.name, to: `/compare/${id}` }];
  const data = sides.data;
  if (!data || data.baselineTrials.length + data.candidateTrials.length === 0) return <><PageHeader title={key || t('compare.changedCases')} crumbs={crumbs} summary="" /><Empty title={t('compare.noCase')} icon="search" action={<Link className="btn" data-hint={t('hint.openComparison')} to={`/compare/${id}`}>{t('compare.back')}</Link>} /></>;
  const numbers = [...new Set([...data.baselineTrials, ...data.candidateTrials].map((x) => x.trialNumber))].sort((a, b) => a - b);
  const asked = Number(params.get('trial'));
  const number = numbers.includes(asked) ? asked : firstDifferent(data.baselineTrials, data.candidateTrials);
  const choose = (n: number) => setParams((old) => { const next = new URLSearchParams(old); next.set('trial', String(n)); return next; }, { replace: true });
  const any = data.baselineTrials[0] ?? data.candidateTrials[0]!;
  const step = (offset: number, text: string, icon: 'prev' | 'next') => { const to = at < 0 ? undefined : changed[at + offset]; return to && <Link className="btn" {...hint(t(offset < 0 ? 'hint.previousCase' : 'hint.nextCase'), to.caseId)} to={caseAddress(id, to.caseId)}><Icon name={icon} />{text}</Link>; };
  return (
    <>
      <PageHeader title={caseTitle(any)} crumbs={crumbs} summary={<div className="row"><span {...hint(t('hint.caseDimension'), dimensionText(any.dimension))}>{dimensionText(any.dimension)}</span><code className="ltr" {...hint(fieldHelp('subDimension'), any.subDimension)}>{any.subDimension}</code>{row && <span {...hint(label('kindHelp', row.kind), label('kind', row.kind))}>{label('kind', row.kind)}</span>}{row && <span {...hint(t('hint.caseDifference'), t('compare.difference'))}>{t('compare.difference')}: <span className="num">{t('compare.pointsValue', { value: `\u2066${pointsText(row.candidate - row.baseline)}\u2069` })}</span></span>}</div>}>
        {step(-1, t('compare.previousCase'), 'prev')}{step(1, t('compare.nextCase'), 'next')}
      </PageHeader>
      {numbers.length > 1 && (
        <div className="row" {...hint(t('hint.comparedTrial'), label('field', 'trialNumber'))}><span className="small" id="compared-trial">{label('field', 'trialNumber')}</span>
          <div className="segmented" role="group" aria-labelledby="compared-trial">{numbers.map((n) => <button key={n} type="button" aria-pressed={n === number} onClick={() => choose(n)}>{formatNumber(n)}</button>)}</div>
        </div>
      )}
      <div className="trial-split" data-testid="compared">
        <Side side="baseline" title={t('compare.baseline')} run={data.baseline} score={row?.baseline} trial={data.baselineTrials.find((x) => x.trialNumber === number)} />
        <Side side="candidate" title={t('compare.candidate')} run={data.candidate} score={row?.candidate} trial={data.candidateTrials.find((x) => x.trialNumber === number)} />
      </div>
    </>
  );
}

function Side({ side, title, run, score, trial }: { side: 'baseline' | 'candidate'; title: string; run: { id: string; name: string; model: string | null }; score?: number; trial?: Trial }) {
  const { t } = useText();
  return (
    <section className="stack" aria-label={`${title}: ${run.name}`}>
      <header className="panel stack-sm">
        <h2 {...hint(t(side === 'baseline' ? 'hint.baselineTile' : 'hint.candidateTile'), title)}>{title}</h2>
        <Link to={`/runs/${run.id}`} data-hint={t('hint.openRun')} className="wrap-anywhere"><bdi>{run.name}</bdi></Link>
        {run.model && <code className="ltr muted small wrap-anywhere" {...hint(fieldHelp('model'), run.model)}>{run.model}</code>}
        {score !== undefined && <p className="small" {...hint(ratioHint(score, t('hint.caseScore')), t('compare.caseScore'))}>{t('compare.caseScore')}: <b className="num">{formatPercent(score)}</b></p>}
        {trial ? <div className="row"><Badge status={trialStatus(trial)} /><b className="num" {...hint(ratioHint(trial.score, t('hint.trialScore')), labelFor('field', 'score'))}>{trial.status === 'graded' ? formatPercent(trial.score) : ''}</b><Link to={`/runs/${run.id}/trials/${trial.id}`} data-hint={t('hint.goTrial')}>{t('request.openTrial')}</Link></div> : <p className="muted">{t('compare.noTrial')}</p>}
      </header>
      {trial?.errorClass && <Notice tone="danger">{labelFor('errorClass', trial.errorClass)}</Notice>}
      {trial && <Reply key={trial.id} runId={run.id} trialId={trial.id} />}
    </section>
  );
}

function Reply({ runId, trialId }: { runId: string; trialId: string }) {
  const { t, label } = useText();
  const { api } = useSession();
  const [selected, setSelected] = useState<string | null>(null);
  const { data, error, reload } = useRemote(useCallback(async (s: AbortSignal): Promise<TrialRecords> => {
    const all = async <K extends 'sessions' | 'turns' | 'tool-calls' | 'checks'>(kind: K) => (await readAll((p) => api.runList(runId, kind, { ...p, trialId }, s), LIMIT)).objects;
    const [sessions, turns, tools, checks] = await Promise.all([all('sessions'), all('turns'), all('tool-calls'), all('checks')]);
    return { timeline: [], sessions, turns, requests: [], attempts: [], tools, commands: [], files: [], checks, votes: [] };
  }, [api, runId, trialId]));
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  return (
    <>
      <Conversation records={data} selected={selected} turn={null} onSelect={setSelected} />
      <section className="panel stack-sm">
        <h3 {...hint(t('hint.checks'), t('trial.checks'))}>{t('trial.checks')}</h3>
        {data.checks.length === 0 && <p className="muted">{t('table.none')}</p>}
        {data.checks.map((c) => (
          <article key={c.id} className="check-card">
            <header className="row"><Badge status={c.status} /><code className="ltr wrap-anywhere" {...hint(fieldHelp('checkKey'), c.checkKey)}>{c.checkKey}</code>{!c.required && <span className="muted small" data-hint={t('hint.notRequired')}>{t('explain.notRequired')}</span>}</header>
            {c.contentWithheld ? <p className="muted small">{t('missing.withheld')}</p> : (
              <>
                {c.evidence && <p className="pre-line wrap-anywhere" dir="auto" {...hint(fieldHelp('evidence'), label('field', 'evidence'))}>{c.evidence}</p>}
                {c.status === 'failed' && c.expected !== null && <p className="small wrap-anywhere" {...hint(fieldHelp('expected'), label('field', 'expected'))}>{label('field', 'expected')}: <span dir="auto">{c.expected}</span></p>}
              </>
            )}
          </article>
        ))}
      </section>
    </>
  );
}
