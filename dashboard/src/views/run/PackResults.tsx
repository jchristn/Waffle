import { useCallback } from 'react';
import { Link } from 'react-router-dom';
import { ErrorState, Loading } from '../../components/States.tsx';
import Tile from '../../components/Tile.tsx';
import LocalTable from '../../components/LocalTable.tsx';
import type { Run, TaskResult } from '../../api/types.ts';
import { readAll } from '../../api/waffle.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatNumber, formatOf } from '../../i18n/formatters.ts';
import { fieldHelp, hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';

const OUTCOMES = ['passed', 'failed', 'couldNotRun', 'notGraded'] as const;
type Outcome = (typeof OUTCOMES)[number];
export interface PackResult { id: string | null; hash: string | null; name: string; tasks: number; trials: number; outcomes: Record<Outcome, number> }

const bare = (hash: string): string => hash.replace(/^sha256:/, '');

/** Task results by pack, in the order of their names. */
export function byPack(results: readonly (Pick<TaskResult, 'packId' | 'packName' | 'task' | 'outcome'> & Partial<Pick<TaskResult, 'packHash'>>)[]): PackResult[] {
  const packs = new Map<string, { id: string | null; hash: string | null; name: string; tasks: Set<string>; trials: number; outcomes: Record<Outcome, number> }>();
  for (const r of results) {
    const key = r.packId ?? r.packName;
    const pack = packs.get(key) ?? { id: r.packId, hash: r.packHash ?? null, name: r.packName, tasks: new Set<string>(), trials: 0, outcomes: { passed: 0, failed: 0, couldNotRun: 0, notGraded: 0 } };
    const outcome = OUTCOMES.find((o) => o === r.outcome) ?? 'notGraded';
    pack.tasks.add(r.task);
    pack.trials += 1;
    pack.outcomes[outcome] += 1;
    packs.set(key, pack);
  }
  return [...packs.values()].map((p) => ({ ...p, tasks: p.tasks.size })).sort((a, b) => a.name.localeCompare(b.name));
}

/** How many trials of the packs passed. It leads to the tasks. */
export function PackTile({ run }: { run: Run }) {
  const { t } = useText();
  return <Tile label={t('field.passedPackTrials')} hint={t('hint.packTile')} value={formatOf(run.passedPackTrials, run.completedPackTrials)} note={run.completedPackTrials < run.packTrials ? t('packs.done', { done: formatNumber(run.completedPackTrials), total: formatNumber(run.packTrials) }) : undefined} to={`/runs/${run.id}/tasks`} />;
}

/** The outcomes of each pack of a run. */
export default function PackResults({ run }: { run: Run }) {
  const { t, label } = useText();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => { void run.updatedUtc; return readAll((q) => api.runList(run.id, 'tasks', q, s), 10000); }, [api, run.id, run.updatedUtc]));
  const ids = [...new Set((data?.objects ?? []).flatMap((x) => (x.packId ? [x.packId] : [])))].sort().join(' ');
  // A pack that was deleted since, or that this person may not read, leaves the column at "Not known".
  const { data: hashes } = useRemote(useCallback(async (s: AbortSignal) => new Map(await Promise.all((ids === '' ? [] : ids.split(' ')).map(async (id): Promise<[string, string | null]> => { try { return [id, (await api.pack(id, s)).packHash]; } catch { return [id, null]; } }))), [api, ids]));
  const filesOf = (p: PackResult): string => { const now = p.id ? hashes?.get(p.id) : null; return !now || !p.hash ? t('packs.filesGone') : bare(now) === bare(p.hash) ? t('packs.filesNow') : t('packs.filesEarlier'); };
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  const packs = byPack(data.objects);
  return (
    <section className="table-card">
      <div className="table-title"><h2 {...hint(t('packs.help'), t('packs.results'))}>{t('packs.results')}</h2><Link className="btn btn-small" to={`/runs/${run.id}/tasks`} data-hint={t('hint.openTasks')}>{t('packs.openTasks')}</Link></div>
      {packs.length === 0 ? <p className="muted table-note">{t('packs.none')}</p> : (
        <LocalTable
          id="packResults" label={t('packs.results')} rows={packs} rowId={(p, i) => `${i} ${p.name}`}
          columns={[
            { key: 'name', label: label('field', 'packName'), help: fieldHelp('packName'), pinned: true, render: (p) => <bdi className="wrap-anywhere">{p.name}</bdi> },
            { key: 'tasks', label: label('field', 'taskCount'), help: t('hint.packTasks'), numeric: true, render: (p) => formatNumber(p.tasks) },
            { key: 'trials', label: label('field', 'trials'), help: t('hint.packTrials'), numeric: true, render: (p) => formatNumber(p.trials) },
            { key: 'files', label: t('packs.files'), help: t('packs.filesHelp'), render: (p) => (hashes ? filesOf(p) : null) },
            ...OUTCOMES.map((o) => ({ key: o, label: label('status', o), help: t(`packOutcomeHelp.${o}`), numeric: true, render: (p: (typeof packs)[number]) => formatNumber(p.outcomes[o]) })),
          ]}
        />
      )}
      <p className="muted small table-note">{t('packs.help')}</p>
    </section>
  );
}
