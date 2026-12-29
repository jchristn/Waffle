import { useCallback, useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';
import Badge from '../../components/Badge.tsx';
import Icon from '../../components/Icon.tsx';
import Modal from '../../components/Modal.tsx';
import { ErrorState, Loading, Notice } from '../../components/States.tsx';
import type { Run } from '../../api/types.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatNumber, formatPercent } from '../../i18n/formatters.ts';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { caseTitle } from '../../utils/caseTitle.ts';
import { ratioHint } from './exact.ts';
import { isActive } from './runState.ts';
import { caseStatus } from './standing.ts';

export interface ScorePath { dimension?: string; subDimension?: string; caseId?: string; trialId?: string; checkId?: string }

/** Mean of the values that exist, or null without any. The same rule the scorer uses. */
export function meanOf(values: readonly (number | null)[]): number | null {
  const real = values.filter((v): v is number => v !== null);
  return real.length === 0 ? null : real.reduce((a, b) => a + b, 0) / real.length;
}

/**
 * The calculation of a score, level by level, from the values stored when the run was scored. Each level names its
 * rule, shows what went in, and lets the reader go down one level.
 */
export default function ExplainScore({ run, start = {}, onClose }: { run: Run; start?: ScorePath; onClose: () => void }) {
  const { t, label } = useText();
  const { api } = useSession();
  const [path, setPath] = useState<ScorePath>(start);
  const dims = useRemote(useCallback((s: AbortSignal) => api.runList(run.id, 'dimensions', { maxResults: 1000 }, s), [api, run.id]));
  const subs = useRemote(useCallback((s: AbortSignal) => (path.dimension ? api.runList(run.id, 'subdimensions', { dimension: path.dimension, maxResults: 1000 }, s) : Promise.resolve(null)), [api, run.id, path.dimension]));
  const cases = useRemote(useCallback((s: AbortSignal) => (path.subDimension ? api.runList(run.id, 'cases', { subDimension: path.subDimension, maxResults: 1000 }, s) : Promise.resolve(null)), [api, run.id, path.subDimension]));
  const trials = useRemote(useCallback((s: AbortSignal) => (path.caseId ? api.runList(run.id, 'trials', { caseId: path.caseId, maxResults: 1000 }, s) : Promise.resolve(null)), [api, run.id, path.caseId]));
  const checks = useRemote(useCallback((s: AbortSignal) => (path.trialId ? api.runList(run.id, 'checks', { trialId: path.trialId, maxResults: 1000 }, s) : Promise.resolve(null)), [api, run.id, path.trialId]));

  const dimension = dims.data?.objects.find((d) => d.dimension === path.dimension);
  const sub = subs.data?.objects.find((d) => d.subDimension === path.subDimension);
  const row = cases.data?.objects.find((c) => c.id === path.caseId);
  const trial = trials.data?.objects.find((x) => x.id === path.trialId);
  const scoredCases = cases.data?.objects.filter((c) => c.status === 'graded' && c.score !== null) ?? [];
  const kinds = [...new Set(scoredCases.map((c) => c.kind))];
  const kindMeans = kinds.map((k) => ({ kind: k, count: scoredCases.filter((c) => c.kind === k).length, mean: meanOf(scoredCases.filter((c) => c.kind === k).map((c) => c.score)) }));
  const counted = checks.data?.objects.filter((c) => c.required && c.status !== 'notGraded') ?? [];

  return (
    <Modal title={t('explain.title')} subtitle={t('explain.about')} size="large" onClose={onClose}>
      <Level name={t('explain.overall')} value={run.overallScore} rule={t('explain.overallRule', { count: run.dimensionCount })} state={dims}>
        {dims.data?.objects.map((d) => <Input key={d.id} name={label('dimension', d.dimension)} value={d.score} chosen={d.dimension === path.dimension} onPick={() => setPath({ dimension: d.dimension })} />)}
      </Level>
      {path.dimension && (
        <Level name={label('dimension', path.dimension)} value={dimension?.score ?? null} rule={t('explain.dimensionRule', { count: subs.data?.totalRecords ?? 0 })} state={subs}>
          {subs.data?.objects.map((d) => <Input key={d.id} name={d.subDimension} value={d.score} chosen={d.subDimension === path.subDimension} onPick={() => setPath({ dimension: path.dimension, subDimension: d.subDimension })} />)}
        </Level>
      )}
      {path.subDimension && (
        <Level name={path.subDimension} value={sub?.score ?? null} rule={sub?.calibration ? t('explain.calibrationRule') : t('explain.subRule')} state={cases}>
          {kindMeans.map((k) => <li key={k.kind} className="explain-kind" {...hint(`${label('kindHelp', k.kind)}\n${t('hint.kindMean')}`, label('kind', k.kind))}>{t('explain.kindMean', { kind: label('kind', k.kind), count: k.count, value: formatPercent(k.mean) })}</li>)}
          {cases.data?.objects.map((c) => <Input key={c.id} name={caseTitle(c)} value={c.score} note={c.status === 'graded' ? label('kind', c.kind) : label('status', caseStatus(isActive(run), c))} chosen={c.id === path.caseId} onPick={() => setPath({ dimension: path.dimension, subDimension: path.subDimension, caseId: c.id })} />)}
        </Level>
      )}
      {path.caseId && (
        <Level name={row ? caseTitle(row) : path.caseId} value={row?.score ?? null} rule={t('explain.caseRule', { count: trials.data?.totalRecords ?? 0 })} state={trials}>
          {trials.data?.objects.map((x) => <Input key={x.id} name={t('explain.trial', { number: formatNumber(x.trialNumber) })} value={x.score} note={x.status === 'graded' ? undefined : label('status', x.status)} chosen={x.id === path.trialId} onPick={() => setPath({ ...path, trialId: x.id, checkId: undefined })} />)}
        </Level>
      )}
      {path.trialId && (
        <Level name={t('explain.trial', { number: formatNumber(trial?.trialNumber ?? 0) })} value={trial?.score ?? null} rule={trial?.status === 'error' ? t('explain.errorRule') : t('explain.trialRule', { passed: formatNumber(counted.filter((c) => c.status === 'passed').length), count: counted.length })} state={checks}>
          {checks.data?.objects.map((c) => <li key={c.id} className={c.id === path.checkId ? 'explain-check explain-chosen' : 'explain-check'} {...hint(t('hint.explainCheck'), c.checkKey)}><Badge status={c.status} /><code className="ltr wrap-anywhere">{c.checkKey}</code><span className="muted small">{!c.required ? t('explain.notRequired') : c.status === 'notGraded' ? t('explain.leftOut') : ''}</span></li>)}
          <li><Link to={`/runs/${run.id}/trials/${path.trialId}`} {...hint(t('hint.goTrial'), t('request.openTrial'))} onClick={onClose}>{t('request.openTrial')}</Link></li>
        </Level>
      )}
      <Notice>{t('explain.source')}</Notice>
    </Modal>
  );
}

function Level({ name, value, rule, state, children }: { name: string; value: number | null; rule: string; state: { data: unknown; error: import('../../api/errors.ts').ApiError | null; reload: () => void }; children: ReactNode }) {
  const { t } = useText();
  return (
    <section className="explain-level">
      <header {...hint(ratioHint(value, t('hint.explainLevel')), name)}><h3 className="wrap-anywhere">{name}</h3><strong className="num">{formatPercent(value, 2)}</strong></header>
      <p className="muted small">{rule}</p>
      {state.error ? <ErrorState error={state.error} onRetry={state.reload} /> : !state.data ? <Loading /> : <ul className="explain-inputs">{children}</ul>}
    </section>
  );
}

function Input({ name, value, note, chosen, onPick }: { name: string; value: number | null; note?: string; chosen: boolean; onPick: () => void }) {
  const { t } = useText();
  return <li><button type="button" className={chosen ? 'explain-input explain-chosen' : 'explain-input'} aria-pressed={chosen} {...hint(ratioHint(value, t('hint.explainInput')), name)} onClick={onPick}><span className="wrap-anywhere">{name}</span>{note && <span className="muted small">{note}</span>}<span className="num">{formatPercent(value)}</span><Icon name="next" size={12} /></button></li>;
}
