import { useCallback, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import Badge, { Tag } from '../../components/Badge.tsx';
import type { Action } from '../../components/ActionMenu.tsx';
import ActionMenu from '../../components/ActionMenu.tsx';
import Icon from '../../components/Icon.tsx';
import LocalTable, { type LocalColumn } from '../../components/LocalTable.tsx';
import PageHeader from '../../components/PageHeader.tsx';
import { ErrorState, Loading, Notice } from '../../components/States.tsx';
import type { PackDetail, PackTaskDetail } from '../../api/types.ts';
import { useFeedback } from '../../context/FeedbackContext.tsx';
import { useSession } from '../../context/SessionContext.tsx';
import { useLiveReload } from '../../hooks/useLive.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatDuration, formatNumber } from '../../i18n/formatters.ts';
import { fieldHelp, hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { saveBlob } from '../../utils/save.ts';
import { Some } from '../tests/parts.tsx';
import { IconButton, moved } from '../tests/editor/inputs.tsx';
import { PackFilesContext, packAddress, taskAddress, usePackReader } from './packFiles.ts';
import PackForm from './PackForm.tsx';
import { packProblemText } from './packProblem.ts';
import { Approvals, checkName, Commands, FolderFiles, PackFileCard, ProgramCards } from './parts.tsx';

/** Asks, then deletes a task with the files that nothing else uses. The answer says whether it is gone. */
export function useDeleteTask(): (x: PackTaskDetail) => Promise<boolean> {
  const { t } = useText();
  const { api } = useSession();
  const { confirm, notify, notifyError } = useFeedback();
  return useCallback(async (x) => {
    const name = x.task.title || x.id;
    if (!(await confirm({ title: t('tests.deleteTitle', { name }), message: t('packText.deleteTask'), action: t('common.delete'), danger: true }))) return false;
    try { await api.removePackTask(x.packId, x.id, x.packHash, true); notify('success', t('resource.deleted', { name })); return true; } catch (e) { notifyError(e); return false; }
  }, [api, confirm, notify, notifyError, t]);
}

/** Problems of a pack or a task that is stored. */
export function Problems({ title, list }: { title: string; list: readonly PackTaskDetail['problems'][number][] }) {
  return list.length === 0 ? null : <Notice tone="danger"><strong>{title}</strong><ul>{list.map((p, i) => <li key={i} dir="auto">{packProblemText(p)}</li>)}</ul></Notice>;
}

/** A pack for people: its tasks, what runs on the computer of the runner, and its files. */
export default function PackPage({ id }: { id: string }) {
  const { t } = useText();
  const { api, can } = useSession();
  const { confirm, notify, notifyError } = useFeedback();
  const navigate = useNavigate();
  const [copying, setCopying] = useState(false);
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.pack(id, s), [api, id]));
  useLiveReload(['pack.updated', 'runner.updated'], reload);
  const reader = usePackReader(data);
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  const admin = can('tenantAdministrator'), own = admin && data.editable;
  const { pack } = data;
  const remove = async () => {
    if (!(await confirm({ title: t('resource.deleteTitle', { name: data.name }), message: t('resource.deleteBody'), action: t('common.delete'), danger: true }))) return;
    try { await api.remove('packs', id); notify('success', t('resource.deleted', { name: data.name })); void navigate('/packs'); } catch (e) { notifyError(e); }
  };
  const variables = Object.entries(pack.environment ?? {}), fixture = pack.fixture?.path;
  return (
    <PackFilesContext.Provider value={reader}>
      <PageHeader title={data.name} summary={(data.description || pack.description) && <p dir="auto">{data.description || pack.description}</p>} crumbs={[{ label: t('nav.packs'), to: '/packs' }]}>
        <button type="button" className="btn" {...hint(t('packHint.download'), t('common.download'))} onClick={() => void api.packArchive(id).then((b) => saveBlob(b, `${data.name}.zip`), notifyError)}><Icon name="download" />{t('common.download')}</button>
        {admin && !data.builtIn && <button type="button" className="btn" {...hint(t('hint.deleteRecord'), t('common.delete'))} onClick={() => void remove()}><Icon name="trash" />{t('common.delete')}</button>}
        {admin && <button type="button" className={own ? 'btn' : 'btn btn-primary'} {...hint(t('packHint.copy'), t('tests.copy'))} onClick={() => setCopying(true)}><Icon name="copy" />{t('tests.copy')}</button>}
        {own && <Link className="btn" to={`${packAddress(id)}/edit`} {...hint(t('packHint.edit'), t('packText.edit'))}><Icon name="edit" />{t('packText.edit')}</Link>}
        {own && <Link className="btn btn-primary" to={`${packAddress(id)}/tasks/new`} {...hint(t('packHint.newTask'), t('packText.newTask'))}><Icon name="plus" />{t('packText.newTask')}</Link>}
      </PageHeader>
      <div className="row test-facts-row">
        <Tag help={t(data.builtIn ? 'packHint.builtIn' : 'packHint.own')}>{t(data.builtIn ? 'testOrigin.builtIn' : 'testOrigin.own')}</Tag>
        <Tag help={t('packHint.version')}>{t('packText.version', { version: formatNumber(data.version) })}</Tag>
        {pack.domain && <Tag help={t('packHint.domain')}>{pack.domain}</Tag>}
        {!data.valid && <Badge status="invalid" help={t('hint.suiteValid')} />}
      </div>
      {admin && data.editBlock && <Notice>{t(`editBlock.${data.editBlock}`)}</Notice>}
      <Problems title={t('packText.hasProblems')} list={data.problems} />
      <Tasks pack={data} own={own} admin={admin} onChanged={reload} />
      <section className="panel stack-sm">
        <h2 {...hint(t('packHint.runs'), t('packText.runs'))}>{t('packText.runs')}</h2>
        <p className="muted small">{t('packText.runsHelp')}</p>
        {data.valid && <Approvals list={data.approvals} />}
        {data.commands.length === 0 ? <p className="muted">{t('packText.noCommands')}</p> : <Some list={data.commands}>{(shown) => <ul className="call-list" data-commands="">{shown.map((c, i) => <li key={i} className="call-card"><code className="command-line ltr" data-command="">{c}</code></li>)}</ul>}</Some>}
        {(pack.toolchain ?? []).length > 0 && <><h3 {...hint(t('packHint.programs'), t('packPart.programs'))}>{t('packPart.programs')}</h3><ProgramCards list={pack.toolchain!} /></>}
        {variables.length > 0 && <><h3 {...hint(t('packHint.variables'), t('packPart.variables'))}>{t('packPart.variables')}</h3><dl className="value-group">{variables.map(([k, v]) => <div key={k} {...hint(t('packHint.variables'), k)}><dt><bdi className="mono">{k}</bdi></dt><dd><bdi className="mono wrap-anywhere">{v || t('tests.emptyText')}</bdi></dd></div>)}</dl></>}
        {(['build', 'test'] as const).map((x) => (pack.checks?.[x] ?? []).length > 0 && <div key={x} className="stack-sm"><h3 {...hint(t(`packHint.${x}`), t(`packField.${x}`))}>{t(`packField.${x}`)}</h3><Commands list={pack.checks![x]!} /></div>)}
      </section>
      <section className="panel stack-sm">
        <h2 {...hint(t('packHint.fixture'), t('packPart.fixture'))}>{t('packPart.fixture')}</h2>
        <p className="muted small">{t('packPartHelp.fixture')}</p>
        {fixture ? <FolderFiles folder={fixture} /> : <p className="muted">{t('packText.noFiles')}</p>}
      </section>
      <details className="panel">
        <summary {...hint(t('packHint.allFiles'), t('packPart.files'))}>{t('packText.allFiles', { total: formatNumber(data.files.length) })}</summary>
        <div className="stack-sm">{(pack.verdicts ?? []).length > 0 && <p className="small">{t('packPart.verdicts')}: {pack.verdicts!.map((v) => <Tag key={v} mono help={t('packHint.verdicts')}>{v}</Tag>)}</p>}<Some list={data.files} first={30}>{(shown) => <>{shown.map((f) => <PackFileCard key={f.id} path={f.path} />)}</>}</Some></div>
      </details>
      {copying && <PackForm copyOf={data} onClose={() => setCopying(false)} onDone={(p) => void navigate(packAddress(p.id))} />}
    </PackFilesContext.Provider>
  );
}

function Tasks({ pack, own, admin, onChanged }: { pack: PackDetail; own: boolean; admin: boolean; onChanged: () => void }) {
  const { t, label } = useText();
  const { api } = useSession();
  const { notify, notifyError } = useFeedback();
  const navigate = useNavigate();
  const remove = useDeleteTask();
  const [busy, setBusy] = useState(false);
  const count = pack.tasks.length;
  const send = async (work: () => Promise<unknown>) => { setBusy(true); try { await work(); onChanged(); } catch (e) { notifyError(e); onChanged(); } finally { setBusy(false); } };
  const move = (from: number, to: number) => void send(() => api.updatePack(pack.id, { packHash: pack.packHash, taskOrder: moved(pack.tasks.map((x) => x.id), from, to) }));
  const actions = (x: PackTaskDetail): Action[] => [
    { label: t('common.view'), hint: t('packHint.openTask'), icon: 'eye', onSelect: () => void navigate(taskAddress(pack.id, x.id)) },
    ...(admin && x.editable ? [
      { label: t('common.edit'), hint: t('packHint.editTask'), icon: 'edit' as const, onSelect: () => void navigate(`${taskAddress(pack.id, x.id)}/edit`) },
      { label: t('packText.copyTask'), hint: t('packHint.copyTask'), icon: 'copy' as const, onSelect: () => void send(async () => { const made = await api.copyPackTask(pack.id, x.id, { packHash: pack.packHash, title: t('testEdit.titleCopy', { name: x.task.title ?? x.id }) }); notify('success', t('resource.saved')); void navigate(`${taskAddress(pack.id, made.id)}/edit`); }) },
    ] : []),
    ...(own ? [{ label: t('common.delete'), hint: t('packHint.deleteTask'), icon: 'trash' as const, danger: true, onSelect: () => void remove(x).then((gone) => { if (gone) onChanged(); }) }] : []),
  ];
  const columns: LocalColumn<PackTaskDetail>[] = [
    { key: 'title', label: t('packField.title'), help: t('packHint.openTask'), pinned: true, render: (x) => (x.id === '' ? <span dir="auto">{x.task.title || '-'}</span> : <Link to={taskAddress(pack.id, x.id)} {...hint(t('packHint.openTask'), x.task.title ?? x.id)}><bdi>{x.task.title || x.id}</bdi></Link>) },
    { key: 'check', label: t('packPart.check'), help: t('packHint.check'), hint: (x) => (x.task.grader?.type ? t(`packCheckAbout.${x.task.grader.type}`) : ''), render: (x) => checkName(t, x.task.grader?.type ?? null) },
    ...(pack.valid ? [] : [{ key: 'problems', label: t('packText.state'), help: t('packText.hasProblems'), render: (x: PackTaskDetail) => <Badge status={x.problems.length === 0 ? 'valid' : 'invalid'} /> }]),
    { key: 'time', label: t('packField.timeout'), help: t('packHint.timeout'), numeric: true, render: (x) => (x.task.timeoutSeconds === null ? <span className="muted">{t('packText.runLimit')}</span> : formatDuration(x.task.timeoutSeconds * 1000)) },
    { key: 'files', label: t('files.title'), help: t('packHint.taskFiles'), numeric: true, render: (x) => formatNumber(x.files.length) },
    { key: 'id', label: label('field', 'id'), help: fieldHelp('task') || t('packHint.taskId'), hidden: true, render: (x) => <bdi className="mono">{x.id}</bdi> },
    { key: 'difficulty', label: t('packField.difficulty'), help: t('packHint.difficulty'), hidden: true, render: (x) => <bdi>{x.task.difficulty || '-'}</bdi> },
    ...(admin ? [{ key: 'actions', label: t('table.actions'), help: t('hint.rowActions'), render: (x: PackTaskDetail) => (
      <div className="row-tight">{own && count > 1 && x.id !== '' && <><IconButton icon="up" label={t('testEdit.up', { name: x.task.title ?? x.id })} about={t('packHint.up')} disabled={busy || x.index === 0} onClick={() => move(x.index, x.index - 1)} /><IconButton icon="down" label={t('testEdit.down', { name: x.task.title ?? x.id })} about={t('packHint.down')} disabled={busy || x.index === count - 1} onClick={() => move(x.index, x.index + 1)} /></>}<ActionMenu actions={actions(x)} name={x.id} /></div>
    ) }] : []),
  ];
  return (
    <section className="table-card">
      <div className="table-title"><h2 {...hint(t('packHint.tasks'), t('packText.tasks'))}>{t('packText.tasks')}</h2></div>
      <LocalTable id="packTasks" label={t('packText.tasks')} rows={pack.tasks} rowId={(x) => `${x.index} ${x.id}`} columns={columns} empty={t('packText.noTasks')} />
    </section>
  );
}
