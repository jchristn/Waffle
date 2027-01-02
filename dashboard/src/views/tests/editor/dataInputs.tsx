import { useEffect, useMemo, useState, type ReactNode } from 'react';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { splitList } from '../../../testcases/checkers.ts';
import { row, type TextRow } from '../../../testcases/draft.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { isMatrix, newNode, readData, readGrid, readValue, writeLike, writeValue, type ValueNode } from '../../../testcases/jsonValue.ts';
import { BLOCK_KINDS, blockKind, newBlock, readTask, writeTask, type BlockKind } from '../../../testcases/markdownBlocks.ts';
import { valueNodeProblems } from '../../../testcases/problems.ts';
import { ToolField } from './ToolsSection.tsx';
import { useFields } from './EditorContext.ts';
import Grid from './GridEdit.tsx';
import { AddButton, BareText, IconButton, MoveButtons, moved, NumberField, PlainField, ProblemText, replaced, SelectField, TextField, without } from './inputs.tsx';
import Entries, { Cell, Value } from './ValueBuilder.tsx';

/** Keeps what a stored text cannot hold yet, such as an entry that is still empty, for as long as the text stays the same. */
function useKept<T>(value: string, read: (text: string) => T, write: (next: T) => string, onChange: (text: string) => void): [T, (next: T) => void] {
  const [kept, setKept] = useState<{ text: string; held: T } | null>(null);
  // Keys of new rows must not change with every drawing.
  // eslint-disable-next-line react-hooks/exhaustive-deps
  const fresh = useMemo(() => read(value), [value]);
  return [kept?.text === value ? kept.held : fresh, (held) => { const text = write(held); setKept({ text, held }); onChange(text); }];
}

/** Tells the form about names that stand twice and numbers that are none, which the stored text cannot show. */
function useNodeProblems(path: string, node: ValueNode | null, fits = false): void {
  const { flag } = useFields();
  const found = JSON.stringify(node ? valueNodeProblems(path, node, fits) : []);
  useEffect(() => { flag(path, JSON.parse(found) as ReturnType<typeof valueNodeProblems>); return () => flag(path, []); }, [flag, path, found]);
}

/** A text that may be data. Data is changed as names with values, and any other text as a text. */
export function DataField({ path, value, onChange, label, about, code = true, length = LIMITS.text }: { path: string; value: string; onChange: (text: string) => void; label: string; about: string; code?: boolean; length?: number }) {
  const { t } = useText();
  const { placed } = useFields();
  const [typing, setTyping] = useState(false);
  const [node, setNode] = useKept<ValueNode | null>(value, readData, (n) => (n ? writeLike(n, value) : ''), onChange);
  const shown = typing ? null : node;
  useNodeProblems(path, shown);
  // The field stays a text while somebody types in it, also when the text becomes data for a moment.
  if (!shown) return <div className="stack-sm" onFocus={() => setTyping(true)} onBlur={() => setTyping(false)}><TextField path={path} long code={code} label={label} about={about} length={length} value={value} onChange={onChange} />{value === '' && <AddButton label={t('testEdit.startData')} about={t('testHint.startData')} onClick={() => { setTyping(false); setNode(newNode('group')); }} />}</div>;
  return (
    <div className="field" role="group" aria-label={label} data-path={placed(path)} tabIndex={-1}>
      <span className="field-title" {...hint(about, label)}>{label}</span>
      <Value path={path} node={shown} label={label} onChange={setNode} />
      <div><button type="button" className="btn btn-link small" {...hint(t('testHint.startText'), t('testEdit.startText'))} onClick={() => onChange('')}>{t('testEdit.startText')}</button></div>
      <ProblemText path={path} />
    </div>
  );
}

const node = (n: ValueNode | undefined, name: string): ValueNode => n?.children.find((c) => c.name === name) ?? newNode('list', name);
const withChild = (n: ValueNode, child: ValueNode): ValueNode => ({ ...n, children: n.children.some((c) => c.name === child.name) ? n.children.map((c) => (c.name === child.name ? child : c)) : [...n.children, child] });

export interface DataProps { path: string; value: string; onChange: (text: string) => void; label: string; about: string; required?: boolean }

export type DataShape = 'value' | 'files' | 'calls' | 'functionTests' | 'programCases' | 'records' | 'codes' | 'matrix' | 'rowSets' | 'testSets' | 'ways' | 'blocks';
const GROUPS: readonly DataShape[] = ['value', 'files', 'records', 'testSets'];

/** A setting that is always data, such as files, calls, inputs with results, or tables. */
export function StoredData({ path, value, onChange, label, about, required, shape, name = '' }: DataProps & { shape: DataShape; name?: string }) {
  const { t } = useText();
  const start = () => newNode(GROUPS.includes(shape) ? 'group' : 'list');
  // No rows at all can be the right result, so an empty table is stored.
  const [root, set] = useKept<ValueNode>(value, (text) => (text === '' ? start() : readValue(text)) ?? start(), (n) => (n.children.length === 0 && (n.kind === 'group' || n.kind === 'list') && shape !== 'value' && shape !== 'matrix' ? '' : writeValue(n)), onChange);
  useNodeProblems(path, root, shape === 'ways');
  return (
    <div className="field" role="group" aria-label={label} data-path={path} tabIndex={-1}>
      <span className="field-title" {...hint(about, label)}>{label}{required && <span className="required" data-hint={t('form.required')} aria-hidden="true"> *</span>}</span>
      <p className="field-help">{about}</p>
      <NodeEdit path={path} root={root} set={set} shape={shape} name={name} label={label} />
      <ProblemText path={path} />
    </div>
  );
}

/** The entries of data with a known shape, one card for each. */
function NodeEdit({ path, root, set, shape, name, label, fits = false }: { path: string; /** Whether texts of wanted calls can be patterns. */ fits?: boolean; root: ValueNode; set: (next: ValueNode) => void; shape: DataShape; name: string; label: string }): ReactNode {
  const { t } = useText();
  const change = (child: ValueNode, next: ValueNode) => set({ ...root, children: replaced(root.children, child.key, next) });
  const card = (c: ValueNode, title: string, inner: ReactNode) => {
    const at = root.children.indexOf(c);
    return (
      <details key={c.key} className="edit-card" open={root.children.length <= 3 || undefined}>
        <summary {...hint(t('testHint.openEntry'), title)}>{title}</summary>
        <div className="stack-sm">{inner}<div className="row spread"><button type="button" className="btn btn-link small" {...hint(t('testHint.removeEntry'), t('testEdit.removeNamed', { name: title }))} onClick={() => set({ ...root, children: without(root.children, c.key) })}>{t('testEdit.removeNamed', { name: title })}</button>{root.kind === 'list' && <span className="row-tight"><MoveButtons index={at} count={root.children.length} name={title} onMove={(to) => set({ ...root, children: moved(root.children, at, to) })} /></span>}</div></div>
      </details>
    );
  };
  const add = (child: () => ValueNode, text: string) => <AddButton label={text} about={t('testHint.addEntry')} onClick={() => set({ ...root, children: [...root.children, child()] })} />;
  const part = (title: string, help: string, inner: ReactNode) => <div className="field" role="group" aria-label={title}><span className="field-title" {...hint(help, title)}>{title}</span>{inner}</div>;
  const fileName = (c: ValueNode) => <PlainField path={`${path}#${c.key}.name`} code required label={t('testField.fileName')} about={t('testHint.fileName')} length={LIMITS.line} value={c.name} onChange={(text) => change(c, { ...c, name: text })} />;
  const number = (key: string, c: ValueNode) => t(key, { number: root.children.indexOf(c) + 1 });
  switch (shape) {
    case 'value': return root.kind === 'group' || root.kind === 'list' ? <Entries path={path} node={root} label={label} onChange={set} /> : <Value path={path} node={root} label={label} onChange={set} />;
    case 'matrix': return <Matrix path={path} node={root} label={label} onChange={set} />;
    case 'files': return <>{root.children.map((c) => card(c, c.name || number('testEdit.fileNumber', c), (
      <>{fileName(c)}{c.kind === 'text' ? <DataField path={`${path}#${c.key}`} label={t('testField.fileText')} about={t('testHint.fileText')} value={c.text} onChange={(text) => change(c, { ...c, text })} /> : <Value path={path} node={c} label={c.name} onChange={(next) => change(c, next)} />}</>
    )))}{add(() => newNode('text'), t('testEdit.addFile'))}</>;
    case 'records': return <>{root.children.map((c) => card(c, c.name || number('testEdit.fileNumber', c), (
      <>{fileName(c)}{part(t('testField.newValues'), t('testHint.newValues'), c.kind === 'group' ? <Entries path={path} node={c} label={t('testField.newValues')} onChange={(next) => change(c, next)} /> : <Value path={path} node={c} label={c.name} onChange={(next) => change(c, next)} />)}</>
    )))}{add(() => ({ ...newNode('group'), children: [newNode('text')] }), t('testEdit.addFile'))}</>;
    case 'codes': return <>{root.children.map((c) => { const title = number('testEdit.entryNumber', c); return card(c, title, c.kind === 'text' ? <TextField path={`${path}#${c.key}`} long code label={title} about={t('testHint.codeEntry')} value={c.text} onChange={(text) => change(c, { ...c, text })} /> : <Value path={path} node={c} label={title} onChange={(next) => change(c, next)} />); })}{add(() => newNode('text'), t('testEdit.addEntry'))}</>;
    case 'rowSets': return <>{root.children.map((c) => { const title = number('testEdit.entryNumber', c); return card(c, title, <Matrix path={path} node={c} label={title} onChange={(next) => change(c, next)} />); })}{add(() => newNode('list'), t('testEdit.addEntry'))}</>;
    case 'testSets': return <>{root.children.map((c) => card(c, c.name || number('testEdit.entryNumber', c), (
      <><PlainField path={`${path}#${c.key}.name`} code required label={t('checkArg.function')} about={t('checkArgHelp.function')} value={c.name} onChange={(text) => change(c, { ...c, name: text })} /><NodeEdit path={path} root={c} set={(next) => change(c, next)} shape="functionTests" name={c.name || t('checkArg.function')} label={c.name} /></>
    )))}{add(() => newNode('list'), t('testEdit.addFunction'))}</>;
    case 'ways': return <>{root.children.map((c) => { const title = number('testEdit.wayNumber', c); return card(c, title, <NodeEdit path={path} root={c} set={(next) => change(c, next)} shape="calls" name="" label={title} fits />); })}{add(() => ({ ...newNode('list'), children: [newWanted()] }), t('testEdit.addWay'))}</>;
    case 'calls': return <>{root.children.map((c) => { const tool = node(c, 'tool'); return card(c, `${number('testEdit.callNumber', c)}${tool.text ? `: ${tool.text}` : ''}`, (
      <><ToolField path={`${path}#${c.key}.tool`} required label={t('testField.callTool')} about={t('testHint.callTool')} value={tool.text} onChange={(text) => change(c, withChild(c, { ...newNode('text', 'tool'), text }))} />
        {part(t('testField.callArguments'), t('testHint.callArguments'), <Entries path={path} fits={fits} label={t('testField.callArguments')} node={{ ...node(c, 'arguments'), kind: 'group' }} onChange={(next) => change(c, withChild(c, next))} />)}</>
    )); })}{add(newWanted, t('testEdit.addCall'))}</>;
    case 'functionTests': return <>{root.children.map((c) => card(c, number('testEdit.entryNumber', c), (
      <>{part(t('tests.functionGets', { name }), t('testHint.functionGets'), <Entries path={path} label={t('testField.value')} node={{ ...node(c, 'args'), kind: 'list' }} onChange={(next) => change(c, withChild(c, next))} />)}
        {part(t('tests.functionGives'), t('testHint.functionGives'), <Entries path={path} label={t('tests.functionGives')} only node={{ ...newNode('group'), key: `${c.key} result`, children: [node(c, 'expected')] }} onChange={(next) => change(c, withChild(c, { ...next.children[0]!, name: 'expected' }))} />)}</>
    )))}{add(() => ({ ...newNode('group'), children: [newNode('list', 'args'), newNode('text', 'expected')] }), t('testEdit.addTry'))}</>;
    case 'programCases': return <>{root.children.map((c) => card(c, number('testEdit.entryNumber', c), (
      <>{node(c, 'tables').children.map((x) => <div key={x.key} className="condition"><PlainField path={`${path}#${x.key}.name`} code required label={t('testField.tableName')} about={t('testHint.dataTable')} value={x.name} onChange={(text) => change(c, withChild(c, { ...node(c, 'tables'), children: replaced(node(c, 'tables').children, x.key, { name: text }) }))} /><Rows path={path} table={x} onChange={(next) => change(c, withChild(c, { ...node(c, 'tables'), children: replaced(node(c, 'tables').children, x.key, next) }))} /></div>)}
        <AddButton label={t('testEdit.addTable')} about={t('testHint.addTable')} onClick={() => change(c, withChild(c, { ...node(c, 'tables'), kind: 'group', children: [...node(c, 'tables').children, newTable()] }))} />
        {part(t('tests.programGives'), t('checkArgHelp.cases'), <Rows path={path} table={node(c, 'expected')} onChange={(next) => change(c, withChild(c, next))} />)}</>
    )))}{add(() => ({ ...newNode('group'), children: [{ ...newNode('group', 'tables'), children: [newTable()] }, { ...newTable(), name: 'expected' }] }), t('testEdit.addTry'))}</>;
    default: return (
      <>
        {root.children.map((c) => { const kind = blockKind(c); return card(c, `${number('testEdit.partNumber', c)}${kind ? `: ${t(`markdownBlock.${kind}`)}` : ''}`, <BlockEdit path={path} block={c} kind={kind} onChange={(next) => change(c, { ...next, key: c.key })} />); })}
        {add(() => newBlock('h'), t('testEdit.addPart'))}
      </>
    );
  }
}
const newWanted = (): ValueNode => ({ ...newNode('group'), children: [newNode('text', 'tool'), newNode('group', 'arguments')] });

/** Rows of values without names for the columns. */
function Matrix({ path, node: m, label, onChange }: { path: string; node: ValueNode; label: string; onChange: (node: ValueNode) => void }) {
  const { t } = useText();
  const table = isMatrix(m), width = m.children[0]?.children.length ?? 0;
  if (m.children.length === 0) return <div className="stack-xs"><p className="muted small">{t('tests.noRows')}</p><AddButton label={t('testEdit.addRow')} about={t('testHint.addRow')} onClick={() => onChange({ ...m, kind: 'list', children: [{ ...newNode('list'), children: [newNode('text')] }] })} /></div>;
  return (
    <div className="stack-sm">
      <Entries path={path} node={m} label={label} onChange={onChange} />
      {table && (
        <div className="row">
          <AddButton label={t('testEdit.addColumn')} about={t('testHint.addColumn')} onClick={() => onChange({ ...m, children: m.children.map((r) => ({ ...r, children: [...r.children, newNode('text')] })) })} />
          {width > 1 && <button type="button" className="btn btn-small" {...hint(t('testHint.removeColumn'), t('testEdit.removeColumn'))} onClick={() => onChange({ ...m, children: m.children.map((r) => ({ ...r, children: r.children.slice(0, -1) })) })}>{t('testEdit.removeColumn')}</button>}
        </div>
      )}
    </div>
  );
}

/** One part of a Markdown document. A part that this form does not know is shown as names with values. */
function BlockEdit({ path, block, kind, onChange }: { path: string; block: ValueNode; kind: BlockKind | null; onChange: (block: ValueNode) => void }) {
  const { t } = useText();
  const at = `${path}#${block.key}`, inner = kind ? node(block, kind) : null, text = node(block, 'text'), put = (child: ValueNode) => onChange(withChild(block, child));
  const choose = <SelectField path={`${at}.kind`} required label={t('testField.blockKind')} about={t('testHint.markdownBlock')} choices={BLOCK_KINDS.map((k) => ({ value: k, label: t(`markdownBlock.${k}`) }))} value={kind ?? ''} onChange={(next) => onChange(newBlock(next as BlockKind))} />;
  if (!kind || !inner) return <>{choose}<Value path={path} node={block} label={t('testField.value')} onChange={onChange} /></>;
  const words = (code: boolean) => <TextField path={`${at}.text`} long={code} code={code} label={t('testField.text')} about={t('testHint.blockText')} value={text.text} onChange={(next) => put({ ...text, kind: 'text', text: next })} />;
  const grid = kind === 'table' && readGrid(writeValue(inner)) !== null;
  return (
    <>
      {choose}
      {(kind === 'h' || kind === 'free') && <NumberField path={`${path}#${inner.key}`} required label={t(kind === 'h' ? 'testField.blockLevel' : 'testField.blockSentences')} about={t(kind === 'h' ? 'testHint.blockLevel' : 'testHint.blockSentences')} value={inner.text} onChange={(next) => put({ ...inner, kind: 'number', text: next })} />}
      {kind === 'code' && <PlainField path={`${path}#${inner.key}`} code label={t('testField.blockLanguage')} about={t('testHint.blockLanguage')} value={inner.text} onChange={(next) => put({ ...inner, text: next })} />}
      {(kind === 'h' || kind === 'code') && words(kind === 'code')}
      {kind === 'table' && (grid ? <Grid path={`${at}.table`} label={t('testField.table')} about={t('checkArgHelp.wantedTable')} value={writeValue(inner)} onChange={(next) => { const read = readValue(next); if (read) put({ ...read, name: 'table', key: inner.key }); }} /> : <Entries path={path} node={inner} label={t('testField.table')} onChange={put} />)}
      {kind === 'list' && <Entries path={path} node={inner} label={t('markdownBlock.list')} onChange={put} />}
      {kind === 'tasks' && (
        <div className="stack-sm">
          {inner.children.map((c, i) => {
            const task = readTask(c.text), name = t('testEdit.entry', { name: t('markdownBlock.tasks'), number: i + 1 }), store = (next: string) => put({ ...inner, children: replaced(inner.children, c.key, { text: next }) });
            return (
              <div key={c.key} className="entry">
                <label className="check" {...hint(t('testHint.taskDone'), t('markdownBlock.done'))}><input type="checkbox" checked={task?.done === true} aria-label={`${name}: ${t('markdownBlock.done')}`} onChange={(e) => store(writeTask(e.target.checked, task?.text ?? c.text))} /></label>
                <BareText path={`${path}#${c.key}`} label={name} about={t('testHint.blockText')} value={task?.text ?? c.text} onChange={(next) => store(writeTask(task?.done ?? false, next))} />
                <IconButton icon="close" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={() => put({ ...inner, children: without(inner.children, c.key) })} />
              </div>
            );
          })}
          <AddButton label={t('testEdit.addEntry')} about={t('testHint.addEntry')} onClick={() => put({ ...inner, children: [...inner.children, { ...newNode('text'), text: writeTask(false, '') }] })} />
        </div>
      )}
    </>
  );
}

const newTable = (): ValueNode => ({ ...newNode('group'), children: [{ ...newNode('list', 'columns'), children: [newNode('text')] }, { ...newNode('list', 'rows'), children: [{ ...newNode('list'), children: [newNode('text')] }] }] });

/** A table whose columns and rows are stored apart. The first line of the form has the names of the columns. */
function Rows({ path, table, onChange }: { path: string; table: ValueNode; onChange: (table: ValueNode) => void }) {
  const { t } = useText();
  const columns = node(table, 'columns'), rows = node(table, 'rows');
  const store = (names: ValueNode[], list: ValueNode[]) => onChange(withChild(withChild({ ...table, kind: 'group' }, { ...columns, kind: 'list', children: names }), { ...rows, kind: 'list', children: list }));
  const empty = (like?: ValueNode) => newNode(like?.kind === 'number' ? 'number' : 'text');
  return (
    <div className="stack-sm">
      <div className="table-scroll grid-edit grid-head" role="region" tabIndex={0} aria-label={table.name || t('tests.dataTable')}>
        <table>
          <tbody>
            <tr>{columns.children.map((c, x) => <td key={c.key} {...hint(t('testHint.columnName'), t('testEdit.columnName', { number: x + 1 }))}><Cell path={path} node={c} label={t('testEdit.columnName', { number: x + 1 })} onChange={(next) => store(replaced(columns.children, c.key, next), rows.children)} /></td>)}<td {...hint(t('testHint.columnName'), t('testField.columns'))} /></tr>
            {rows.children.map((r, y) => (
              <tr key={r.key}>
                {r.children.map((c, x) => { const name = t('testEdit.cell', { row: y + 1, column: columns.children[x]?.text || String(x + 1) }); return <td key={c.key} {...hint(t('testHint.cell'), name)}><Cell path={path} node={c} label={name} onChange={(next) => store(columns.children, replaced(rows.children, r.key, { children: replaced(r.children, c.key, next) }))} /></td>; })}
                <td {...hint(t('testHint.removeRow'), t('testEdit.removeRow', { number: y + 1 }))}><IconButton icon="close" danger label={t('testEdit.removeRow', { number: y + 1 })} about={t('testHint.removeRow')} onClick={() => store(columns.children, without(rows.children, r.key))} /></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <div className="row">
        <AddButton label={t('testEdit.addRow')} about={t('testHint.addRow')} onClick={() => store(columns.children, [...rows.children, { ...newNode('list'), children: columns.children.map((_, x) => empty(rows.children[0]?.children[x])) }])} />
        <AddButton label={t('testEdit.addColumn')} about={t('testHint.addColumn')} onClick={() => store([...columns.children, newNode('text')], rows.children.map((r) => ({ ...r, children: [...r.children, newNode('text')] })))} />
        {columns.children.length > 1 && <button type="button" className="btn btn-small" {...hint(t('testHint.removeColumn'), t('testEdit.removeColumn'))} onClick={() => store(columns.children.slice(0, -1), rows.children.map((r) => ({ ...r, children: r.children.slice(0, columns.children.length - 1) })))}>{t('testEdit.removeColumn')}</button>}
      </div>
    </div>
  );
}

/** The rows of a list that is stored as one text. A text with the separator in it becomes several rows. */
export function useRows(value: string, sep: string, onChange: (text: string) => void): [TextRow[], (rows: TextRow[]) => void] {
  const [rows, set] = useKept<TextRow[]>(value, (text) => splitList(text, sep).map(row), (list) => list.map((x) => x.text.trim()).filter((x) => x !== '').join(sep), onChange);
  return [rows, (next) => set(next.flatMap((x) => (x.text.includes(sep) ? x.text.split(sep).map((text, i) => (i === 0 ? { ...x, text } : row(text))) : [x])))];
}
