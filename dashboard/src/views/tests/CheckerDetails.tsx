import type { ReactNode } from 'react';
import { Tag } from '../../components/Badge.tsx';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { splitList, type CheckerArg, type CheckerSpec, type ReadArg } from '../../testcases/checkers.ts';
import { readData, readGrid, readValue, type ValueNode } from '../../testcases/jsonValue.ts';
import { alternatives, isPattern } from '../../testcases/sentenceParts.ts';
import { examplesOf } from '../../testcases/patterns.ts';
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

function Drawn({ arg, text, read }: { arg: CheckerArg; text: string; read: ReadArg }): ReactNode {
  const { t } = useText();
  switch (arg.shape) {
    case 'grid': { const grid = readGrid(text); return grid ? <Table head={grid[0] ?? []} rows={grid.slice(1).map((r) => r.map((c) => readCell(c)))} label={t(`checkArg.${arg.label}`)} /> : <DataText text={text} />; }
    case 'files': { const node = readData(text); return node ? <div className="stack-sm">{node.children.map((c) => <FileCard key={c.key} name={c.name} content={c.text} open={node.children.length === 1} />)}</div> : <DataText text={text} />; }
    case 'calls': { const node = readData(text); return node ? <ol className="call-list">{node.children.map((c) => <li key={c.key}><ToolCall name={find(c, 'tool')?.text ?? ''} node={find(c, 'arguments') ?? null} /></li>)}</ol> : <DataText text={text} />; }
    case 'functionTests': {
      const node = readData(text), name = read('function');
      return node ? <Some list={node.children} first={3}>{(shown) => shown.map((c) => (
        <div key={c.key} className="call-card function-test">
          <div className="stack-xs"><span className="muted small" {...hint(t('testHint.functionGets'), name)}>{t('tests.functionGets', { name })}</span>{(find(c, 'args')?.children ?? []).map((a) => <ReadableValue key={a.key} node={a} />)}{(find(c, 'args')?.children.length ?? 0) === 0 && <span className="muted">{t('tests.emptyList')}</span>}</div>
          <div className="stack-xs"><span className="muted small" {...hint(t('testHint.functionGives'), t('tests.functionGives'))}>{t('tests.functionGives')}</span>{find(c, 'expected') && <ReadableValue node={find(c, 'expected')!} />}</div>
        </div>
      ))}</Some> : <DataText text={text} />;
    }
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
const readCell = (text: string): ValueNode => ({ key: text, name: '', kind: 'text', text, children: [] });

/** What the sentence of a checker cannot hold: tables, files, calls and long texts. */
export default function CheckerDetails({ spec, read }: { spec: CheckerSpec; read: ReadArg }) {
  const { t } = useText();
  const tool = (spec.id === 'toolCallMatch' || spec.id === 'recordedCall') && read('expected') !== '';
  if (tool) return <ToolCall name={read('tool')} node={readValue(read('expected'))} />;
  return <>{spec.args(read).filter((a) => a.detail && read(a.name) !== '').map((a) => <div key={a.name} className="stack-sm"><span className="muted small" {...hint(t(`checkArgHelp.${a.label}`), t(`checkArg.${a.label}`))}>{t(`checkArg.${a.label}`)}</span><Drawn arg={a} text={read(a.name)} read={read} /></div>)}</>;
}
