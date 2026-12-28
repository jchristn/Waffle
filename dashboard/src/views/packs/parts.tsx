import { useState, type ReactNode } from 'react';
import { Tag } from '../../components/Badge.tsx';
import CopyButton from '../../components/CopyButton.tsx';
import Icon from '../../components/Icon.tsx';
import { ErrorState, Loading, Notice } from '../../components/States.tsx';
import type { PackApproval, PackCommandLine, PackFileInfo, PackProgram, PackTaskCheck } from '../../api/types.ts';
import { formatBytes, formatDuration, formatList, formatNumber, formatUnit } from '../../i18n/formatters.ts';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { joinCommand } from '../../packs/command.ts';
import { CHECK_TYPES } from '../../packs/draft.ts';
import { MAX_SHOWN } from '../../packs/files.ts';
import { readSchema } from '../../testcases/schema.ts';
import { DataText, LongText, SchemaView, Some } from '../tests/parts.tsx';
import { useFileText, usePackFiles } from './packFiles.ts';

/** Seconds that a command may take when nothing else is said. */
const USUAL_SECONDS = 600;

export function CommandText({ parts }: { parts: readonly string[] }) {
  const { t } = useText();
  return <code className="command-line ltr" data-command="" {...hint(t('packHint.command'), parts[0] ?? '')}>{joinCommand(parts)}</code>;
}

/** A command with what makes it succeed. */
export function CommandCard({ command }: { command: PackCommandLine }) {
  const { t } = useText();
  return (
    <li className="call-card">
      <CommandText parts={[command.executable ?? '', ...(command.arguments ?? [])]} />
      <span className="muted small">{t('packText.commandEnds', { code: String(command.expectedExitCode ?? 0), time: formatDuration((command.timeoutSeconds ?? USUAL_SECONDS) * 1000) })}</span>
    </li>
  );
}
export const Commands = ({ list }: { list: readonly PackCommandLine[] }) => <ul className="call-list">{list.map((c, i) => <CommandCard key={i} command={c} />)}</ul>;

/** The content of a stored file. One that is no text is only named. */
export function FileBody({ file, name = file.path }: { file: PackFileInfo; name?: string }) {
  const { t } = useText();
  const { data, error, reload } = useFileText(file);
  if (!file.text) return <p className="muted small">{t('files.binary')}</p>;
  if (file.sizeBytes > MAX_SHOWN) return <p className="muted small">{t('packText.tooLong')}</p>;
  if (error) return <ErrorState error={error} onRetry={reload} />;
  if (data === null) return <Loading />;
  return <><CopyButton value={data} name={name} />{data === '' ? <p className="muted small">{t('tests.emptyText')}</p> : <div data-model-text=""><DataText text={data} /></div>}</>;
}

/** A file that opens to its content, which is read only then. */
export function PackFileCard({ path, name = path, open = false, children }: { path: string; /** The path as people know it, such as without the folder of the pack. */ name?: string; open?: boolean; children?: ReactNode }) {
  const { t } = useText();
  const { files } = usePackFiles();
  const [shown, setShown] = useState(open);
  const file = files.get(path);
  if (!file) return <div className="file-card"><span className="mono ltr wrap-anywhere">{name}</span> <span className="muted small">{t('packText.fileGone')}</span></div>;
  return (
    <details className="file-card" open={open} onToggle={(e) => { if (e.currentTarget.open) setShown(true); }}>
      <summary {...hint(t('testHint.file'), name)}><Icon name="file" size={14} /><span className="mono ltr wrap-anywhere">{name}</span>{children}{!file.text && <Tag help={t('packHint.binary')}>{t('packText.binary')}</Tag>}<span className="muted small nowrap" {...hint(formatUnit(file.sizeBytes, 'byte'), t('field.sizeBytes'))}>{formatBytes(file.sizeBytes)}</span></summary>
      {shown && <div className="file-body"><FileBody file={file} name={name} /></div>}
    </details>
  );
}

/** Files of a folder of the pack, by the place that they get in the workspace. */
export function FolderFiles({ folder, first, instead }: { folder: string; first?: number; /** Folder whose files take the place of those with the same name. */ instead?: string | null }) {
  const { t } = useText();
  const { files } = usePackFiles();
  const start = `${folder.replace(/\/+$/, '')}/`, list = [...files.keys()].filter((p) => p.startsWith(start) && !(instead && files.has(`${instead.replace(/\/+$/, '')}/${p.slice(start.length)}`)));
  if (list.length === 0) return <p className="muted small">{t('packText.noFiles')}</p>;
  return <Some list={list} first={first}>{(shown) => <>{shown.map((p) => <PackFileCard key={p} path={p} name={p.slice(start.length)} />)}</>}</Some>;
}

/** What the owner of a runner enters. It is the same in every language. */
const ALLOW = 'waffle runner allow pack <folder>';

/** Who may run the pack as it is now, and how a runner gets there. */
export function Approvals({ list }: { list: readonly PackApproval[] }) {
  const { t } = useText();
  if (list.length > 0) return <Notice tone="success">{t('packText.approvedBy', { names: formatList(list.map((x) => `\u2068${x.runnerName}\u2069`)) })}</Notice>;
  return <Notice tone="warning"><strong>{t('packText.notApproved')}</strong> {t('packText.howToApprove')}<div><code className="ltr">{ALLOW}</code></div></Notice>;
}

export function ProgramCards({ list }: { list: readonly PackProgram[] }) {
  return <div className="tool-cards">{list.map((p, i) => <div key={i} className="tool-card"><div className="row"><Icon name="tool" size={14} /><strong className="mono ltr wrap-anywhere">{p.name}</strong></div><CommandText parts={[p.executable ?? '', ...(p.arguments ?? [])]} />{p.hint && <p className="muted small" dir="auto">{p.hint}</p>}</div>)}</div>;
}

export const checkName = (t: ReturnType<typeof useText>['t'], type: string | null): string => (CHECK_TYPES.some((x) => x === type) ? t(`packCheck.${type}`) : t('packCheck.none'));

/** What the check asks for, as a sentence with its values. */
export function useCheckSentence(): (c: PackTaskCheck | null) => string[] {
  const { t } = useText();
  return (c) => {
    if (!c?.type || !CHECK_TYPES.some((x) => x === c.type)) return [t('packCheck.none')];
    if (c.type === 'command') return [t('packSentence.command')];
    if (c.type === 'mutation') return [t('packSentence.mutation')];
    if (c.type === 'byteComparison') return [t('packSentence.byteComparison')];
    if (c.type === 'rubric') return [t('packSentence.rubric'), ...(c.outputSchemaJson || c.outputSchemaName ? [t('packSentence.form')] : [])];
    const count = c.seeded?.length ?? 0, least = c.minMatched ?? count, wrong = c.maxFalsePositives ?? 0;
    return [
      ...(count > 0 ? [least >= count ? t('packSentence.findAll') : t('packSentence.findSome', { least: formatNumber(least), total: formatNumber(count) })] : [t('packSentence.findNothing')]),
      wrong === 0 ? t('packSentence.noWrong') : t('packSentence.someWrong', { total: formatNumber(wrong) }),
      ...((c.expectedVerdicts ?? []).length > 0 ? [t('packSentence.verdict', { words: formatList(c.expectedVerdicts!.map((x) => `\u2068${x}\u2069`), 'disjunction'), tag: `\u2068${c.verdictTag ?? 'VERDICT'}\u2069` })] : []),
    ];
  };
}

/** How the work of a task is checked, in words. */
export function CheckView({ check, setup }: { check: PackTaskCheck | null; setup: string | null }) {
  const { t } = useText();
  const { files } = usePackFiles();
  const sentence = useCheckSentence();
  if (!check?.type) return <p className="muted">{t('packCheck.none')}</p>;
  const rubric = check.rubric ? files.get(check.rubric) : undefined;
  return (
    <div className="stack-sm check-view" data-check={check.type}>
      <div className="row"><Icon name="check" size={14} /><strong {...hint(t(`packCheckAbout.${check.type}`), checkName(t, check.type))}>{checkName(t, check.type)}</strong>{check.type === 'rubric' && <Tag help={t('packHint.judged')}>{t('tests.judged')}</Tag>}</div>
      {sentence(check).map((s) => <p key={s} className="check-sentence">{s}</p>)}
      {check.overlay && <div className="stack-sm">{check.overlay === setup ? <p>{t('packText.startAgain')}</p> : <><h4 {...hint(t('packHint.hidden'), t('packField.hidden'))}>{t('packField.hidden')}</h4><p className="muted small">{t('packText.hiddenHelp')}</p><FolderFiles folder={check.overlay} /></>}</div>}
      {(check.commands ?? []).length > 0 && <><h4 {...hint(t('packHint.commands'), t('packField.commands'))}>{t('packField.commands')}</h4><Commands list={check.commands!} /></>}
      {(check.mutants ?? []).length > 0 && (
        <>
          <h4 {...hint(t('packHint.mistakes'), t('packField.mistakes'))}>{t('packField.mistakes')}</h4>
          <Some list={check.mutants!}>{(shown) => <ul className="call-list">{shown.map((m, i) => (
            <li key={i} className="call-card">
              <div className="row"><strong className="mono ltr wrap-anywhere">{m.id}</strong><span className="muted small">{t('packText.inFile')} <bdi className="mono">{m.file}</bdi></span></div>
              <div className="before-after"><div><span className="muted small" {...hint(t('packHint.find'), t('packField.find'))}>{t('packField.find')}</span><div data-model-text=""><LongText text={m.find ?? ''} code /></div></div><div><span className="muted small" {...hint(t('packHint.replace'), t('packField.replace'))}>{t('packField.replace')}</span>{m.replace ? <div data-model-text=""><LongText text={m.replace} code /></div> : <p className="muted small">{t('tests.emptyText')}</p>}</div></div>
            </li>
          ))}</ul>}</Some>
        </>
      )}
      {(check.files ?? []).map((f, i) => <PackFileCard key={i} path={f.expected ?? ''} name={f.path ?? ''} />)}
      {(check.seeded ?? []).length > 0 && (
        <>
          <h4 {...hint(t('packHint.findings'), t('packField.findings'))}>{t('packField.findings')}</h4>
          <p className="muted small">{t(check.matchAnywhere ? 'packText.anywhere' : 'packText.inEntries')}{(check.findingSections ?? []).length > 0 && ` ${t('packText.underHeadings', { names: formatList(check.findingSections!.map((x) => `\u2068${x}\u2069`), 'disjunction') })}`}</p>
          <Some list={check.seeded!}>{(shown) => <ol className="item-list">{shown.map((f, i) => (
            <li key={i}><span dir="auto">{f.description || <span className="mono">{f.id}</span>}</span><span className="item-words"><span className="muted small">{t('tests.foundBy')}</span> <span className="tags">{(f.keywords ?? []).map((k, n) => <Tag key={n} help={t('packHint.keyword')}>{k}</Tag>)}</span></span></li>
          ))}</ol>}</Some>
        </>
      )}
      {check.rubric && <><h4 {...hint(t('packHint.rubric'), t('packField.rubric'))}>{t('packField.rubric')}</h4>{rubric ? <div className="quoted"><FileBody file={rubric} /></div> : <p className="muted small">{t('packText.fileGone')}</p>}</>}
      {check.outputSchemaJson && <><h4 {...hint(t('packHint.schema'), t('packField.schema'))}>{t('packField.schema')}</h4><SchemaView schema={readSchema(check.outputSchemaJson)} /></>}
      {(check.outputSchemaName || check.verdictReader) && <p className="muted small">{t('packText.fromHost', { name: `\u2068${check.outputSchemaName ?? check.verdictReader}\u2069` })}</p>}
    </div>
  );
}
