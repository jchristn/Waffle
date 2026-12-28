import { useMemo, useState, type ReactNode } from 'react';
import Icon from '../../../components/Icon.tsx';
import type { PackDetail } from '../../../api/types.ts';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { CHECK_TYPES, newFinding, newMistake, type DraftPackCheck, type TaskDraft } from '../../../packs/draft.ts';
import { freeFolder, freePath, remove, under, write } from '../../../packs/files.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { newKey } from '../../../testcases/keys.ts';
import SchemaBuilder from '../../tests/editor/SchemaBuilder.tsx';
import { AddButton, CheckField, IconButton, MoveButtons, moved, NumberField, PlainField, ProblemText, replaced, SelectField, TextField, TextRows, without } from '../../tests/editor/inputs.tsx';
import { useBook } from './BookContext.ts';
import { CommandRows } from './commandInputs.tsx';
import { FileContent, FolderEdit, TextFile } from './fileInputs.tsx';
import { More } from './PackFormPage.tsx';

const AT = 'task.grader';
interface Props { draft: TaskDraft; pack: PackDetail; home: string; start: ReadonlyMap<string, string>; onChange: (make: (d: TaskDraft) => TaskDraft) => void; onDrop: (path: string, rest: TaskDraft) => void }

/** A card that is open at first when its entry is new, and stays as the person leaves it. */
function EntryCard({ open: first, children }: { open: boolean; children: ReactNode }) {
  const [open, setOpen] = useState(first);
  return <details className="edit-card" open={open} onToggle={(e) => { if (e.target === e.currentTarget) setOpen(e.currentTarget.open); }}>{children}</details>;
}

/** How the work is checked: the kind first, then what this kind needs. */
export default function CheckSection({ draft, pack, home, start, onChange, onDrop }: Props) {
  const { t } = useText();
  const c = draft.check;
  const set = (more: Partial<DraftPackCheck>) => onChange((d) => ({ ...d, check: { ...d.check, ...more } }));
  return (
    <>
      <fieldset className="kind-cards" data-path={`${AT}.type`} tabIndex={-1}>
        <legend {...hint(t('packHint.check'), t('packField.checkType'))}>{t('packField.checkType')}</legend>
        {CHECK_TYPES.map((x) => (
          <label key={x} className="kind-card" {...hint(t(`packCheckAbout.${x}`), t(`packCheck.${x}`))}>
            <input type="radio" name="check-type" value={x} checked={c.type === x} onChange={() => set({ type: x })} />
            <span><strong>{t(`packCheck.${x}`)}</strong><span className="muted small">{t(`packCheckAbout.${x}`)}</span></span>
          </label>
        ))}
      </fieldset>
      <ProblemText path={`${AT}.type`} />
      <ProblemText path={AT} />
      {(c.type === 'command' || c.type === 'mutation') && <><CommandRows path={`${AT}.commands`} required list={c.commands} label={t('packField.commands')} about={t('packHint.commands')} onChange={(commands) => set({ commands })} /><Before draft={draft} home={home} start={start} set={set} /></>}
      {c.type === 'mutation' && <Mistakes list={c.mistakes} names={[...start.keys()]} onChange={(mistakes) => set({ mistakes })} />}
      {c.type === 'byteComparison' && <ExpectedFiles draft={draft} home={home} names={[...start.keys()]} set={set} onDrop={onDrop} />}
      {c.type === 'seededSet' && <Findings c={c} words={pack.pack.verdicts ?? []} set={set} />}
      {c.type === 'rubric' && (
        <>
          <p className="muted small"><Icon name="info" size={12} /> {t('packHint.judged')}</p>
          <TextFile path={`${AT}.rubric`} file={c.rubric} wanted={`${home}/rubric.md`} required label={t('packField.rubric')} about={t('packHint.rubric')} placeholder={t('packText.rubricExample')} onChange={(rubric) => set({ rubric })} />
          {c.schemaName !== '' ? <PlainField path={`${AT}.outputSchemaName`} code label={t('packField.schemaName')} about={t('packHint.schemaName')} value={c.schemaName} onChange={(schemaName) => set({ schemaName })} /> : (
            <div className="field" role="group" aria-label={t('packField.schema')}><span className="field-title" {...hint(t('packHint.schema'), t('packField.schema'))}>{t('packField.schema')}</span><p className="field-help">{t('packHint.schema')}</p><SchemaBuilder args path={`${AT}.outputSchemaJson`} schema={c.schema} onChange={(schema) => set({ schema })} /></div>
          )}
        </>
      )}
    </>
  );
}

/** What happens to the files before the commands run. */
function Before({ draft, home, start, set }: { draft: TaskDraft; home: string; start: ReadonlyMap<string, string>; set: (more: Partial<DraftPackCheck>) => void }) {
  const { t } = useText();
  const { book } = useBook();
  const { overlay } = draft.check;
  const now = overlay === null ? 'none' : overlay === draft.setup ? 'start' : 'files';
  const folder = useMemo(() => freeFolder(book, `${home}/grading`), [book, home]);
  const choices = [{ value: 'none', label: t('packText.beforeNone') }, { value: 'files', label: t('packText.beforeFiles') }, ...(draft.setup !== null ? [{ value: 'start', label: t('packText.beforeStart') }] : [])];
  return (
    <>
      <SelectField path={`${AT}.before`} required label={t('packField.before')} about={t('packHint.before')} choices={choices} value={now} onChange={(v) => set({ overlay: v === 'none' ? null : v === 'start' ? draft.setup : folder })} />
      {now === 'files' && <FolderEdit path={`${AT}.overlay`} folder={overlay} wanted={folder} from={start} label={t('packField.hidden')} about={t('packHint.hidden')} onChange={(next) => set({ overlay: next ?? overlay })} />}
    </>
  );
}

function Mistakes({ list, names, onChange }: { list: DraftPackCheck['mistakes']; names: readonly string[]; onChange: (list: DraftPackCheck['mistakes']) => void }) {
  const { t } = useText();
  const at = `${AT}.mutants`, label = t('packField.mistakes');
  return (
    <div className="field" role="group" aria-label={label}>
      <span className="field-title" {...hint(t('packHint.mistakes'), label)}>{label}</span>
      <p className="field-help">{t('packHint.mistakes')}</p>
      {list.map((m, i) => {
        const path = `${at}[${i}]`, name = m.id || t('testEdit.entryNumber', { number: i + 1 }), put = (more: Partial<typeof m>) => onChange(replaced(list, m.key, more));
        return (
          <EntryCard key={m.key} open={m.find === ''}>
            <summary {...hint(t('packHint.mistakeOpen'), name)}><span className="mono ltr">{name}</span> <span className="muted small mono ltr">{m.file}</span></summary>
            <div className="stack-sm">
              <div className="pair-grid"><PlainField path={`${path}.id`} code required label={t('packField.mistakeName')} about={t('packHint.mistakeName')} value={m.id} onChange={(id) => put({ id })} /><PlainField path={`${path}.file`} code required label={t('testField.file')} about={t('packHint.workspaceFile')} length={512} suggestions={names} value={m.file} onChange={(file) => put({ file })} /></div>
              <TextField path={`${path}.find`} long compact code required label={t('packField.find')} about={t('packHint.find')} value={m.find} onChange={(find) => put({ find })} />
              <TextField path={`${path}.replace`} long compact code label={t('packField.replace')} about={t('packHint.replace')} value={m.replace} onChange={(replace) => put({ replace })} />
              <div className="row-tight"><MoveButtons index={i} count={list.length} name={name} onMove={(to) => onChange(moved(list, i, to))} /><IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={() => onChange(without(list, m.key))} /></div>
            </div>
          </EntryCard>
        );
      })}
      <AddButton path={at} label={t('packText.addMistake')} about={t('packHint.mistakes')} onClick={() => onChange([...list, newMistake(list.length + 1)])} />
      <ProblemText path={at} />
    </div>
  );
}

function ExpectedFiles({ draft, home, names, set, onDrop }: { draft: TaskDraft; home: string; names: readonly string[]; set: (more: Partial<DraftPackCheck>) => void; onDrop: Props['onDrop'] }) {
  const { t } = useText();
  const { book, change } = useBook();
  const { files: list } = draft.check, at = `${AT}.files`, label = t('packField.expected');
  const add = () => { const expected = freePath(book, `${home}/expected/file.txt`); change((b) => write(b, expected, '')); set({ files: [...list, { key: newKey(), path: '', expected }] }); };
  return (
    <div className="field" role="group" aria-label={label}>
      <span className="field-title" {...hint(t('packHint.expected'), label)}>{label}</span>
      <p className="field-help">{t('packHint.expected')}</p>
      {list.map((f, i) => {
        const path = `${at}[${i}]`, name = f.path || t('testEdit.fileNumber', { number: i + 1 }), file = book.get(f.expected);
        return (
          <div key={f.key} className="edit-card" role="group" aria-label={name}>
            <div className="with-remove"><PlainField path={`${path}.path`} code required label={t('packField.workspaceFile')} about={t('packHint.workspaceFile')} length={512} suggestions={names} value={f.path} onChange={(next) => set({ files: replaced(list, f.key, { path: next }) })} /><IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={() => { const files = without(list, f.key); set({ files }); onDrop(f.expected, { ...draft, check: { ...draft.check, files } }); }} /></div>
            <span className="field-title" {...hint(t('packHint.expectedText'), t('packField.expectedText'))}>{t('packField.expectedText')}</span>
            {file ? <FileContent file={file} label={t('packField.expectedText')} /> : <p className="muted small">{t('packText.fileGone')}</p>}
            <ProblemText path={`${path}.expected`} />
          </div>
        );
      })}
      <AddButton path={at} label={t('testEdit.addFile')} about={t('packHint.expected')} onClick={add} />
      <ProblemText path={at} />
    </div>
  );
}

function Findings({ c, words, set }: { c: DraftPackCheck; words: readonly string[]; set: (more: Partial<DraftPackCheck>) => void }) {
  const { t } = useText();
  const at = `${AT}.seeded`, label = t('packField.findings'), list = c.findings, chosen = c.verdicts.map((x) => x.text);
  // A stored word that the pack does not know stays visible, so that it can be turned off.
  const offered = [...new Set([...words, ...chosen])];
  return (
    <>
      <div className="field" role="group" aria-label={label}>
        <span className="field-title" {...hint(t('packHint.findings'), label)}>{label}</span>
        <p className="field-help">{t('packHint.findings')}</p>
        {list.map((f, i) => {
          const path = `${at}[${i}]`, name = f.description || f.id || t('testEdit.entryNumber', { number: i + 1 }), put = (more: Partial<typeof f>) => set({ findings: replaced(list, f.key, more) });
          return (
            <EntryCard key={f.key} open={f.id === ''}>
              <summary dir="auto" {...hint(t('packHint.findingOpen'), name)}>{name}</summary>
              <div className="stack-sm">
                <TextField path={`${path}.description`} long compact label={t('testField.itemDescription')} about={t('packHint.findingAbout')} value={f.description} onChange={(description) => put({ description })} />
                <PlainField path={`${path}.id`} code required label={t('testField.checkId')} about={t('packHint.findingName')} value={f.id} onChange={(id) => put({ id })} />
                <TextRows path={`${path}.keywords`} required rows={f.keywords} label={t('packField.keywords')} about={t('packHint.keywords')} help={t('packHint.keywords')} add={t('testEdit.addKeyword')} length={LIMITS.line} onChange={(keywords) => put({ keywords })} />
                <div className="row-tight"><MoveButtons index={i} count={list.length} name={name} onMove={(to) => set({ findings: moved(list, i, to) })} /><IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={() => set({ findings: without(list, f.key) })} /></div>
              </div>
            </EntryCard>
          );
        })}
        <AddButton path={at} label={t('testEdit.addItem')} about={t('packHint.findings')} onClick={() => set({ findings: [...list, newFinding()] })} />
        <ProblemText path={at} />
      </div>
      <div className="pair-grid">
        <NumberField path={`${AT}.minMatched`} label={t('packField.minMatched')} about={t('packHint.minMatched')} placeholder={String(list.length)} value={c.minMatched} onChange={(minMatched) => set({ minMatched })} />
        <NumberField path={`${AT}.maxFalsePositives`} label={t('packField.maxWrong')} about={t('packHint.maxWrong')} placeholder="0" value={c.maxFalsePositives} onChange={(maxFalsePositives) => set({ maxFalsePositives })} />
      </div>
      <div className="field" role="group" aria-label={t('packField.expectedVerdicts')} data-path={`${AT}.expectedVerdicts`} tabIndex={-1}>
        <span className="field-title" {...hint(t('packHint.expectedVerdicts'), t('packField.expectedVerdicts'))}>{t('packField.expectedVerdicts')}</span>
        <p className="field-help">{t(offered.length > 0 ? 'packHint.expectedVerdicts' : 'packText.noVerdicts')}</p>
        <div className="row">{offered.map((w) => <CheckField key={w} label={w} about={t('packHint.expectedVerdicts')} checked={chosen.includes(w)} onChange={(on) => set({ verdicts: on ? [...c.verdicts, { key: newKey(), text: w }] : c.verdicts.filter((x) => x.text !== w) })} />)}</div>
        {c.verdicts.map((v, i) => <ProblemText key={v.key} path={`${AT}.expectedVerdicts[${i}]`} />)}
        <ProblemText path={`${AT}.expectedVerdicts`} />
      </div>
      <More open={c.matchAnywhere === true || c.sections.length > 0 || c.verdictTag !== '' || c.verdictReader !== ''}>
        <CheckField path={`${AT}.matchAnywhere`} label={t('packField.anywhere')} about={t('packHint.anywhere')} help={t('packHint.anywhere')} checked={c.matchAnywhere === true} onChange={(matchAnywhere) => set({ matchAnywhere })} />
        <TextRows path={`${AT}.findingSections`} rows={c.sections} label={t('packField.sections')} about={t('packHint.sections')} help={t('packHint.sections')} add={t('testEdit.addText')} onChange={(sections) => set({ sections })} />
        <PlainField path={`${AT}.verdictTag`} code label={t('packField.verdictTag')} about={t('packHint.verdictTag')} value={c.verdictTag} onChange={(verdictTag) => set({ verdictTag })} />
        {c.verdictReader !== '' && <PlainField path={`${AT}.verdictReader`} code label={t('packField.verdictReader')} about={t('packHint.verdictReader')} value={c.verdictReader} onChange={(verdictReader) => set({ verdictReader })} />}
      </More>
    </>
  );
}

/** Whether a file of the pack still has a use in a task. */
export function usedIn(d: TaskDraft, path: string): boolean {
  const inside = (folder: string | null) => folder !== null && path.startsWith(`${folder}/`);
  return inside(d.setup) || inside(d.check.overlay) || inside(d.solution) || d.answer === path || d.check.rubric === path || d.attachments.some((a) => a.text === path) || d.check.files.some((f) => f.expected === path);
}
/** Removes a file that no part of the task and nothing else uses. */
export const dropped = (book: Parameters<typeof under>[0], path: string, rest: TaskDraft, shared: (path: string) => boolean) => (shared(path) || usedIn(rest, path) ? book : remove(book, [path]));
