import { useCallback, useMemo, useState } from 'react';
import { Navigate, useNavigate, useParams } from 'react-router-dom';
import Icon from '../../../components/Icon.tsx';
import { ErrorState, Loading, Notice } from '../../../components/States.tsx';
import type { PackCheckRequest, PackCheckResponse, PackDetail, PackTaskDetail } from '../../../api/types.ts';
import { useSession } from '../../../context/SessionContext.tsx';
import { useRemote } from '../../../hooks/useRemote.ts';
import { useUnsaved } from '../../../hooks/useUnsaved.ts';
import { formatList, formatNumber } from '../../../i18n/formatters.ts';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { splitCommand } from '../../../packs/command.ts';
import { fromTaskDraft, homeOf, NEW_HOME, settle, slugOf, toTaskDraft, type TaskDraft } from '../../../packs/draft.ts';
import { bookOf, editsOf, freeFolder, freePath, under, upload, write, type Book } from '../../../packs/files.ts';
import { taskProblems } from '../../../packs/problems.ts';
import { pair } from '../../../testcases/draft.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { newKey } from '../../../testcases/keys.ts';
import { AddButton, CheckField, IconButton, NumberField, PlainField, ProblemText, replaced, SelectField, TextField, without } from '../../tests/editor/inputs.tsx';
import { PackFilesContext, packAddress, taskAddress, usePackReader } from '../packFiles.ts';
import { Approvals, CommandText } from '../parts.tsx';
import { BookContext, type BookState } from './BookContext.ts';
import CheckSection, { dropped } from './CheckSection.tsx';
import { FileEdit, FolderEdit, TextFile, UploadButton } from './fileInputs.tsx';
import PackFormPage, { More, Part } from './PackFormPage.tsx';
import { usePackForm } from './usePackForm.ts';
import { useSave } from './useSave.ts';

const PARTS = ['basics', 'ask', 'fixture', 'check', 'solution', 'limits'] as const;
type PartName = (typeof PARTS)[number];
const SAMPLE = 4;

/** The form for a stored or a new task of an own pack. One that cannot be changed leads back to its page, which says why. */
export default function TaskEditor() {
  const { id = '', taskId } = useParams();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.pack(id, s), [api, id]));
  const [newer, setNewer] = useState<PackDetail | null>(null);
  if (error) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  const pack = newer ?? data, task = taskId === undefined ? null : pack.tasks.find((x) => x.id === taskId);
  if (!pack.editable || task === undefined) return <Navigate to={packAddress(id)} replace />;
  if (task && !task.editable) return <Navigate to={taskAddress(id, task.id)} replace />;
  return <Form key={`${task?.id ?? 'new'} ${pack.packHash}`} pack={pack} task={task} onNewer={setNewer} />;
}

function partOf(path: string): PartName {
  if (path.startsWith('task.grader')) return 'check';
  if (path.startsWith('task.reference')) return 'solution';
  if (/^task\.(toolchain|timeoutSeconds)/.test(path)) return 'limits';
  if (/^task\.(prompt|system|attachments)/.test(path)) return 'ask';
  return path.startsWith('task.setup') ? 'fixture' : 'basics';
}

function Form({ pack, task, onNewer }: { pack: PackDetail; task: PackTaskDetail | null; onNewer: (pack: PackDetail) => void }) {
  const { t } = useText();
  const { api } = useSession();
  const navigate = useNavigate();
  const reader = usePackReader(pack);
  const [draft, setDraft] = useState<TaskDraft>(() => toTaskDraft(task?.task ?? null));
  const [book, setBook] = useState<Book>(() => bookOf(pack.files));
  const [reply, setReply] = useState('');
  const [clear, setClear] = useState(false);
  const fixture = pack.pack.fixture?.path ?? null, home = homeOf(task?.id ?? '');

  // A new task gets its id from the title until a person types one.
  const taken = useMemo(() => pack.tasks.map((x) => x.id), [pack]);
  const newId = draft.id || slugOf(draft.title, taken);
  const settled = useMemo(() => (task ? { draft, book } : settle(draft, book, newId)), [task, draft, book, newId]);
  const definition = useMemo(() => fromTaskDraft(settled.draft), [settled]);
  const edits = useMemo(() => editsOf(settled.book, pack.files), [settled, pack.files]);
  const request = useMemo<PackCheckRequest>(() => ({ packId: pack.id, taskId: task?.id ?? null, task: definition, files: edits.length > 0 ? edits : null, reply: reply.trim() !== '' && draft.check.type === 'seededSet' ? reply : null }), [pack.id, task, definition, edits, reply, draft.check.type]);

  const text = JSON.stringify([definition, edits]), [clean] = useState(text);
  const release = useUnsaved(text !== clean || clear);
  const others = useMemo(() => new Set(pack.tasks.filter((x) => x.id !== task?.id).flatMap((x) => x.files)), [pack, task]);
  const shared = useCallback((path: string) => others.has(path) || (fixture !== null && path.startsWith(`${fixture}/`)), [others, fixture]);
  const files = useMemo<BookState>(() => ({ packId: pack.id, book, change: setBook, shared }), [pack.id, book, shared]);
  // By the name in the workspace: a file of the task takes the place of a common one.
  const start = useMemo(() => new Map([...under(book, fixture), ...under(book, draft.setup)].map(({ name, file }) => [name, file.path])), [book, fixture, draft.setup]);
  const common = useMemo(() => new Map(under(book, fixture).map(({ name, file }) => [name, file.path])), [book, fixture]);

  const places = useCallback((path: string): string => {
    const at = /^file:(.*)$/.exec(path)?.[1];
    if (at === undefined) return t(`packPart.${partOf(path)}`);
    return at;
  }, [t]);
  const mapPlace = useCallback((path: string) => (task ? path : path.replace(new RegExp(`^file:tasks/${newId}(-\\d+)?/`), `file:${NEW_HOME}/`)), [task, newId]);
  const own = useMemo(() => taskProblems(draft), [draft]);
  const form = usePackForm({ own, request, fresh: task === null, partOf, nameOf: places, mapPlace });
  const { saving, conflict, latest, save, mine } = useSave({
    pack, book: settled.book, form, release, comments: task?.hasComments === true, onStored: () => undefined,
    send: async (packHash, list) => { const body = { packHash, task: definition, files: list, removeUnknown: clear }; return taskAddress(pack.id, (await (task ? api.updatePackTask(pack.id, task.id, body) : api.createPackTask(pack.id, body))).id); },
    same: (now) => { if (!task) return true; const other = now.tasks.find((x) => x.id === task.id); return other ? JSON.stringify(other.task) === JSON.stringify(task.task) : null; },
  });

  const drop = (path: string, rest: TaskDraft) => setBook((b) => dropped(b, path, rest, shared));
  const attach = (path: string) => setDraft((d) => ({ ...d, attachments: [...d.attachments, { key: newKey(), text: path }] }));
  const attachable = [...book.values()].filter((f) => f.text && !draft.attachments.some((a) => a.text === f.path)).map((f) => ({ value: f.path, label: f.path }));
  const programs = (pack.pack.toolchain ?? []).map((p) => p.name ?? ''), known = [...new Set([...programs, ...(draft.programs ?? [])])];
  const pickProgram = (name: string, on: boolean) => setDraft((d) => { const now = (d.programs ?? programs).filter((x) => x !== name), next = on ? known.filter((x) => x === name || now.includes(x)) : now; return { ...d, programs: next.length === programs.length && programs.every((x) => next.includes(x)) ? null : next }; });
  const hasUnknown = task?.problems.some((p) => p.code === 'packFieldUnknown') === true;

  return (
    <PackFilesContext.Provider value={reader}><BookContext.Provider value={files}>
      <PackFormPage
        title={t(task ? 'packText.editTask' : 'packText.newTask')} lead={t('packText.taskLead')} parts={PARTS} form={form} partOf={partOf} saving={saving} conflict={conflict}
        crumbs={[{ label: t('nav.packs'), to: '/packs' }, { label: pack.name, to: packAddress(pack.id) }, ...(task ? [{ label: task.task.title ?? task.id, to: taskAddress(pack.id, task.id) }] : [])]}
        onSave={() => void save()} onMine={mine} onTheirs={() => { if (latest) { release(true); onNewer(latest); } }} onCancel={() => void navigate(task ? taskAddress(pack.id, task.id) : packAddress(pack.id))}
        side={<><Started draft={draft} pack={pack} changed={text !== clean} />{draft.check.type === 'seededSet' && <TryAnswer reply={reply} onReply={setReply} answer={form.answer} draft={draft} busy={form.checking} />}</>}
      >
        <Part name="basics" number={1}>
          <TextField path="task.title" required label={t('packField.title')} about={t('packHint.title')} length={LIMITS.line} placeholder={t('packText.titleExample')} value={draft.title} onChange={(title) => setDraft((d) => ({ ...d, title }))} />
          <PlainField path="task.id" code readOnly={task !== null} label={t('packField.taskId')} about={t(task ? 'packHint.taskIdFixed' : 'packHint.taskId')} help={t(task ? 'packHint.taskIdFixed' : 'packHint.taskId')} length={64} value={task ? draft.id : draft.id || (draft.title.trim() === '' ? '' : newId)} onChange={(id) => setDraft((d) => ({ ...d, id }))} />
          <More open={draft.difficulty !== '' || draft.labels.length > 0}>
            <PlainField path="task.difficulty" label={t('packField.difficulty')} about={t('packHint.difficulty')} value={draft.difficulty} onChange={(difficulty) => setDraft((d) => ({ ...d, difficulty }))} />
            <Names path="task.labels" label={t('packField.labels')} about={t('packHint.labels')} list={draft.labels} onChange={(labels) => setDraft((d) => ({ ...d, labels }))} />
          </More>
          {hasUnknown && <CheckField label={t('packText.removeUnknown')} about={t('packHint.removeUnknown')} help={t('packHint.removeUnknown')} checked={clear} onChange={setClear} />}
        </Part>

        <Part name="ask" number={2}>
          <div className="bubbles">
            <div className="bubble bubble-user"><TextField path="task.prompt" long required label={t('packField.prompt')} about={t('packHint.prompt')} placeholder={t('packText.promptExample')} value={draft.prompt} onChange={(prompt) => setDraft((d) => ({ ...d, prompt }))} /></div>
            <div className="bubble bubble-system"><TextField path="task.system" long compact label={t('tests.system')} about={t('testHint.system')} value={draft.system} onChange={(system) => setDraft((d) => ({ ...d, system }))} /></div>
          </div>
          <div className="field" role="group" aria-label={t('packField.attachments')}>
            <span className="field-title" {...hint(t('packHint.attachments'), t('packField.attachments'))}>{t('packField.attachments')}</span>
            <p className="field-help">{t('packHint.attachments')}</p>
            {draft.attachments.map((a, i) => {
              const file = book.get(a.text), at = `task.attachments[${i}]`, folder = a.text.split('/').slice(0, -1).join('/'), without_ = without(draft.attachments, a.key);
              const gone = () => { setDraft((d) => ({ ...d, attachments: without(d.attachments, a.key) })); drop(a.text, { ...draft, attachments: without_ }); };
              return <div key={a.key} data-path={at} tabIndex={-1}>{file ? <FileEdit file={file} folder={folder} fixed onRemove={gone} /> : <div className="with-remove"><span className="mono ltr">{a.text}</span><IconButton icon="trash" danger label={t('testEdit.removeNamed', { name: a.text })} about={t('packHint.removeFile')} onClick={gone} /></div>}<ProblemText path={at} /></div>;
            })}
            <div className="row">
              <AddButton path="task.attachments" label={t('testEdit.addText')} about={t('packHint.attachments')} onClick={() => { const path = freePath(book, `${home}/text-${draft.attachments.length + 1}.md`); setBook((b) => write(b, path, '')); attach(path); }} />
              <UploadButton label={t('packText.uploadFile')} about={t('packHint.uploadFiles')} onFiles={([f]) => { if (!f) return; const path = freePath(book, `${home}/${f.name.replace(/[\\:*?"<>|]/g, '-')}`); setBook((b) => upload(b, path, f.bytes)); attach(path); }} />
            </div>
            {attachable.length > 0 && <SelectField path="task.attachments#take" label={t('packField.takeFile')} about={t('packHint.takeFile')} empty={t('packText.chooseFile')} choices={attachable} value="" onChange={(path) => { if (path !== '') attach(path); }} />}
          </div>
        </Part>

        <Part name="fixture" number={3}>
          <FolderEdit path="task.setup" folder={draft.setup} wanted={freeFolder(book, `${home}/setup`)} from={common} label={t('packField.setup')} about={t('packHint.setup')} onChange={(setup) => setDraft((d) => ({ ...d, setup, check: d.check.overlay !== null && d.check.overlay === d.setup ? { ...d.check, overlay: setup } : d.check }))} />
          <p className="muted small">{t('packText.commonFiles', { total: formatNumber(common.size) })}</p>
        </Part>

        <Part name="check" number={4}><CheckSection draft={draft} pack={pack} home={home} start={start} onChange={setDraft} onDrop={drop} /></Part>

        <Part name="solution" number={5}>
          <ProblemText path="task.reference" />
          <FolderEdit path="task.reference.overlay" folder={draft.solution} wanted={freeFolder(book, `${home}/reference`)} from={start} label={t('packField.solutionFiles')} about={t('packHint.solutionFiles')} onChange={(solution) => setDraft((d) => ({ ...d, solution }))} />
          <TextFile data path="task.reference.output" file={draft.answer} wanted={`${home}/answer.md`} label={t('packField.answer')} about={t('packHint.answer')} onChange={(answer) => setDraft((d) => ({ ...d, answer }))} />
        </Part>

        <Part name="limits" number={6}>
          <NumberField path="task.timeoutSeconds" label={t('packField.timeout')} unit={t('packText.seconds')} about={t('packHint.timeout')} placeholder={t('packText.runLimit')} value={draft.timeout} onChange={(timeout) => setDraft((d) => ({ ...d, timeout }))} />
          <div className="field" role="group" aria-label={t('packPart.programs')} data-path="task.toolchain" tabIndex={-1}>
            <span className="field-title" {...hint(t('packHint.taskPrograms'), t('packPart.programs'))}>{t('packPart.programs')}</span>
            <p className="field-help">{t(known.length > 0 ? 'packHint.taskPrograms' : 'packText.noProgramsInPack')}</p>
            <div className="row">{known.map((p) => <CheckField key={p} label={p} about={t('packHint.taskPrograms')} checked={draft.programs === null ? programs.includes(p) : draft.programs.includes(p)} onChange={(on) => pickProgram(p, on)} />)}</div>
            {(draft.programs ?? []).map((p, i) => <ProblemText key={p} path={`task.toolchain[${i}]`} />)}
            <ProblemText path="task.toolchain" />
          </div>
        </Part>
      </PackFormPage>
    </BookContext.Provider></PackFilesContext.Provider>
  );
}

/** Names with a value each, such as labels and variables. */
export function Names({ path, label, about, list, onChange, code = false }: { path: string; label: string; about: string; list: TaskDraft['labels']; onChange: (list: TaskDraft['labels']) => void; code?: boolean }) {
  const { t } = useText();
  return (
    <div className="field" role="group" aria-label={label}>
      <span className="field-title" {...hint(about, label)}>{label}</span>
      {list.map((x, i) => (
        <div key={x.key} className="with-remove">
          <div className="pair-grid"><PlainField path={`${path}[${i}].name`} code={code} required label={t('testField.fieldName')} about={about} value={x.name} onChange={(name) => onChange(replaced(list, x.key, { name }))} /><PlainField path={`${path}[${i}].text`} code={code} label={t('packField.value')} about={about} length={LIMITS.line} value={x.text} onChange={(value) => onChange(replaced(list, x.key, { text: value }))} /></div>
          <IconButton icon="close" danger label={t('testEdit.removeNamed', { name: x.name || t('testEdit.entryNumber', { number: i + 1 }) })} about={t('testHint.removeEntry')} onClick={() => onChange(without(list, x.key))} />
        </div>
      ))}
      <AddButton path={path} label={t('testEdit.addEntry')} about={about} onClick={() => onChange([...list, pair()])} />
      <ProblemText path={path} />
    </div>
  );
}

/** What the task starts on the computer of the runner, and that a change needs a new approval. */
function Started({ draft, pack, changed }: { draft: TaskDraft; pack: PackDetail; changed: boolean }) {
  const { t } = useText();
  const { type } = draft.check, list = type === 'command' || type === 'mutation' ? draft.check.commands : [];
  return (
    <section className="panel stack-sm">
      <h2 {...hint(t('packHint.runs'), t('packText.runs'))}>{t('packText.runs')}</h2>
      {list.length === 0 ? <p className="muted small">{t('packText.noTaskCommands')}</p> : <ul className="call-list">{list.map((c) => <li key={c.key} className="call-card"><CommandText parts={splitCommand(c.line).parts} /></li>)}</ul>}
      {changed || !pack.valid ? <Notice tone="warning">{t('packText.approveAgain')}</Notice> : <Approvals list={pack.approvals} />}
    </section>
  );
}

/** Compares an answer that a person types with the findings and verdicts. Nothing is started for it. */
function TryAnswer({ reply, onReply, answer, draft, busy }: { reply: string; onReply: (text: string) => void; answer: PackCheckResponse | null; draft: TaskDraft; busy: boolean }) {
  const { t } = useText();
  const result = reply.trim() === '' ? null : answer?.reply ?? null;
  const nameOf = (id: string) => { const f = draft.check.findings.find((x) => x.id === id); return `\u2068${f?.description || id}\u2069`; };
  return (
    <section className="panel stack-sm">
      <h2 {...hint(t('testHint.reply'), t('packText.try'))}>{t('packText.try')}</h2>
      <div className="field"><label htmlFor="try-reply" {...hint(t('testHint.reply'), t('packText.answerToTry'))}>{t('packText.answerToTry')}</label><textarea id="try-reply" dir="auto" rows={SAMPLE} maxLength={1_000_000} value={reply} {...hint(t('testHint.reply'), t('packText.answerToTry'))} onChange={(e) => onReply(e.target.value)} /></div>
      <div className="stack-sm" aria-live="polite" aria-busy={busy}>
        {result && <p className={`state-line ${result.passed ? 'state-good' : 'state-bad'}`}><Icon name={result.passed ? 'check' : 'close'} />{t(result.passed ? 'packText.answerPasses' : 'packText.answerFails')}</p>}
        {result && result.matched.length > 0 && <p className="small">{t('packText.found')} {formatList(result.matched.map(nameOf), 'unit')}</p>}
        {result && result.missed.length > 0 && <p className="small">{t('packText.missed')} {formatList(result.missed.map(nameOf), 'unit')}</p>}
        {result && result.wrongFindings.length > 0 && <p className="small">{t('packText.wrong')} {formatList(result.wrongFindings.map((x) => `\u2068${x}\u2069`), 'unit')}</p>}
        {result && (draft.check.verdicts.length > 0 || result.verdict) && <p className="small">{t('packText.verdict')} {result.verdict ? <bdi className="mono">{result.verdict}</bdi> : t('packText.noVerdict')}</p>}
        {reply.trim() !== '' && !result && !busy && <p className="muted small">{t('testEdit.replyWaits')}</p>}
      </div>
    </section>
  );
}
