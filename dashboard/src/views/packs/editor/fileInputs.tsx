import { useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { Tag } from '../../../components/Badge.tsx';
import Icon from '../../../components/Icon.tsx';
import { ErrorState, Loading } from '../../../components/States.tsx';
import { useFeedback } from '../../../context/FeedbackContext.tsx';
import { useSession } from '../../../context/SessionContext.tsx';
import { formatBytes, formatUnit } from '../../../i18n/formatters.ts';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { duplicate, freePath, MAX_FILE, MAX_SHOWN, pathWrong, remove, rename, under, upload, uploadedText, write, type BookFile } from '../../../packs/files.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { saveBlob } from '../../../utils/save.ts';
import { AddButton, BareText, IconButton, PlainField, ProblemText, SelectField, TextField } from '../../tests/editor/inputs.tsx';
import { DataField } from '../../tests/editor/dataInputs.tsx';
import { useFields } from '../../tests/editor/EditorContext.ts';
import { useFileText } from '../packFiles.ts';
import { useBook } from './BookContext.ts';

/** The text of a file in the form, and what the pack has stored. Null while it loads. */
export function useBookText(file: BookFile | undefined): { text: string | null; before: string | undefined; error: ReturnType<typeof useFileText>['error']; reload: () => void } {
  const { data, error, reload } = useFileText(file?.data === null ? file.from : null);
  const text = !file ? '' : file.typed ?? (file.data !== null ? uploadedText(file.data) : data);
  return { text: text?.replace(/\r\n/g, '\n') ?? null, before: file?.data === null ? data ?? undefined : undefined, error, reload };
}

/** Opens the files of the computer, and gives the chosen ones that are small enough. */
export function UploadButton({ label, about, many = false, onFiles }: { label: string; about: string; many?: boolean; onFiles: (files: { name: string; bytes: Uint8Array }[]) => void }) {
  const { t } = useText();
  const { notify } = useFeedback();
  const input = useRef<HTMLInputElement>(null);
  const read = async (list: FileList | null) => {
    const files = [...(list ?? [])], fits = files.filter((f) => f.size <= MAX_FILE);
    if (fits.length < files.length) notify('error', t('upload.tooLarge', { size: formatBytes(MAX_FILE) }));
    if (fits.length > 0) onFiles(await Promise.all(fits.map(async (f) => ({ name: f.name, bytes: new Uint8Array(await f.arrayBuffer()) }))));
    if (input.current) input.current.value = '';
  };
  return (
    <>
      <button type="button" className="btn btn-small" {...hint(`${about}\n${t('packHint.uploadLimit', { size: formatBytes(MAX_FILE) })}`, label)} onClick={() => input.current?.click()}><Icon name="upload" size={13} />{label}</button>
      <input ref={input} type="file" hidden multiple={many} aria-label={label} onChange={(e) => void read(e.target.files)} />
    </>
  );
}

/** Replaces and downloads the content of a file. */
function ContentButtons({ file }: { file: BookFile }) {
  const { t } = useText();
  const { api } = useSession();
  const { notifyError } = useFeedback();
  const { change, packId } = useBook();
  const name = file.path.split('/').at(-1) ?? file.path;
  const download = async () => {
    try { saveBlob(file.from && file.typed === null ? await api.packFile(packId, file.from.id) : new Blob([file.data === null ? file.typed ?? '' : Uint8Array.from(atob(file.data), (c) => c.charCodeAt(0))]), name); } catch (e) { notifyError(e); }
  };
  return <div className="row"><UploadButton label={t('packText.replaceFile')} about={t('packHint.replaceFile')} onFiles={([f]) => { if (f) change((b) => upload(b, file.path, f.bytes)); }} /><button type="button" className="btn btn-small" {...hint(t('packHint.downloadFile'), t('common.download'))} onClick={() => void download()}><Icon name="download" size={13} />{t('common.download')}</button></div>;
}

/** The content of a file: a text to change, or only its name and size. */
export function FileContent({ file, label, buttons = true }: { file: BookFile; label?: string; buttons?: boolean }) {
  const { t } = useText();
  const { change } = useBook();
  const { text, before, error, reload } = useBookText(file);
  const path = `file:${file.path}`, name = label ?? t('testField.fileText'), kept = file.data === null ? file.from : null;
  return (
    <div className="stack-sm">
      {!file.text ? <p className="muted small">{t('files.binary')} {t('packText.binaryHelp')}</p>
        : file.sizeBytes > MAX_SHOWN ? <p className="muted small">{t('packText.tooLong')}</p>
          : error ? <ErrorState error={error} onRetry={reload} />
            : text === null ? <Loading />
              : <div data-file=""><BareText path={path} value={text} label={name} about={t('packHint.fileText')} long code length={LIMITS.text} onChange={(next) => change((b) => write(b, file.path, next, before))} /></div>}
      {(kept?.byteOrderMark || kept?.lineEnding === 'crlf' || kept?.lineEnding === 'mixedLines') && <p className="muted small">{[...(kept.lineEnding === 'crlf' || kept.lineEnding === 'mixedLines' ? [t(`lineEnding.${kept.lineEnding}`)] : []), ...(kept.byteOrderMark ? [t('lineEnding.byteOrderMark')] : [])].join(' ')}</p>}
      <ProblemText path={path} />
      {buttons && <ContentButtons file={file} />}
    </div>
  );
}

/** The name of a file. The file moves only when the new name can be used. */
function FileName({ file, folder }: { file: BookFile; folder: string }) {
  const { t } = useText();
  const { book, change } = useBook();
  const { flag } = useFields();
  const start = folder === '' ? '' : `${folder}/`, now = file.path.slice(start.length), place = `name:${file.key}`;
  const [typed, setTyped] = useState(now);
  const taken = [...book.values()].some((f) => f.key !== file.key && f.path.toLowerCase() === `${start}${typed}`.toLowerCase());
  const wrong = typed === '' ? 'validation.required' : pathWrong(typed) ? 'packCode.packPathUnsafe' : taken ? 'testProblem.twice' : null;
  useEffect(() => { flag(place, wrong ? [{ path: place, key: wrong }] : []); return () => flag(place, []); }, [flag, place, wrong]);
  return <PlainField path={place} code required label={t('testField.fileName')} about={t('packHint.fileName')} length={512} value={typed} onChange={(next) => { setTyped(next); const to = `${start}${next}`; if (!pathWrong(next) && ![...book.values()].some((f) => f.key !== file.key && f.path.toLowerCase() === to.toLowerCase())) change((b) => { const at = [...b.values()].find((f) => f.key === file.key); return at ? rename(b, at.path, to) : b; }); }} />;
}

/** One file as a card that opens to its name and content. */
export function FileEdit({ file, folder, onRemove, note, fixed = false }: { file: BookFile; folder: string; onRemove: () => void; note?: ReactNode; /** The name is no matter of this form. */ fixed?: boolean }) {
  const { t } = useText();
  const { shared } = useBook();
  const isNew = file.from === null || file.from.path !== file.path;
  const [open, setOpen] = useState(isNew && file.sizeBytes === 0);
  const name = folder === '' ? file.path : file.path.slice(folder.length + 1);
  return (
    <div className="with-remove file-edit">
      <details className="edit-card" open={open} onToggle={(e) => { if (e.target === e.currentTarget) setOpen(e.currentTarget.open); }}>
        <summary {...hint(t('testHint.file'), name)}><span className="mono ltr wrap-anywhere">{name}</span> <span className="muted small nowrap" {...hint(formatUnit(file.sizeBytes, 'byte'), t('field.sizeBytes'))}>{formatBytes(file.sizeBytes)}</span> {file.typed !== null || file.data !== null || isNew ? <Tag help={t('packHint.changed')}>{t('packText.changed')}</Tag> : null}{shared(file.path) && <Tag help={t('packHint.shared')}>{t('packText.shared')}</Tag>}{!file.text && <Tag help={t('packHint.binary')}>{t('packText.binary')}</Tag>}</summary>
        {open && <div className="stack-sm">{note}{!fixed && <FileName file={file} folder={folder} />}<FileContent file={file} /></div>}
      </details>
      <IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('packHint.removeFile')} onClick={onRemove} />
    </div>
  );
}

/** Files of a folder: add, upload, rename, change and remove. The folder itself is nothing a person has to know. */
export function FolderEdit({ path, folder, wanted, label, about, from, onChange }: {
  /** Place of the folder for problems. */
  path: string; folder: string | null; /** Folder to make when the first file comes. */ wanted: string; label: string; about: string;
  /** Files that can be taken as a start, by the name they get. */
  from?: ReadonlyMap<string, string>;
  /** The folder was made, or is empty now. */
  onChange: (folder: string | null) => void;
}) {
  const { t } = useText();
  const { book, change } = useBook();
  const id = useMemo(() => `list-${path}`, [path]);
  const files = under(book, folder), all = files.length > 40 ? files.slice(0, 40) : files, [more, setMore] = useState(false);
  const target = folder ?? wanted;
  const add = (make: (b: typeof book) => typeof book) => { change(make); if (folder === null) onChange(target); };
  const offered = from ? [...from].filter(([name]) => !files.some((f) => f.name === name)) : [];
  return (
    <div className="field" role="group" aria-labelledby={id}>
      <span id={id} className="field-title" {...hint(about, label)}>{label}</span>
      {files.length === 0 && <p className="muted small">{t('packText.noFiles')}</p>}
      {(more ? files : all).map(({ file }) => <FileEdit key={file.key} file={file} folder={target} onRemove={() => { change((b) => remove(b, [file.path])); if (files.length === 1) onChange(null); }} />)}
      {!more && all.length < files.length && <button type="button" className="btn btn-link small" {...hint(t('testHint.showEntries'), t('tests.showAll'))} onClick={() => setMore(true)}>{t('tests.showEvery', { count: files.length })}</button>}
      <div className="row">
        <AddButton path={path} label={t('testEdit.addFile')} about={t('packHint.addFile')} onClick={() => add((b) => write(b, freePath(b, `${target}/new-file.txt`), ''))} />
        <UploadButton many label={t('packText.uploadFiles')} about={t('packHint.uploadFiles')} onFiles={(list) => add((b) => list.reduce((next, f) => upload(next, `${target}/${f.name.replace(/[\\:*?"<>|]/g, '-').replace(/[. ]+$/, '') || 'file'}`, f.bytes), b))} />
      </div>
      {offered.length > 0 && <SelectField path={`${path}#start`} label={t('packField.startFrom')} about={t('packHint.startFrom')} empty={t('packText.chooseFile')} choices={offered.map(([name]) => ({ value: name, label: name }))} value="" onChange={(name) => { const source = from?.get(name); if (source) add((b) => duplicate(b, source, `${target}/${name}`)); }} />}
      <ProblemText path={path} />
    </div>
  );
}

/** One text that is stored as a file of its own, such as the questions for a judge. */
export function TextFile({ path, file: at, wanted, label, about, placeholder, required, data = false, onChange }: { path: string; file: string | null; wanted: string; label: string; about: string; placeholder?: string; required?: boolean; /** Data in it is changed as names with values. */ data?: boolean; onChange: (path: string | null) => void }) {
  const { t } = useText();
  const { book, change, shared } = useBook();
  const file = at === null ? undefined : book.get(at);
  const { text, before, error, reload } = useBookText(file);
  if (error) return <ErrorState error={error} onRetry={reload} />;
  if (text === null && file?.text) return <div className="field"><span className="field-title" {...hint(about, label)}>{label}</span><Loading /></div>;
  if (file && (!file.text || file.sizeBytes > MAX_SHOWN)) return <div className="field"><span className="field-title" {...hint(about, label)}>{label}</span><FileContent file={file} /><ProblemText path={path} /></div>;
  const help = at !== null && shared(at) ? t('packHint.shared') : undefined;
  const store = (next: string) => {
    if (next === '') { if (at !== null) { if (!shared(at)) change((b) => remove(b, [at])); onChange(null); } return; }
    const target = at ?? freePath(book, wanted);
    change((b) => write(b, target, next, before));
    if (at === null) onChange(target);
  };
  if (data) return <><DataField code={false} path={path} label={label} about={about} value={text ?? ''} onChange={store} />{help && <p className="field-help">{help}</p>}</>;
  return <TextField path={path} long required={required} label={label} about={about} placeholder={placeholder} help={help} value={text ?? ''} onChange={store} />;
}
