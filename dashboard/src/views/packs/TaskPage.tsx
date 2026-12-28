import { useCallback } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { Tag } from '../../components/Badge.tsx';
import Icon from '../../components/Icon.tsx';
import PageHeader from '../../components/PageHeader.tsx';
import { Empty, ErrorState, Loading, Notice } from '../../components/States.tsx';
import type { PackDetail, PackTaskDetail } from '../../api/types.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useLiveReload } from '../../hooks/useLive.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatDuration } from '../../i18n/formatters.ts';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { ModelText } from '../tests/parts.tsx';
import { PackFilesContext, packAddress, taskAddress, useFileText, usePackFiles, usePackReader } from './packFiles.ts';
import { Problems, useDeleteTask } from './PackPage.tsx';
import { Approvals, CheckView, FolderFiles, PackFileCard, ProgramCards } from './parts.tsx';

export default function TaskPage() {
  const { id = '', taskId = '' } = useParams();
  const { t } = useText();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.pack(id, s), [api, id]));
  useLiveReload(['pack.updated', 'runner.updated'], reload);
  const reader = usePackReader(data);
  if (error && !data) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  const task = data.tasks.find((x) => x.id === taskId);
  if (!task) return <Empty title={t('error.notFound')} action={<Link className="btn" to={packAddress(id)} data-hint={t('hint.crumb', { name: data.name })}>{data.name}</Link>} />;
  return <PackFilesContext.Provider value={reader}><Shown pack={data} task={task} /></PackFilesContext.Provider>;
}

/** Everything about one task: on the left what the agent gets, on the right how its work is checked. */
function Shown({ pack, task: x }: { pack: PackDetail; task: PackTaskDetail }) {
  const { t } = useText();
  const { can } = useSession();
  const navigate = useNavigate();
  const remove = useDeleteTask();
  const { task } = x, admin = can('tenantAdministrator'), fixture = pack.pack.fixture?.path ?? null;
  const programs = (pack.pack.toolchain ?? []).filter((p) => task.toolchain === null || task.toolchain.includes(p.name ?? ''));
  const facts: [string, string][] = [['taskId', x.id], ...(task.difficulty ? [['difficulty', task.difficulty] as [string, string]] : []), ...Object.entries(task.labels ?? {}).map(([k, v]): [string, string] => [k, v])];
  return (
    <>
      <PageHeader title={task.title || x.id} about={t('packHint.title')} crumbs={[{ label: t('nav.packs'), to: '/packs' }, { label: pack.name, to: packAddress(pack.id) }]}>
        {admin && pack.editable && <button type="button" className="btn" {...hint(t('packHint.deleteTask'), t('common.delete'))} onClick={() => void remove(x).then((gone) => { if (gone) void navigate(packAddress(pack.id)); })}><Icon name="trash" />{t('common.delete')}</button>}
        {admin && x.editable && <Link className="btn btn-primary" to={`${taskAddress(pack.id, x.id)}/edit`} {...hint(t('packHint.editTask'), t('common.edit'))}><Icon name="edit" />{t('common.edit')}</Link>}
      </PageHeader>
      {admin && x.editBlock && <Notice action={x.editBlock === 'packBuiltIn' ? <Link className="btn btn-small" to={packAddress(pack.id)} data-hint={t('packHint.copy')}>{t('packText.toPack')}</Link> : undefined}>{t(`editBlock.${x.editBlock}`)}</Notice>}
      <Problems title={t('packText.taskProblems')} list={x.problems} />
      <div className="test-split">
        <div className="stack">
          <section className="panel stack-sm">
            <h2 {...hint(t('packHint.ask'), t('packPart.ask'))}>{t('packPart.ask')}</h2>
            <div className="bubbles">
              {task.system && <div className="bubble bubble-system"><span className="bubble-head" {...hint(t('testHint.system'), t('tests.system'))}>{t('tests.system')}</span><ModelText text={task.system} /></div>}
              <div className="bubble bubble-user"><span className="bubble-head" {...hint(t('packHint.prompt'), t('packField.prompt'))}>{t('packField.prompt')}</span><ModelText text={task.prompt ?? ''} /></div>
            </div>
            {(task.attachments ?? []).length > 0 && <><h3 {...hint(t('packHint.attachments'), t('packField.attachments'))}>{t('packField.attachments')}</h3>{task.attachments!.map((p) => <PackFileCard key={p} path={p} name={p.split('/').at(-1)} open />)}</>}
          </section>
          <section className="panel stack-sm">
            <h2 {...hint(t('packHint.fixture'), t('packPart.fixture'))}>{t('packPart.fixture')}</h2>
            {task.setup && <><h3 {...hint(t('packHint.setup'), t('packField.setup'))}>{t('packField.setup')}</h3><FolderFiles folder={task.setup} /></>}
            {task.setup && <h3 {...hint(t('packPartHelp.fixture'), t('packField.common'))}>{t('packField.common')}</h3>}
            {fixture ? <FolderFiles folder={fixture} first={6} instead={task.setup} /> : <p className="muted">{t('packText.noFiles')}</p>}
          </section>
        </div>
        <div className="stack">
          <section className="panel stack-sm">
            <h2 {...hint(t('packHint.check'), t('packPart.check'))}>{t('packPart.check')}</h2>
            <CheckView check={task.grader} setup={task.setup} />
          </section>
          <section className="panel stack-sm">
            <h2 {...hint(t('packHint.solution'), t('packPart.solution'))}>{t('packPart.solution')}</h2>
            <p className="muted small">{t('packPartHelp.solution')}</p>
            {!task.reference && <p className="muted">{t('packText.noSolution')}</p>}
            {task.reference?.overlay && <FolderFiles folder={task.reference.overlay} />}
            {task.reference?.output && <Answer path={task.reference.output} />}
          </section>
          <section className="panel stack-sm">
            <h2 {...hint(t('packHint.runs'), t('packText.runs'))}>{t('packText.runs')}</h2>
            <p>{task.timeoutSeconds === null ? t('packText.timeOfRun') : t('packText.timeOfTask', { time: formatDuration(task.timeoutSeconds * 1000) })}</p>
            {programs.length === 0 ? <p className="muted">{t('packText.noPrograms')}</p> : <><h3 {...hint(t('packHint.programs'), t('packPart.programs'))}>{t('packPart.programs')}</h3><ProgramCards list={programs} /></>}
            {pack.valid && <Approvals list={pack.approvals} />}
          </section>
          <details className="panel">
            <summary {...hint(t('packHint.details'), t('common.details'))}>{t('common.details')}</summary>
            <dl className="facts">{facts.map(([k, v], i) => <div key={k}><dt {...hint(t(i === 0 ? 'packHint.taskId' : k === 'difficulty' ? 'packHint.difficulty' : 'packHint.labels'), i < 2 ? undefined : k)}>{i === 0 ? t('packField.taskId') : k === 'difficulty' ? t('packField.difficulty') : <bdi>{k}</bdi>}</dt><dd><Tag help={t('packHint.labels')}>{v}</Tag></dd></div>)}</dl>
          </details>
        </div>
      </div>
    </>
  );
}

/** The final answer of the good solution. */
function Answer({ path }: { path: string }) {
  const { t } = useText();
  const { files } = usePackFiles();
  const { data } = useFileText(files.get(path));
  if (!files.has(path)) return <p className="muted small">{t('packText.fileGone')}</p>;
  return <div className="bubble bubble-answer"><span className="bubble-head" {...hint(t('packHint.answer'), t('packField.answer'))}>{t('packField.answer')}</span>{data === null ? <Loading /> : <ModelText text={data} code={path.endsWith('.json')} />}</div>;
}
