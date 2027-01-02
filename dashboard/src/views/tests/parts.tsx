import { useMemo, useState, type ReactNode } from 'react';
import { Tag } from '../../components/Badge.tsx';
import CopyButton from '../../components/CopyButton.tsx';
import Icon from '../../components/Icon.tsx';
import type { TestTools } from '../../api/types.ts';
import { formatNumber } from '../../i18n/formatters.ts';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { actionSentences, ruleSentence } from '../../testcases/actions.ts';
import { toAction } from '../../testcases/draft.ts';
import { STANDARD_TOOLS } from '../../testcases/fields.ts';
import { columnsOf, heldIn, isMatrix, isShortList, readData, readValue, type ValueNode } from '../../testcases/jsonValue.ts';
import { likeText, speak } from '../../testcases/speak.ts';
import { blocksOf, hasCode, layOut } from '../../testcases/textBlocks.ts';
import { patternsInSchema } from '../../testcases/patterns.ts';
import { limitsFor, type SchemaDraft, type SchemaNode } from '../../testcases/schema.ts';
import { piecesOf } from '../../testcases/values.ts';
import { revealHidden } from '../../components/CodeViewer.tsx';
import { usePatternBook } from './patternBook.ts';

/** Plain text in which each changing value is a chip. */
export function ChipText({ text }: { text: string }) {
  const { t } = useText();
  return <>{piecesOf(text).map((p, i) => (p.value ? <span key={i} className="value-chip" {...hint(t('testHint.chip'), p.text)}>{p.text}</span> : <span key={i}>{revealHidden(p.text)}</span>))}</>;
}

const FIRST = 1500;

function Cut({ text, children }: { text: string; children: (shown: string) => ReactNode }) {
  const { t } = useText();
  const [all, setAll] = useState(false);
  const long = text.length > FIRST * 1.3;
  return (
    <>
      {children(long && !all ? `${text.slice(0, FIRST)}...` : text)}
      {long && <button type="button" className="btn btn-link small" aria-expanded={all} {...hint(t('testHint.showAll'), t(all ? 'tests.showLess' : 'tests.showAll'))} onClick={() => setAll((v) => !v)}>{t(all ? 'tests.showLess' : 'tests.showAll')}</button>}
    </>
  );
}

/** A text as somebody wrote it. A long one is cut until a person asks for all of it. */
export function LongText({ text, code = false }: { text: string; code?: boolean }) {
  return <Cut text={text}>{(shown) => <div className={code ? 'long-text long-code' : 'long-text'} dir="auto"><ChipText text={shown} /></div>}</Cut>;
}

/** What a model reads or writes, as it is. Code in it keeps its columns. */
export function ModelText({ text, code = false }: { text: string; code?: boolean }) {
  return (
    <div className="model-text" data-model-text="">
      <Cut text={layOut(text)}>{(shown) => (code ? [{ code, text: shown }] : blocksOf(shown)).map((b, i) => <div key={i} className={!b.code ? 'long-text' : hasCode(b.text) ? 'long-text long-code code-block' : 'long-text long-code code-block code-wrap'} dir={b.code ? 'ltr' : 'auto'} tabIndex={b.code ? 0 : undefined}><ChipText text={b.code ? layOut(b.text) : b.text} /></div>)}</Cut>
    </div>
  );
}

/** A file, a result or a value: data as names with values, and any other text as it is. */
export function DataText({ text }: { text: string }) {
  const node = useMemo(() => readData(text), [text]);
  return node ? <ReadableValue node={node} /> : <ModelText text={text} code />;
}

const AT_ONCE = 12;

/** The first entries of a long list, and a button for the others. */
export function Some<T>({ list, first = AT_ONCE, children }: { list: readonly T[]; first?: number; children: (shown: readonly T[]) => ReactNode }) {
  const { t } = useText();
  const [all, setAll] = useState(false);
  const long = list.length > first + 1;
  return (
    <>
      {children(long && !all ? list.slice(0, first) : list)}
      {long && <button type="button" className="btn btn-link small" aria-expanded={all} {...hint(t('testHint.showEntries'), t(all ? 'tests.showFewer' : 'tests.showEvery', { count: list.length }))} onClick={() => setAll((v) => !v)}>{t(all ? 'tests.showFewer' : 'tests.showEvery', { count: list.length })}</button>}
    </>
  );
}

/** Data of any shape as names with values, and lists of alike things as tables. Nobody has to read brackets. */
export function ReadableValue({ node }: { node: ValueNode }) {
  const { t } = useText();
  if (node.kind === 'yesNo') return <>{t(node.text === 'true' ? 'common.yes' : 'common.no')}</>;
  if (node.kind === 'nothing') return <span className="muted">{t('dataKind.nothing')}</span>;
  if (node.kind === 'text' || node.kind === 'number') {
    const inner = node.kind === 'text' ? readData(node.text) : null;
    return inner ? <ReadableValue node={inner} /> : node.text === '' ? <span className="muted">{t('tests.emptyText')}</span> : <LongText text={node.text} code={node.text.includes('\n')} />;
  }
  if (node.children.length === 0) return <span className="muted">{t('tests.emptyList')}</span>;
  const held = heldIn(node);
  if (held) return <div className="stack-xs"><span className="muted small" {...hint(t('testHint.holdsData'), t(`tests.${held.says}`))}>{t(`tests.${held.says}`)}</span><ReadableValue node={held.inner} /></div>;
  if (node.kind === 'group') return <dl className="value-group">{node.children.map((c) => <div key={c.key}><dt {...hint(t('testHint.valueName'), c.name)}><ChipText text={c.name} /></dt><dd {...hint(t('testHint.value'), c.name)}><ReadableValue node={c} /></dd></div>)}</dl>;
  if (isShortList(node)) return <Some list={node.children} first={40}>{(shown) => <ul className="value-line">{shown.map((c) => <li key={c.key}><ReadableValue node={c} /></li>)}</ul>}</Some>;
  const columns = columnsOf(node);
  if (columns) return <Table head={columns} rows={node.children.map((r) => columns.map((n) => r.children.find((c) => c.name === n) ?? null))} />;
  if (isMatrix(node)) return <Table rows={node.children.map((r) => r.children)} />;
  return <Some list={node.children}>{(shown) => <ol className="value-list">{shown.map((c) => <li key={c.key}><ReadableValue node={c} /></li>)}</ol>}</Some>;
}

/** Values in rows. A value that a row does not have stays empty. */
export function Table({ head, rows, label }: { head?: readonly string[]; rows: readonly (readonly (ValueNode | null)[])[]; label?: string }) {
  const { t } = useText();
  return (
    <Some list={rows}>{(shown) => (
      <div className="table-scroll data-table" tabIndex={0} role="region" aria-label={label ?? t('tests.dataTable')}>
        <table className="data">
          {head && <thead><tr>{head.map((c, i) => <th key={i} {...hint(t('testHint.gridColumn'), c)}><ChipText text={c} /></th>)}</tr></thead>}
          <tbody>{shown.map((r, y) => <tr key={y}>{r.map((c, x) => <td key={x} {...hint(t(head ? 'testHint.gridCell' : 'testHint.value'), head?.[x] ?? t('testEdit.entryNumber', { number: x + 1 }))}>{c && <ReadableValue node={c} />}</td>)}</tr>)}</tbody>
        </table>
      </div>
    )}</Some>
  );
}

/** A call to a tool: its name and what the model hands over, as stored text or as a value that was read. */
export function ToolCall({ name, args, node: given, step, children }: { name: string; args?: string; node?: ValueNode | null; step?: ReactNode; /** Shown instead of the plain values. */ children?: ReactNode }) {
  const { t } = useText();
  const node = useMemo(() => (given === undefined ? readValue(args ?? '{}') : given), [args, given]);
  return (
    <div className="call-card">
      <div className="row"><Icon name="tool" size={14} /><strong className="mono ltr"><ChipText text={name} /></strong>{step}</div>
      {children ?? (node === null ? <p className="muted small">{t('tests.argumentsKept')}</p> : node.children.length > 0 && <ReadableValue node={node} />)}
    </div>
  );
}

/** A file of a test. It opens to its content. */
export function FileCard({ name, content, open = false }: { name: string; content: string; open?: boolean }) {
  const { t } = useText();
  return (
    <details className="file-card" open={open}>
      <summary {...hint(t('testHint.file'), name)}><Icon name="file" size={14} /><span className="mono ltr wrap-anywhere">{name}</span><span className="muted small nowrap">{t('code.lines', { count: content === '' ? 0 : content.split('\n').length, value: formatNumber(content === '' ? 0 : content.split('\n').length) })}</span></summary>
      <div className="file-body"><CopyButton value={content} name={name} /><DataText text={content} /></div>
    </details>
  );
}

const typesText = (t: ReturnType<typeof useText>['t'], node: SchemaNode): string[] => (node.types.length === 0 ? [t('dataType.any')] : node.types.map((x) => t(`dataType.${x}`)));

/** The rules of one field in words. */
function SchemaLine({ node, name, required, entryOf }: { node: SchemaNode; name?: string; required?: boolean; /** The list whose entries this describes. Empty when it has no name. */ entryOf?: string }) {
  const { t } = useText();
  const book = usePatternBook();
  const facts = [
    ...limitsFor(node.types).filter((l) => node[l] !== '').map((l) => t(`dataLimit.${l}`, { count: Number(node[l]) || 0, value: node[l] })),
    ...(node.pattern ? [t('dataLimit.pattern', { value: likeText(book, node.pattern) })] : []), ...(node.empty ? [t('dataLimit.empty')] : []),
  ];
  return (
    <>
      {/* The first line would only say that there are fields. */}
      {(name !== undefined || !node.types.includes('object') || node.fields.length === 0) && <div className="schema-line">
        {name !== undefined && <strong className="mono ltr">{name}</strong>}
        <span>{typesText(t, node).join(' / ')}</span>
        {required !== undefined && <span className="muted">{t(required ? 'tests.fieldRequired' : 'tests.fieldOptional')}</span>}
        {facts.map((f) => <span key={f} className="muted">{f}</span>)}
        {node.fixed && <span>{t('tests.always')} <bdi className="mono">{node.fixed.text}</bdi></span>}
      </div>}
      {node.description && <p className="muted small" dir="auto">{node.description}</p>}
      {node.choices && <div className="tags">{node.choices.map((c) => <Tag key={c.key} mono help={t('testHint.choice')}>{c.text === '' ? t('tests.emptyText') : c.text}</Tag>)}</div>}
      {(node.fields.length > 0 || node.alsoRequired.length > 0) && (
        <ul className="schema-fields">
          {node.fields.map((f) => <li key={f.key}><SchemaLine node={f.schema} name={f.name} required={f.required} /></li>)}
          {node.alsoRequired.map((n) => <li key={n}><div className="schema-line"><strong className="mono ltr">{n}</strong><span>{t('dataType.any')}</span><span className="muted">{t('tests.fieldRequired')}</span></div></li>)}
        </ul>
      )}
      {node.fields.length > 0 && node.others !== 'unsaid' && node.others !== 'always' && typeof node.others !== 'object' && <p className="muted small">{name !== undefined ? t('tests.noOtherFieldsIn', { name }) : entryOf ? t('tests.noOtherFieldsEach', { name: entryOf }) : t(entryOf === '' ? 'tests.noOtherFieldsAny' : 'tests.noOtherFields')}</p>}
      {typeof node.others === 'object' && <div className="schema-sub"><span className="muted small">{t('tests.otherFields')}</span><SchemaLine node={node.others} entryOf="" /></div>}
      {node.items && <div className="schema-sub"><span className="muted small">{t('tests.eachEntry')}</span><SchemaLine node={node.items} entryOf={name ?? ''} /></div>}
    </>
  );
}

/** The patterns themselves, closed, for people who write patterns. */
export function ExactPatterns({ patterns }: { patterns: readonly string[] }) {
  const { t } = useText();
  if (patterns.length === 0) return null;
  return (
    <details className="exact-pattern">
      <summary {...hint(t('testHint.exactPattern'), t('tests.exactPattern', { count: patterns.length }))}>{t('tests.exactPattern', { count: patterns.length })}</summary>
      <ul className="plain">{patterns.map((p) => <li key={p}><code className="long-text long-code ltr">{p.replace(/^re:/, '')}</code></li>)}</ul>
    </details>
  );
}

/** The shape of data in words. One that has rules without a form is only named. */
export function SchemaView({ schema }: { schema: SchemaDraft }) {
  const { t } = useText();
  if (schema.source === '' && !schema.node) return <p className="muted">{t('tests.noArguments')}</p>;
  if (!schema.node) return <p className="muted">{t('tests.schemaKept')}</p>;
  return <div className="schema-view"><SchemaLine node={schema.node} /><ExactPatterns patterns={patternsInSchema(schema)} /></div>;
}

export const toolAbout = (t: ReturnType<typeof useText>['t'], name: string): string => (STANDARD_TOOLS.some((x) => x.name === name) ? t(`toolAbout.${name}`) : t('testHint.ownTool'));

/** The tools, files and prepared results of a test. */
export function ToolSet({ tools, readSchema }: { tools: TestTools; readSchema: (source: string | null) => SchemaDraft }) {
  const { t } = useText();
  const files = Object.entries(tools.files ?? {});
  return (
    <div className="stack">
      {(tools.tools ?? []).length + (tools.customTools ?? []).length > 0 && (
        <div className="tool-cards">
          {(tools.tools ?? []).map((name) => { const known = STANDARD_TOOLS.find((x) => x.name === name); return <div key={name} className="tool-card"><div className="row"><Icon name="tool" size={14} /><strong className="mono ltr wrap-anywhere">{name}</strong>{known?.destructive && <Tag help={t('testHint.destructive')}>{t('tests.destructive')}</Tag>}</div><p className="muted small">{toolAbout(t, name)}</p></div>; })}
          {(tools.customTools ?? []).map((x) => <div key={x.name} className="tool-card tool-own"><div className="row"><Icon name="tool" size={14} /><strong className="mono ltr wrap-anywhere">{x.name}</strong><Tag help={t('testHint.ownTool')}>{t('tests.ownTool')}</Tag>{x.destructive && <Tag help={t('testHint.destructive')}>{t('tests.destructive')}</Tag>}</div><p className="muted small" dir="auto"><ChipText text={x.description} /></p><SchemaView schema={readSchema(x.parametersSchemaJson)} /></div>)}
        </div>
      )}
      {files.length > 0 && <div className="stack-sm"><h4 {...hint(t('testHint.files'), t('tests.files'))}>{t('tests.files')}</h4>{files.map(([name, content]) => <FileCard key={name} name={name} content={content} />)}</div>}
      {tools.fixture && files.length === 0 && <p className="muted small">{t('tests.storedFiles', { path: tools.fixture })}</p>}
      {(tools.failWrites ?? []).length > 0 && <p className="small">{t('tests.locked')} {tools.failWrites!.map((x) => <Tag key={x} mono help={t('testHint.locked')}>{x}</Tag>)}</p>}
      {(tools.actions ?? []).length > 0 && (
        <div className="stack-sm">
          <h4 {...hint(t('testHint.actions'), t('testEdit.actions'))}>{t('testEdit.actions')}</h4>
          {tools.actions!.map(toAction).map((x) => (
            <div key={x.key} className="call-card">
              {actionSentences(x).map((s, i) => <p key={i} className="small wrap-anywhere" dir="auto">{speak(s)}</p>)}
              {(x.rules ?? []).length > 0 && <ol className="rule-list">{x.rules!.map((r) => { const s = ruleSentence(r); return <li key={r.key} dir="auto">{s && speak(s)}{r.message !== '' && <span className="muted"> {t('tests.ruleAnswer', { text: r.message })}</span>}</li>; })}</ol>}
            </div>
          ))}
        </div>
      )}
      {(tools.scripted ?? []).length > 0 && (
        <div className="stack-sm">
          <h4 {...hint(t('testHint.results'), t('tests.results'))}>{t('tests.results')}</h4>
          {tools.scripted!.map((x, i) => (
            <div key={i} className="call-card">
              <div className="row"><Icon name="tool" size={14} /><strong className="mono ltr">{x.tool}</strong>{x.isError && <Tag help={t('testHint.resultFailed')}>{t('tests.resultFailed')}</Tag>}{x.acts && <Tag help={t('testHint.acts')}>{t('tests.acts')}</Tag>}{x.times !== null && <span className="muted small" {...hint(t('testHint.times'), t('tests.times', { number: x.times }))}>{t('tests.times', { number: x.times })}</span>}{x.exitCode !== null && <span className="muted small">{t('tests.exitCode', { code: String(x.exitCode) })}</span>}</div>
              {x.whenArgumentContains && <p className="muted small">{t('tests.resultWhen')} <bdi className="mono"><ChipText text={x.whenArgumentContains} /></bdi></p>}
              {x.result === '' ? <p className="muted small">{t('tests.emptyText')}</p> : <DataText text={x.result} />}
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
