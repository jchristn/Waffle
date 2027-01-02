import { useRef, useState, type ReactNode } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import type { Action } from '../../components/ActionMenu.tsx';
import { ResourceForm } from '../../components/ResourcePage.tsx';
import type { Judge, Run, RunState } from '../../api/types.ts';
import { ALL } from '../../components/columns.tsx';
import type { RunAction } from '../../api/waffle.ts';
import { useFeedback } from '../../context/FeedbackContext.tsx';
import { useSession } from '../../context/SessionContext.tsx';
import { formatNumber } from '../../i18n/formatters.ts';
import { useText } from '../../i18n/useText.ts';
import { codeText } from '../../utils/messages.ts';
import { useExports } from '../../hooks/useExports.tsx';
import { exportProblem, scoreProblem } from '../../utils/compareRuns.ts';
import { deleteProblem, deleteRuns, failureText, keptReason, namesOf } from './deleteRuns.ts';
import { isActive } from './runState.ts';

export { isActive };
const ALLOWED: Readonly<Record<RunAction, readonly RunState[]>> = { pause: ['queued', 'waitingForRunner', 'running'], resume: ['paused', 'incomplete', 'failed', 'cancelled'], cancel: ['queued', 'waitingForRunner', 'running', 'pausing', 'paused'] };
/** Whether an action is possible now. Imported results have no journal to continue from. */
export const canDo = (run: Pick<Run, 'state' | 'source'>, action: RunAction): boolean => ALLOWED[action].includes(run.state) && !(action === 'resume' && run.source === 'import');

/** What continuing a run would do, when it does not simply go on. Empty for a run without a word about it. */
export function resumeText(run: Pick<Run, 'resume'>): string {
  const reason = run.resume?.reason;
  return reason ? (codeText(reason.code, reason.parameters) ?? reason.text) : '';
}

type Dialog = { kind: 'rename' | 'clone' | 'baseline'; run: Run } | { kind: 'replay'; run: Run; judges: Judge[] };

/** What can be done with a run, for its page and for the list. Render `dialogs` once on the page. */
export function useRunActions(reload: () => void, onDeleted: () => void = reload): { actions: (run: Run) => Action[]; dialogs: ReactNode; exportRuns: ReturnType<typeof useExports>['exportRuns']; removeRuns: (runs: readonly Run[], done: () => void) => Promise<void> } {
  const { t, label } = useText();
  const { api, can } = useSession();
  const { confirm, notify, notifyError } = useFeedback();
  const navigate = useNavigate();
  const [dialog, setDialog] = useState<Dialog | null>(null);
  const admin = can('tenantAdministrator');
  const attempt = async (work: () => Promise<unknown>, after: () => void = reload): Promise<boolean> => { try { await work(); after(); return true; } catch (e) { notifyError(e); return false; } };
  // A second click on Pause would ask for a state that the first one has already left. So an action waits until the run on screen has changed.
  const asked = useRef(new Map<string, string>());
  const [, redraw] = useState(0);
  const moving = (run: Run): boolean => asked.current.get(run.id) === `${run.state} ${run.updatedUtc}`;
  const move = async (run: Run, work: () => Promise<unknown>) => {
    if (moving(run)) return;
    asked.current.set(run.id, `${run.state} ${run.updatedUtc}`);
    redraw((n) => n + 1);
    if (!(await attempt(work))) { asked.current.delete(run.id); redraw((n) => n + 1); }
  };

  const { dialog: exporting, exportRuns } = useExports();
  const removeRuns = async (runs: readonly Run[], done: () => void) => {
    const kept = runs.flatMap((r) => { const reason = keptReason(r); return reason === null ? [] : [{ name: r.name, reason }]; });
    const going = runs.filter((r) => keptReason(r) === null);
    if (going.length === 0) { notify('error', `${t('run.deleteNone')} ${failureText(kept)}`); return; }
    const question = { title: t('run.deleteManyTitle', { count: going.length, value: formatNumber(going.length) }), action: t('run.deleteMany', { count: going.length, value: formatNumber(going.length) }), danger: true };
    const message = [`${namesOf(going.map((r) => r.name))}.`, t(going.length === 1 ? 'run.deleteBody' : 'run.deleteManyBody'), ...(kept.length > 0 ? [`${t('run.deleteKept', { count: kept.length, value: formatNumber(kept.length) })} ${failureText(kept)}`] : [])].join('\n\n');
    if (!(await confirm({ ...question, message }))) return;
    const { deleted, failed } = await deleteRuns(going, (id) => api.remove('runs', id));
    if (deleted > 0) notify('success', t('run.deletedMany', { count: deleted, value: formatNumber(deleted) }));
    if (failed.length > 0) notify('error', `${t('run.notDeleted', { count: failed.length, value: formatNumber(failed.length) })} ${failureText(failed)}`);
    done();
  };
  const actions = (run: Run): Action[] => {
    if (!admin) return [];
    const act = (action: RunAction, icon: 'pause' | 'play' | 'stop'): Action[] => (canDo(run, action) ? [{ label: t(`run.action.${action}`), hint: t(`runActionHelp.${action}`), icon, danger: action === 'cancel', disabled: moving(run) || (action === 'resume' && run.resume?.possible === false), reason: action === 'resume' && run.resume?.possible === false ? resumeText(run) : undefined, onSelect: () => void (async () => {
      if (action === 'resume' && run.resume?.startsOver && !(await confirm({ title: t('run.startOverTitle', { name: run.name }), message: resumeText(run), action: t('run.startOver') }))) return;
      if (action === 'cancel' && !(await confirm({ title: t('run.cancelTitle', { name: run.name }), message: t('run.cancelBody'), action: t('run.action.cancel'), danger: true }))) return;
      await move(run, async () => {
        const { trialsToRepeat } = await api.runAction(run.id, action);
        if (trialsToRepeat) notify('info', t('run.repeating', { value: formatNumber(trialsToRepeat) }));
      });
    })() }] : []);
    const finished = !isActive(run);
    return [
      ...act('pause', 'pause'), ...act('resume', 'play'), ...act('cancel', 'stop'),
      { label: t('run.action.rename'), hint: t('runActionHelp.rename'), icon: 'sliders', onSelect: () => setDialog({ kind: 'rename', run }) },
      { label: t('run.action.clone'), hint: t('runActionHelp.clone'), icon: 'copy', disabled: run.source !== 'server', onSelect: () => setDialog({ kind: 'clone', run }) },
      { label: t('run.action.duplicate'), hint: t('runActionHelp.duplicate'), icon: 'plus', disabled: run.source !== 'server', onSelect: () => void navigate(`/runs/new?from=${encodeURIComponent(run.id)}`) },
      { label: t('run.action.replay'), hint: t('runActionHelp.replay'), icon: 'scale', disabled: !finished, reason: finished && run.replayBlockedBy ? label('replayProblem', run.replayBlockedBy) : undefined, onSelect: () => void attempt(async () => setDialog({ kind: 'replay', run, judges: (await api.list('judges', { ...ALL, tenantId: run.tenantId })).objects.filter((j) => j.active) }), () => undefined) },
      { label: t(run.pinned ? 'run.action.unpin' : 'run.action.pin'), hint: t(run.pinned ? 'runActionHelp.unpin' : 'runActionHelp.pin'), icon: 'pin', onSelect: () => void attempt(() => api.pinRun(run.id, !run.pinned)) },
      { label: t('run.action.baseline'), hint: t('runActionHelp.baseline'), icon: 'flag', reason: scoreProblem(run) ?? undefined, onSelect: () => setDialog({ kind: 'baseline', run }) },
      { label: t('run.action.compare'), hint: t('runActionHelp.compare'), icon: 'compare', reason: scoreProblem(run) ?? undefined, onSelect: () => void navigate(`/compare?new=1&candidateRunId=${run.id}`) },
      { label: t('run.action.export'), hint: t('runActionHelp.export'), icon: 'download', disabled: !finished, reason: finished ? exportProblem([run]) ?? undefined : undefined, onSelect: () => exportRuns([run]) },
      { label: t('run.action.publish'), hint: t('runActionHelp.publish'), icon: 'upload', disabled: !finished, onSelect: () => void attempt(async () => {
        const res = await api.publishRun(run.id, {});
        if (res.published) notify('success', t('run.published', { url: res.publicUrl ?? res.endpoint }));
        else notify('error', res.error ?? 'Publish failed.');
      }, () => undefined) },
      { label: t('common.delete'), hint: t('runActionHelp.delete'), icon: 'close', danger: true, reason: keptReason(run) ?? undefined, onSelect: () => void (async () => {
        if (await confirm({ title: t('resource.deleteTitle', { name: run.name }), message: t('run.deleteBody'), action: t('common.delete'), danger: true })) {
          try { await api.remove('runs', run.id); onDeleted(); } catch (e) { notify('error', deleteProblem(e)); }
        }
      })() },
    ];
  };

  const close = () => setDialog(null);
  const name = (required: boolean, about: string) => ({ name: 'name', label: label('field', 'name'), hint: about, type: 'text' as const, required, maxLength: 256 });
  const go = (run: Run) => { close(); void navigate(`/runs/${run.id}/live`); };
  let dialogs: ReactNode = null;
  if (dialog?.kind === 'rename') {
    dialogs = <ResourceForm title={t('run.action.rename')} source={{ name: dialog.run.name, hardware: dialog.run.hardware, labels: dialog.run.labels }} onClose={close} specs={[name(true, t('hint.runName')), { name: 'hardware', label: label('field', 'hardware'), type: 'text', maxLength: 128, placeholder: 'NVIDIA GB10', hint: t('fieldHelp.hardware') }, { name: 'labels', label: label('field', 'labels'), type: 'pairs', maxLength: 8000, help: t('form.pairsHelp') }]} onSave={async (v) => { await api.updateRun(dialog.run.id, { ...v, hardware: (v.hardware as string | null) ?? '' }); close(); reload(); }} />;
  } else if (dialog?.kind === 'clone') {
    dialogs = <ResourceForm title={t('run.action.clone')} source={{ name: t('resource.copyOf', { name: dialog.run.name }).slice(0, 256) }} action={t('newRun.start')} onClose={close} specs={[name(false, t('hint.runName'))]} onSave={async (v) => go(await api.cloneRun(dialog.run.id, v))}
      // The dialog has only a name, so another subject or judge is chosen on the page for that.
      remedy={(e) => (e.code === 'validationFailed' && dialog.run.source === 'server' ? <p><Link to={`/runs/new?from=${encodeURIComponent(dialog.run.id)}`} data-hint={t('runActionHelp.duplicate')}>{t('run.action.duplicate')}</Link></p> : null)} />;
  } else if (dialog?.kind === 'baseline') {
    dialogs = <ResourceForm title={t('run.action.baseline')} source={{ name: dialog.run.name.slice(0, 128) }} onClose={close} specs={[{ ...name(true, t('hint.baselineName')), maxLength: 128 }]} onSave={async (v) => { await api.create('baselines', { ...v, runId: dialog.run.id }, dialog.run.tenantId); close(); notify('success', t('resource.saved')); }} />;
  } else if (dialog?.kind === 'replay') {
    dialogs = <ResourceForm title={t('run.action.replay')} source={null} action={t('newRun.start')} onClose={close} note={<p className="muted">{t('run.replayAbout')}</p>} specs={[{ name: 'judgeId', label: label('field', 'judgeId'), hint: t('hint.replayJudge'), type: 'select', required: true, choices: dialog.judges.map((j) => ({ value: j.id, label: j.name })) }, name(false, t('hint.runName'))]} onSave={async (v) => go(await api.replayRun(dialog.run.id, v))} />;
  }
  return { actions, dialogs: <>{dialogs}{exporting}</>, exportRuns, removeRuns };
}
