import { useCallback } from 'react';
import { Link } from 'react-router-dom';
import { ErrorState, Loading } from '../../components/States.tsx';
import Tile from '../../components/Tile.tsx';
import TableScroll from '../../components/TableScroll.tsx';
import type { Run, TaskResult } from '../../api/types.ts';
import { readAll } from '../../api/waffle.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatNumber, formatOf } from '../../i18n/formatters.ts';
import { useText } from '../../i18n/useText.ts';

const OUTCOMES = ['passed', 'failed', 'couldNotRun', 'notGraded'] as const;
type Outcome = (typeof OUTCOMES)[number];
export interface PackResult { name: string; tasks: number; trials: number; outcomes: Record<Outcome, number> }

/** Task results by pack, in the order of their names. */
export function byPack(results: readonly Pick<TaskResult, 'packId' | 'packName' | 'task' | 'outcome'>[]): PackResult[] {
  const packs = new Map<string, { name: string; tasks: Set<string>; trials: number; outcomes: Record<Outcome, number> }>();
  for (const r of results) {
    const key = r.packId ?? r.packName;
    const pack = packs.get(key) ?? { name: r.packName, tasks: new Set<string>(), trials: 0, outcomes: { passed: 0, failed: 0, couldNotRun: 0, notGraded: 0 } };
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
  return <Tile label={t('field.passedPackTrials')} value={formatOf(run.passedPackTrials, run.completedPackTrials)} note={run.completedPackTrials < run.packTrials ? t('packs.done', { done: formatNumber(run.completedPackTrials), total: formatNumber(run.packTrials) }) : undefined} to={`/runs/${run.id}/tasks`} />;
}

/** The outcomes of each pack of a run. */
export default function PackResults({ run }: { run: Run }) {
  const { t, label } = useText();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => { void run.updatedUtc; return readAll((q) => api.runList(run.id, 'tasks', q, s), 10000); }, [api, run.id, run.updatedUtc]));
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  const packs = byPack(data.objects);
  return (
    <section className="table-card">
      <div className="table-title"><h2>{t('packs.results')}</h2><Link className="btn btn-small" to={`/runs/${run.id}/tasks`}>{t('packs.openTasks')}</Link></div>
      {packs.length === 0 ? <p className="muted table-note">{t('packs.none')}</p> : (
        <TableScroll label={t('packs.results')}>
          <table className="data">
            <thead><tr><th>{label('field', 'packName')}</th><th className="end">{label('field', 'taskCount')}</th><th className="end">{label('field', 'trials')}</th>{OUTCOMES.map((o) => <th key={o} className="end">{label('status', o)}</th>)}</tr></thead>
            <tbody>{packs.map((p, i) => <tr key={`${i} ${p.name}`}><td className="wrap-anywhere"><bdi>{p.name}</bdi></td><td className="end num">{formatNumber(p.tasks)}</td><td className="end num">{formatNumber(p.trials)}</td>{OUTCOMES.map((o) => <td key={o} className="end num">{formatNumber(p.outcomes[o])}</td>)}</tr>)}</tbody>
          </table>
        </TableScroll>
      )}
      <p className="muted small table-note">{t('packs.help')}</p>
    </section>
  );
}
