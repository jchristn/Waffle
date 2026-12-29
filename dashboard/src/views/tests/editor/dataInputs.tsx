import { useEffect, useMemo, useState, type ReactNode } from 'react';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { splitList } from '../../../testcases/checkers.ts';
import { row, type TextRow } from '../../../testcases/draft.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { newNode, readData, readValue, writeLike, writeValue, type ValueNode } from '../../../testcases/jsonValue.ts';
import { valueNodeProblems } from '../../../testcases/problems.ts';
import { ToolField } from './ToolsSection.tsx';
import { useFields } from './EditorContext.ts';
import { AddButton, IconButton, PlainField, ProblemText, replaced, TextField, without } from './inputs.tsx';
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
function useNodeProblems(path: string, node: ValueNode | null): void {
  const { flag } = useFields();
  const found = JSON.stringify(node ? valueNodeProblems(path, node) : []);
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

/** A setting that is always data: any value, files, calls, inputs with results, or tables with a result. */
export function StoredData({ path, value, onChange, label, about, required, shape, name = '' }: DataProps & { shape: 'value' | 'files' | 'calls' | 'functionTests' | 'programCases'; name?: string }) {
  const { t } = useText();
  const start = () => newNode(shape === 'files' || shape === 'value' ? 'group' : 'list');
  const [root, set] = useKept<ValueNode>(value, (text) => (text === '' ? start() : readValue(text)) ?? start(), (n) => (n.children.length === 0 && (n.kind === 'group' || n.kind === 'list') && shape !== 'value' ? '' : writeValue(n)), onChange);
  useNodeProblems(path, root);
  const change = (child: ValueNode, next: ValueNode) => set({ ...root, children: replaced(root.children, child.key, next) });
  const card = (c: ValueNode, title: string, inner: ReactNode) => (
    <details key={c.key} className="edit-card" open={root.children.length <= 3 || undefined}>
      <summary {...hint(t('testHint.openEntry'), title)}>{title}</summary>
      <div className="stack-sm">{inner}<div><button type="button" className="btn btn-link small" {...hint(t('testHint.removeEntry'), t('testEdit.removeNamed', { name: title }))} onClick={() => set({ ...root, children: without(root.children, c.key) })}>{t('testEdit.removeNamed', { name: title })}</button></div></div>
    </details>
  );
  const add = (child: ValueNode, text: string) => <AddButton label={text} about={t('testHint.addEntry')} onClick={() => set({ ...root, children: [...root.children, child] })} />;
  const part = (title: string, help: string, inner: ReactNode) => <div className="field" role="group" aria-label={title}><span className="field-title" {...hint(help, title)}>{title}</span>{inner}</div>;
  return (
    <div className="field" role="group" aria-label={label} data-path={path} tabIndex={-1}>
      <span className="field-title" {...hint(about, label)}>{label}{required && <span className="required" data-hint={t('form.required')} aria-hidden="true"> *</span>}</span>
      <p className="field-help">{about}</p>
      {shape === 'value' && (root.kind === 'group' || root.kind === 'list' ? <Entries path={path} node={root} label={label} onChange={set} /> : <Value path={path} node={root} label={label} onChange={set} />)}
      {shape === 'files' && <>{root.children.map((c, i) => card(c, c.name || t('testEdit.fileNumber', { number: i + 1 }), (
        <><PlainField path={`${path}#${c.key}.name`} code required label={t('testField.fileName')} about={t('testHint.fileName')} length={LIMITS.line} value={c.name} onChange={(text) => change(c, { ...c, name: text })} />
          {c.kind === 'text' ? <DataField path={`${path}#${c.key}`} label={t('testField.fileText')} about={t('testHint.fileText')} value={c.text} onChange={(text) => change(c, { ...c, text })} /> : <Value path={path} node={c} label={c.name} onChange={(next) => change(c, next)} />}</>
      )))}{add(newNode('text'), t('testEdit.addFile'))}</>}
      {shape === 'calls' && <>{root.children.map((c, i) => { const tool = node(c, 'tool'); return card(c, `${t('testEdit.callNumber', { number: i + 1 })}${tool.text ? `: ${tool.text}` : ''}`, (
        <><ToolField path={`${path}#${c.key}.tool`} required label={t('testField.callTool')} about={t('testHint.callTool')} value={tool.text} onChange={(text) => change(c, withChild(c, { ...newNode('text', 'tool'), text }))} />
          {part(t('testField.callArguments'), t('testHint.callArguments'), <Entries path={path} label={t('testField.callArguments')} node={{ ...node(c, 'arguments'), kind: 'group' }} onChange={(next) => change(c, withChild(c, next))} />)}</>
      )); })}{add({ ...newNode('group'), children: [newNode('text', 'tool'), newNode('group', 'arguments')] }, t('testEdit.addCall'))}</>}
      {shape === 'functionTests' && <>{root.children.map((c, i) => card(c, t('testEdit.entryNumber', { number: i + 1 }), (
        <>{part(t('tests.functionGets', { name }), t('testHint.functionGets'), <Entries path={path} label={t('testField.value')} node={{ ...node(c, 'args'), kind: 'list' }} onChange={(next) => change(c, withChild(c, next))} />)}
          {part(t('tests.functionGives'), t('testHint.functionGives'), <Entries path={path} label={t('tests.functionGives')} only node={{ ...newNode('group'), key: `${c.key} result`, children: [node(c, 'expected')] }} onChange={(next) => change(c, withChild(c, { ...next.children[0]!, name: 'expected' }))} />)}</>
      )))}{add({ ...newNode('group'), children: [newNode('list', 'args'), newNode('text', 'expected')] }, t('testEdit.addTry'))}</>}
      {shape === 'programCases' && <>{root.children.map((c, i) => card(c, t('testEdit.entryNumber', { number: i + 1 }), (
        <>{node(c, 'tables').children.map((x) => <div key={x.key} className="condition"><PlainField path={`${path}#${x.key}.name`} code required label={t('testField.tableName')} about={t('testHint.dataTable')} value={x.name} onChange={(text) => change(c, withChild(c, { ...node(c, 'tables'), children: replaced(node(c, 'tables').children, x.key, { name: text }) }))} /><Rows path={path} table={x} onChange={(next) => change(c, withChild(c, { ...node(c, 'tables'), children: replaced(node(c, 'tables').children, x.key, next) }))} /></div>)}
          <AddButton label={t('testEdit.addTable')} about={t('testHint.addTable')} onClick={() => change(c, withChild(c, { ...node(c, 'tables'), kind: 'group', children: [...node(c, 'tables').children, newTable()] }))} />
          {part(t('tests.programGives'), t('checkArgHelp.cases'), <Rows path={path} table={node(c, 'expected')} onChange={(next) => change(c, withChild(c, next))} />)}</>
      )))}{add({ ...newNode('group'), children: [{ ...newNode('group', 'tables'), children: [newTable()] }, { ...newTable(), name: 'expected' }] }, t('testEdit.addTry'))}</>}
      <ProblemText path={path} />
    </div>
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
