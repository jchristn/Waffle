import { useCallback, useMemo, useState, type ReactNode } from 'react';
import { Navigate, useNavigate, useParams } from 'react-router-dom';
import { ErrorState, Loading, Notice } from '../../../components/States.tsx';
import type { PackChangeRequest, PackDetail } from '../../../api/types.ts';
import type { Problem } from '../../../testcases/problems.ts';
import { useSession } from '../../../context/SessionContext.tsx';
import { useRemote } from '../../../hooks/useRemote.ts';
import { useUnsaved } from '../../../hooks/useUnsaved.ts';
import { formatNumber } from '../../../i18n/formatters.ts';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { fromPackDraft, newProgram, toPackDraft, type PackDraft } from '../../../packs/draft.ts';
import { bookOf, editsOf, freeFolder, freePath, remove, upload, write, type Book, type BookFile } from '../../../packs/files.ts';
import { packProblems } from '../../../packs/problems.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { AddButton, CheckField, IconButton, PlainField, ProblemText, replaced, TextField, TextRows, without } from '../../tests/editor/inputs.tsx';
import { PackFilesContext, packAddress, usePackReader } from '../packFiles.ts';
import { Approvals } from '../parts.tsx';
import { BookContext, useBook, type BookState } from './BookContext.ts';
import { CommandField, CommandRows } from './commandInputs.tsx';
import { FileEdit, FolderEdit, UploadButton } from './fileInputs.tsx';
import PackFormPage, { Part } from './PackFormPage.tsx';
import { Names } from './TaskEditor.tsx';
import { usePackForm } from './usePackForm.ts';
import { useSave } from './useSave.ts';

const PARTS = ['about', 'fixture', 'programs', 'variables', 'ready', 'verdicts', 'files'] as const;
type PartName = (typeof PARTS)[number];

/** The form for an own pack: what it says about itself, its common files, and all other files. Tasks have forms of their own. */
export default function PackEditor() {
  const { id = '' } = useParams();
  const { api } = useSession();
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => api.pack(id, s), [api, id]));
  const [newer, setNewer] = useState<PackDetail | null>(null);
  if (error) return <ErrorState error={error} onRetry={reload} />;
  if (!data) return <Loading />;
  const pack = newer ?? data;
  return pack.editable ? <Form key={pack.packHash} pack={pack} onNewer={setNewer} /> : <Navigate to={packAddress(id)} replace />;
}

function partOf(path: string): PartName {
  if (path.startsWith('pack.fixture')) return 'fixture';
  if (path.startsWith('pack.toolchain')) return 'programs';
  if (path.startsWith('pack.environment')) return 'variables';
  if (path.startsWith('pack.checks')) return 'ready';
  if (path.startsWith('pack.verdicts')) return 'verdicts';
  return /^(file|name:|tasks)/.test(path) ? 'files' : 'about';
}

function Form({ pack, onNewer }: { pack: PackDetail; onNewer: (pack: PackDetail) => void }) {
  const { t, label } = useText();
  const { api } = useSession();
  const navigate = useNavigate();
  const reader = usePackReader(pack);
  const [draft, setDraft] = useState<PackDraft>(() => toPackDraft(pack.pack));
  const [record, setRecord] = useState({ name: pack.name, description: pack.description ?? '' });
  const [book, setBook] = useState<Book>(() => bookOf(pack.files));
  const [clear, setClear] = useState(false);
  const set = (more: Partial<PackDraft>) => setDraft((d) => ({ ...d, ...more }));

  const definition = useMemo(() => fromPackDraft(draft), [draft]);
  const edits = useMemo(() => editsOf(book, pack.files), [book, pack.files]);
  const [first] = useState(() => JSON.stringify(definition));
  const changed = JSON.stringify(definition) !== first || edits.length > 0 || clear, renamed = record.name !== pack.name || record.description !== (pack.description ?? '');
  const release = useUnsaved(changed || renamed);
  const used = useMemo(() => new Set(pack.tasks.flatMap((x) => x.files)), [pack]);
  const shared = useCallback((path: string) => used.has(path), [used]);
  const files = useMemo<BookState>(() => ({ packId: pack.id, book, change: setBook, shared }), [pack.id, book, shared]);

  const own = useMemo<Problem[]>(() => [...packProblems(draft), ...(record.name.trim() === '' ? [{ path: 'name', key: 'validation.required' }] : [])], [draft, record.name]);
  const request = useMemo(() => ({ packId: pack.id, pack: definition, files: edits.length > 0 ? edits : null }), [pack.id, definition, edits]);
  const nameOf = useCallback((path: string) => { const task = /^tasks\.([^.]+)/.exec(path)?.[1]; return task ? pack.tasks.find((x) => x.id === task)?.task.title ?? task : /^file:(.*)$/.exec(path)?.[1] ?? t(`packPart.${partOf(path)}`); }, [t, pack.tasks]);
  const form = usePackForm({ own, request, fresh: false, partOf, nameOf });
  const { saving, conflict, latest, save, mine } = useSave({
    pack, book, form, release, comments: pack.hasComments && JSON.stringify(definition) !== first, onStored: () => undefined,
    send: async (packHash, list) => {
      const body: PackChangeRequest = { packHash, name: record.name.trim(), description: record.description, removeUnknown: clear, files: list, ...(JSON.stringify(definition) !== first || clear ? { pack: definition } : {}) };
      await api.updatePack(pack.id, body);
      return packAddress(pack.id);
    },
    same: (now) => JSON.stringify(now.pack) === JSON.stringify(pack.pack) && now.name === pack.name && now.description === pack.description,
  });
  const hasUnknown = pack.problems.some((p) => p.code === 'packFieldUnknown');

  return (
    <PackFilesContext.Provider value={reader}><BookContext.Provider value={files}>
      <PackFormPage
        title={t('packText.edit')} lead={t('packText.packLead')} parts={PARTS} form={form} partOf={partOf} saving={saving} conflict={conflict} crumbs={[{ label: t('nav.packs'), to: '/packs' }, { label: pack.name, to: packAddress(pack.id) }]}
        onSave={() => void save()} onMine={mine} onTheirs={() => { if (latest) { release(true); onNewer(latest); } }} onCancel={() => void navigate(packAddress(pack.id))}
        side={<section className="panel stack-sm"><h2 {...hint(t('packHint.runs'), t('packText.approval'))}>{t('packText.approval')}</h2>{changed || !pack.valid ? <Notice tone="warning">{t('packText.approveAgain')}</Notice> : <Approvals list={pack.approvals} />}</section>}
      >
        <Part name="about" number={1}>
          <PlainField path="name" required label={label('field', 'name')} about={t('packHint.recordName')} length={128} value={record.name} onChange={(name) => setRecord((r) => ({ ...r, name }))} />
          <TextField path="description" long compact label={label('field', 'description')} about={t('packHint.recordDescription')} length={1024} value={record.description} onChange={(description) => setRecord((r) => ({ ...r, description }))} />
          <div className="pair-grid">
            <PlainField path="pack.name" required label={t('packField.packName')} about={t('packHint.packName')} length={LIMITS.line} value={draft.name} onChange={(name) => set({ name })} />
            <PlainField path="pack.id" code required label={t('packField.packId')} about={t('packHint.packId')} length={64} value={draft.id} onChange={(id) => set({ id })} />
            <PlainField path="pack.domain" label={t('packField.domain')} about={t('packHint.domain')} value={draft.domain} onChange={(domain) => set({ domain })} />
          </div>
          <TextField path="pack.description" long compact label={t('testField.about')} about={t('packHint.packAbout')} value={draft.description} onChange={(description) => set({ description })} />
          {hasUnknown && <CheckField label={t('packText.removeUnknown')} about={t('packHint.removeUnknown')} help={t('packHint.removeUnknown')} checked={clear} onChange={setClear} />}
        </Part>
        <Part name="fixture" number={2}><FolderEdit path="pack.fixture" folder={draft.fixture} wanted={freeFolder(book, 'fixture')} label={t('files.title')} about={t('packPartHelp.fixture')} onChange={(fixture) => set({ fixture: fixture ?? draft.fixture })} /><ProblemText path="pack.fixture.path" /></Part>
        <Part name="programs" number={3}>
          {draft.programs.map((p, i) => { const at = `pack.toolchain[${i}]`, name = p.name || t('testEdit.entryNumber', { number: i + 1 }), put = (more: Partial<typeof p>) => set({ programs: replaced(draft.programs, p.key, more) }); return (
            <div key={p.key} className="edit-card" role="group" aria-label={name}>
              <div className="with-remove"><PlainField path={`${at}.name`} code required label={t('packField.programName')} about={t('packHint.programName')} value={p.name} onChange={(next) => put({ name: next })} /><IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={() => set({ programs: without(draft.programs, p.key) })} /></div>
              <CommandField path={at} line={p.line} label={t('packField.programCheck')} about={t('packHint.programCheck')} onChange={(line) => put({ line })} />
              <PlainField path={`${at}.hint`} label={t('packField.programHint')} about={t('packHint.programHint')} length={LIMITS.line} value={p.hint} onChange={(next) => put({ hint: next })} />
            </div>
          ); })}
          <AddButton path="pack.toolchain" label={t('packText.addProgram')} about={t('packHint.programs')} onClick={() => set({ programs: [...draft.programs, newProgram()] })} />
          <ProblemText path="pack.toolchain" />
        </Part>
        <Part name="variables" number={4}><Names code path="pack.environment" label={t('packPart.variables')} about={t('packHint.variables')} list={draft.variables} onChange={(variables) => set({ variables })} /></Part>
        <Part name="ready" number={5}>
          <CommandRows path="pack.checks.build" list={draft.build} label={t('packField.build')} about={t('packHint.build')} onChange={(build) => set({ build })} />
          <CommandRows path="pack.checks.test" list={draft.test} label={t('packField.test')} about={t('packHint.test')} onChange={(test) => set({ test })} />
        </Part>
        <Part name="verdicts" number={6}><TextRows path="pack.verdicts" code rows={draft.verdicts} label={t('packPart.verdicts')} about={t('packHint.verdicts')} add={t('testEdit.addWord')} onChange={(verdicts) => set({ verdicts })} /></Part>
        <Part name="files" number={7}><OtherFiles fixture={draft.fixture} /></Part>
      </PackFormPage>
    </BookContext.Provider></PackFilesContext.Provider>
  );
}

/** Files outside of the common ones, by the folder that they are in. A name is the whole path here, so that a file can move. */
function OtherFiles({ fixture }: { fixture: string | null }) {
  const { t } = useText();
  const { book, change } = useBook();
  const files = [...book.values()].filter((f) => fixture === null || !f.path.startsWith(`${fixture}/`));
  const groupOf = (path: string): string => /^tasks\/[^/]+(?=\/)/.exec(path)?.[0] ?? path.split('/').slice(0, -1)[0] ?? '';
  const groups = [...new Set(files.map((f) => groupOf(f.path)))].sort();
  const cards = (list: readonly BookFile[]) => list.map((f) => <FileEdit key={f.key} file={f} folder="" onRemove={() => change((b) => remove(b, [f.path]))} />);
  return (
    <div className="stack-sm">
      {files.length === 0 && <p className="muted small">{t('packText.noFiles')}</p>}
      {cards(files.filter((f) => groupOf(f.path) === ''))}
      {groups.filter((g) => g !== '').map((g) => <FileGroup key={g} name={g} count={files.filter((f) => groupOf(f.path) === g).length}>{() => cards(files.filter((f) => groupOf(f.path) === g))}</FileGroup>)}
      <div className="row">
        <AddButton path="files" label={t('testEdit.addFile')} about={t('packHint.addFile')} onClick={() => change((b) => write(b, freePath(b, 'new-file.txt'), ''))} />
        <UploadButton many label={t('packText.uploadFiles')} about={t('packHint.uploadFiles')} onFiles={(list) => change((b) => list.reduce((next, f) => upload(next, freePath(next, f.name.replace(/[\\:*?"<>|]/g, '-')), f.bytes), b))} />
      </div>
      <ProblemText path="files" />
    </div>
  );
}

function FileGroup({ name, count, children }: { name: string; count: number; children: () => ReactNode }) {
  const { t } = useText();
  const [open, setOpen] = useState(false);
  return <details open={open} onToggle={(e) => { if (e.target === e.currentTarget) setOpen(e.currentTarget.open); }}><summary {...hint(t('packHint.folder'), name)}><bdi className="mono">{name}</bdi> <span className="muted small">{t('packText.fileCount', { total: formatNumber(count) })}</span></summary>{open && <div className="stack-sm">{children()}</div>}</details>;
}
