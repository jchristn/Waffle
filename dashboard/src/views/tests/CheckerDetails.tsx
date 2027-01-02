import type { ReactNode } from 'react';
import { Tag } from '../../components/Badge.tsx';
import Icon from '../../components/Icon.tsx';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { splitList, type CheckerArg, type CheckerSpec, type ReadArg } from '../../testcases/checkers.ts';
import { readData, readGrid, readValue, type GridCell, type ValueNode } from '../../testcases/jsonValue.ts';
import { alternatives, isPattern } from '../../testcases/sentenceParts.ts';
import { examplesOf } from '../../testcases/patterns.ts';
import { blockKind, readTask } from '../../testcases/markdownBlocks.ts';
import { likeText } from '../../testcases/speak.ts';
import { DataText, FileCard, LongText, ModelText, ReadableValue, Some, Table, ToolCall } from './parts.tsx';
import { usePatternBook } from './patternBook.ts';

const find = (node: ValueNode | null | undefined, name: string): ValueNode | undefined => node?.children.find((c) => c.name === name);

/** The texts that one keyword stands for, with "or" between them. */
export function KeywordChips({ text }: { text: string }) {
  const { t } = useText();
  const book = usePatternBook();
  const fits = isPattern(text), found = fits ? examplesOf(book, text, 2) : [], parts = found.length > 0 ? found : fits ? [likeText(book, text)] : alternatives(text);
  return <span className="keyword">{parts.map((p, i) => <span key={i}>{i > 0 && <span className="muted small"> {t('tests.or')} </span>}<Tag help={t(fits ? 'testHint.similar' : 'testHint.keyword')}>{found.length > 0 ? t('tests.similar', { text: p }) : p}</Tag></span>)}</span>;
}

/** Tables with their names, as a program gets or gives them. */
function DataTable({ node, name }: { node: ValueNode; name: string }) {
  const { t } = useText();
  const columns = find(node, 'columns')?.children.map((c) => c.text), rows = find(node, 'rows')?.children;
  if (!columns || !rows) return <ReadableValue node={node} />;
  return <div className="stack-xs"><span className="muted small" {...hint(t('testHint.dataTable'), name)}>{name}</span><Table head={columns} rows={rows.map((r) => r.children)} label={name} /></div>;
}

/** What the arguments of a wanted call must be. A text may be a pattern, which is shown by what fits it. */
function Wanted({ node }: { node: ValueNode }) {
  const { t } = useText();
  return <dl className="value-group">{node.children.map((c) => <div key={c.key}><dt {...hint(t('testHint.valueName'), c.name)}>{c.name}</dt><dd {...hint(t('testHint.value'), c.name)}>{c.kind === 'text' && isPattern(c.text) ? <KeywordChips text={c.text} /> : <ReadableValue node={c} />}</dd></div>)}</dl>;
}

/** Calls of tools. With `fits`, a text among the arguments can be a pattern. */
function CallList({ node, fits = false }: { node: ValueNode; fits?: boolean }) {
  return <ol className="call-list">{node.children.map((c) => { const args = find(c, 'arguments') ?? null; return <li key={c.key}><ToolCall name={find(c, 'tool')?.text ?? ''} node={args}>{fits && args && args.children.length > 0 ? <Wanted node={args} /> : undefined}</ToolCall></li>; })}</ol>;
}

/** What a function gets and what it must give, one card for each try. */
function FunctionTests({ node, name }: { node: ValueNode; name: string }) {
  const { t } = useText();
  return <Some list={node.children} first={3}>{(shown) => shown.map((c) => (
    <div key={c.key} className="call-card function-test">
      <div className="stack-xs"><span className="muted small" {...hint(t('testHint.functionGets'), name)}>{t('tests.functionGets', { name })}</span>{(find(c, 'args')?.children ?? []).map((a) => <ReadableValue key={a.key} node={a} />)}{(find(c, 'args')?.children.length ?? 0) === 0 && <span className="muted">{t('tests.emptyList')}</span>}</div>
      <div className="stack-xs"><span className="muted small" {...hint(t('testHint.functionGives'), t('tests.functionGives'))}>{t('tests.functionGives')}</span>{find(c, 'expected') && <ReadableValue node={find(c, 'expected')!} />}</div>
    </div>
  ))}</Some>;
}

/** One part of a Markdown document: its kind, and what stands in it. */
function Block({ node }: { node: ValueNode }) {
  const { t } = useText();
  const kind = blockKind(node), inner = kind && find(node, kind);
  if (!kind || !inner) return <ReadableValue node={node} />;
  const name = t(`markdownBlock.${kind}`), text = find(node, 'text')?.text ?? '';
  return (
    <div className="stack-xs">
      <span className="muted small" {...hint(t('testHint.markdownBlock'), name)}>{name}{(kind === 'h' || kind === 'free' || (kind === 'code' && inner.text !== '')) && <>: <bdi>{inner.text}</bdi></>}</span>
      {kind === 'h' && <strong dir="auto">{text}</strong>}
      {kind === 'code' && <ModelText text={text} code />}
      {kind === 'table' && (inner.children.length > 0 && inner.children.every((r) => r.kind === 'list') ? <Table head={inner.children[0]!.children.map((c) => c.text)} rows={inner.children.slice(1).map((r) => r.children)} label={name} /> : <ReadableValue node={inner} />)}
      {kind === 'list' && <ReadableValue node={inner} />}
      {kind === 'tasks' && <ul className="plain">{inner.children.map((c) => { const task = readTask(c.text); return <li key={c.key} dir="auto"><Icon name={task?.done ? 'check' : 'minus'} size={13} /> {task ? task.text : c.text} <span className="muted small">{task && t(task.done ? 'markdownBlock.done' : 'markdownBlock.open')}</span></li>; })}</ul>}
    </div>
  );
}

function Drawn({ arg, text, read }: { arg: CheckerArg; text: string; read: ReadArg }): ReactNode {
  const { t } = useText();
  switch (arg.shape) {
    case 'grid': { const grid = readGrid(text); return grid ? <Table head={(grid[0] ?? []).map((c) => c ?? '')} rows={grid.slice(1).map((r) => r.map((c) => readCell(c)))} label={t(`checkArg.${arg.label}`)} /> : <DataText text={text} />; }
    case 'files': { const node = readData(text); return node ? <div className="stack-sm">{node.children.map((c) => <FileCard key={c.key} name={c.name} content={c.text} open={node.children.length === 1} />)}</div> : <DataText text={text} />; }
    case 'calls': { const node = readData(text); return node ? <CallList node={node} /> : <DataText text={text} />; }
    case 'functionTests': { const node = readData(text); return node ? <FunctionTests node={node} name={read('function')} /> : <DataText text={text} />; }
    case 'testSets': { const node = readData(text); return node ? <div className="stack">{node.children.map((c) => <FunctionTests key={c.key} node={c} name={c.name} />)}</div> : <DataText text={text} />; }
    case 'ways': { const node = readData(text); return node ? <div className="stack-sm">{node.children.map((w, i) => <div key={w.key} className="stack-xs">{node.children.length > 1 && <span className="muted small" {...hint(t('testHint.way'), t('testEdit.wayNumber', { number: i + 1 }))}>{t('testEdit.wayNumber', { number: i + 1 })}</span>}<CallList node={w} fits /></div>)}</div> : <DataText text={text} />; }
    case 'codes': { const node = readData(text); return node ? <Some list={node.children} first={3}>{(shown) => <ol className="value-list">{shown.map((c) => <li key={c.key}><ModelText text={c.text} code /></li>)}</ol>}</Some> : <DataText text={text} />; }
    case 'rowSets': { const node = readData(text); return node ? <ol className="value-list">{node.children.map((c) => <li key={c.key}>{c.children.length === 0 ? <span className="muted">{t('tests.noRows')}</span> : <ReadableValue node={c} />}</li>)}</ol> : <DataText text={text} />; }
    case 'matrix': { const node = readData(text); return node && node.children.length === 0 ? <span className="muted">{t('tests.noRows')}</span> : <DataText text={text} />; }
    case 'records': { const node = readData(text); return node ? <div className="stack-sm">{node.children.map((c) => <div key={c.key} className="call-card"><div className="row"><Icon name="file" size={14} /><strong className="mono ltr wrap-anywhere">{c.name}</strong></div><ReadableValue node={c} /></div>)}</div> : <DataText text={text} />; }
    case 'blocks': { const node = readData(text); return node ? <ol className="value-list">{node.children.map((c) => <li key={c.key}><Block node={c} /></li>)}</ol> : <DataText text={text} />; }
    case 'programCases': {
      const node = readData(text);
      return node ? <Some list={node.children} first={1}>{(shown) => shown.map((c) => (
        <div key={c.key} className="call-card">{(find(c, 'tables')?.children ?? []).map((x) => <DataTable key={x.key} node={x} name={x.name} />)}{find(c, 'expected') && <DataTable node={find(c, 'expected')!} name={t('tests.programGives')} />}</div>
      ))}</Some> : <DataText text={text} />;
    }
    case 'rows': return <Table rows={splitList(text, arg.sep === ',' ? '\n' : arg.sep).map((r) => r.split(',').map((c) => readCell(c.trim())))} label={t(`checkArg.${arg.label}`)} />;
    case 'names': return <Some list={splitList(text, arg.sep)} first={20}>{(shown) => <span className="tags">{shown.map((x, i) => <Tag key={i} mono help={t(`checkArgHelp.${arg.label}`)}>{x}</Tag>)}</span>}</Some>;
    case 'value': { const node = readValue(text); return node ? <ReadableValue node={node} /> : <LongText text={text} />; }
    default: return <div className="quoted"><ModelText text={text} code={arg.shape === 'code'} /></div>;
  }
}
const readCell = (text: GridCell): ValueNode => ({ key: text ?? 'nothing', name: '', kind: text === null ? 'nothing' : 'text', text: text ?? '', children: [] });

/** What the sentence of a checker cannot hold: tables, files, calls and long texts. */
export default function CheckerDetails({ spec, read }: { spec: CheckerSpec; read: ReadArg }) {
  const { t } = useText();
  const tool = (spec.id === 'toolCallMatch' || spec.id === 'recordedCall') && read('expected') !== '';
  if (tool) return <ToolCall name={read('tool')} node={readValue(read('expected'))} />;
  return <>{spec.args(read).filter((a) => a.detail && read(a.name) !== '').map((a) => <div key={a.name} className="stack-sm"><span className="muted small" {...hint(t(`checkArgHelp.${a.label}`), t(`checkArg.${a.label}`))}>{t(`checkArg.${a.label}`)}</span><Drawn arg={a} text={read(a.name)} read={read} /></div>)}</>;
}
