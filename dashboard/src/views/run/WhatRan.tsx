import { Tag } from '../../components/Badge.tsx';
import { selectionText } from '../../components/FieldValue.tsx';
import type { Run } from '../../api/types.ts';
import { formatNumber, formatOf } from '../../i18n/formatters.ts';
import { useText } from '../../i18n/useText.ts';
import { hasCases } from '../../utils/compareRuns.ts';

const SHOWN = 3;

/** What a run did: its selection when it has cases, and its other steps. A selection without cases was never used. */
export function useRanParts(): (run: Pick<Run, 'selection' | 'steps'>) => string[] {
  const { label } = useText();
  return (run) => [...(hasCases(run) ? run.selection.map(selectionText) : []), ...run.steps.filter((s) => s !== 'behavior').map((s) => label('step', s))];
}

export function RanCell({ run }: { run: Pick<Run, 'selection' | 'steps'> }) {
  const parts = useRanParts()(run);
  if (parts.length === 0) return <span className="muted">-</span>;
  // The other steps are never among those left out, because they tell runs apart.
  const last = run.steps.filter((s) => s !== 'behavior').length;
  const first = parts.slice(0, parts.length - last), shown = first.slice(0, SHOWN);
  return <span className="tags">{shown.map((p) => <Tag key={p}>{p}</Tag>)}{first.length > shown.length && <span className="muted small">+{formatNumber(first.length - shown.length)}</span>}{parts.slice(parts.length - last).map((p) => <Tag key={p}>{p}</Tag>)}</span>;
}

/** Finished and planned work: trials of the cases, tasks of packs, or both in two lines. */
export function DoneCell({ run }: { run: Pick<Run, 'steps' | 'completedTrials' | 'trialCount' | 'completedPackTrials' | 'packTrials'> }) {
  const { t } = useText();
  const tasks = run.packTrials > 0 ? formatOf(run.completedPackTrials, run.packTrials) : null;
  if (!hasCases(run)) return tasks ?? <span className="muted">-</span>;
  const cases = formatOf(run.completedTrials, run.trialCount);
  return tasks === null ? cases : <span className="with-part">{cases}<br /><span className="muted small">{t('run.ofTasks', { value: tasks })}</span></span>;
}
