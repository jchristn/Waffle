import { useState, type ReactNode } from 'react';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { columnsOf, isMatrix, isShortList, newNode, VALUE_KINDS, type ValueKind, type ValueNode } from '../../../testcases/jsonValue.ts';
import { useFields } from './EditorContext.ts';
import { AddButton, BareText, IconButton, PlainField, ProblemText, replaced, SelectField, without } from './inputs.tsx';

interface Props { path: string; node: ValueNode; onChange: (node: ValueNode) => void; label: string }

function Kind({ path, node, onChange }: Omit<Props, 'label'>) {
  const { t } = useText();
  return <SelectField path={`${path}#${node.key}.kind`} required label={t('testField.valueKind')} about={t('testHint.valueKind')} choices={VALUE_KINDS.map((k) => ({ value: k, label: t(`dataKind.${k}`) }))} value={node.kind} onChange={(kind) => onChange({ ...newNode(kind as ValueKind, node.name), key: node.key, text: kind === 'text' || kind === 'number' ? (node.kind === 'text' || node.kind === 'number' ? node.text : '') : kind === 'yesNo' ? 'true' : '' })} />;
}

export function Value({ path, node, onChange, label }: Props): ReactNode {
  const { t } = useText();
  const at = `${path}#${node.key}`;
  if (node.kind === 'group' || node.kind === 'list') return <div className="schema-inner"><Entries path={path} node={node} onChange={onChange} label={label} /></div>;
  if (node.kind === 'nothing') return null;
  if (node.kind === 'yesNo') return <SelectField path={at} required label={t('testField.value')} about={t('testHint.argumentValue')} choices={[{ value: 'true', label: t('common.yes') }, { value: 'false', label: t('common.no') }]} value={node.text} onChange={(text) => onChange({ ...node, text })} />;
  return (
    <div className="field">
      <span className="field-title" {...hint(t('testHint.argumentValue'), t('testField.value'))}>{t('testField.value')}</span>
      <BareText path={at} long={node.kind === 'text'} compact label={label === '' ? t('testField.value') : t('testEdit.valueOf', { name: label })} about={t('testHint.argumentValue')} value={node.text} onChange={(text) => onChange({ ...node, text })} />
      <ProblemText path={at} />
    </div>
  );
}

const plain = (n: ValueNode) => n.kind === 'text' || n.kind === 'number' || n.kind === 'yesNo' || n.kind === 'nothing';
/** A new entry like the ones before it, without their texts. */
const alike = (n: ValueNode): ValueNode => ({ ...newNode(n.kind, n.name), children: n.kind === 'group' || (n.kind === 'list' && n.children.every(plain)) ? n.children.map(alike) : [] });

/** A plain value without a label of its own, in a table or a short list. */
export function Cell({ path, node, label, onChange }: Props) {
  const { t } = useText();
  const { placed } = useFields();
  const at = `${path}#${node.key}`;
  if (node.kind === 'nothing') return <span className="muted small">{t('dataKind.nothing')}</span>;
  if (node.kind === 'yesNo') return <select data-path={placed(at)} value={node.text} aria-label={label} {...hint(t('testHint.argumentValue'), label)} onChange={(e) => onChange({ ...node, text: e.target.value })}><option value="true">{t('common.yes')}</option><option value="false">{t('common.no')}</option></select>;
  return <><BareText path={at} long={node.kind === 'text'} compact label={label} about={t('testHint.argumentValue')} value={node.text} onChange={(text) => onChange({ ...node, text })} /><ProblemText path={at} /></>;
}

/** A list of alike things as a table that can be typed into. */
function TableEdit({ path, node, onChange, label }: Props) {
  const { t } = useText();
  const columns = columnsOf(node), first = node.children[0]!;
  const setCell = (r: ValueNode, c: ValueNode, next: ValueNode) => onChange({ ...node, children: replaced(node.children, r.key, { children: replaced(r.children, c.key, next) }) });
  const names = columns ?? first.children.map((_, i) => String(i + 1));
  return (
    <div className="table-scroll grid-edit" role="region" tabIndex={0} aria-label={label || t('tests.dataTable')}>
      <table>
        {columns && <thead><tr>{columns.map((c) => <th key={c} {...hint(t('testHint.gridColumn'), c)}>{c}</th>)}<th {...hint(t('testHint.removeRow'), t('common.remove'))}><span className="sr-only">{t('common.remove')}</span></th></tr></thead>}
        <tbody>{node.children.map((r, y) => (
          <tr key={r.key}>
            {names.map((n, x) => { const c = columns ? r.children.find((v) => v.name === n) : r.children[x], name = t('testEdit.cell', { row: y + 1, column: n }); return <td key={n} {...hint(t('testHint.cell'), name)}>{c && <Cell path={path} node={c} label={name} onChange={(next) => setCell(r, c, next)} />}</td>; })}
            <td {...hint(t('testHint.removeRow'), t('testEdit.removeRow', { number: y + 1 }))}><IconButton icon="close" danger label={t('testEdit.removeRow', { number: y + 1 })} about={t('testHint.removeRow')} onClick={() => onChange({ ...node, children: without(node.children, r.key) })} /></td>
          </tr>
        ))}</tbody>
      </table>
    </div>
  );
}

/** The named values of a group, or the entries of a list. `known` are names that a tool expects. With `only`, names and entries are fixed. */
export default function Entries({ path, node, onChange, label, known, only = false }: Props & { known?: readonly { name: string; kind: ValueKind }[]; only?: boolean }) {
  const { t } = useText();
  const [each, setEach] = useState(false);
  const group = node.kind === 'group', missing = (known ?? []).filter((k) => !node.children.some((c) => c.name === k.name));
  const set = (child: ValueNode, next: ValueNode) => onChange({ ...node, children: replaced(node.children, child.key, next) });
  const flat = node.children.every((r) => r.children.every(plain)), table = !group && flat && (columnsOf(node) !== null || isMatrix(node));
  const short = !group && !table && node.children.length > 0 && (isShortList(node) || node.children.every((c) => plain(c) && c.text.length <= 40)) && node.children.every((c) => c.kind === node.children[0]!.kind);
  const remove = (c: ValueNode) => onChange({ ...node, children: without(node.children, c.key) });
  if (!each && (table || short)) return (
    <div className="stack-sm">
      {table ? <TableEdit path={path} node={node} label={label} onChange={onChange} /> : <div className="short-list">{node.children.map((c, i) => { const name = t('testEdit.entry', { name: label, number: i + 1 }); return <div key={c.key} className="entry"><div className="stack-xs"><Cell path={path} node={c} label={name} onChange={(next) => set(c, next)} /></div><IconButton icon="close" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={() => remove(c)} /></div>; })}</div>}
      <div className="row">
        <AddButton label={t(table ? 'testEdit.addRow' : 'testEdit.addEntry')} about={t('testHint.addEntry')} onClick={() => onChange({ ...node, children: [...node.children, alike(node.children[0]!)] })} />
        <button type="button" className="btn btn-link small" {...hint(t('testHint.eachValue'), t('testEdit.eachValue'))} onClick={() => setEach(true)}>{t('testEdit.eachValue')}</button>
      </div>
    </div>
  );
  return (
    <div className="stack-sm">
      {node.children.map((c, i) => {
        const name = group ? c.name : t('testEdit.entry', { name: label, number: i + 1 }), expected = known?.some((k) => k.name === c.name);
        return (
          <div key={c.key} className="value-row" role="group" aria-label={only ? label : name || t('testField.valueName')}>
            <div className="value-main">
              {group && !only && <PlainField path={`${path}#${c.key}.name`} code required label={t('testField.valueName')} about={t('testHint.argumentName')} value={c.name} readOnly={expected} onChange={(text) => set(c, { ...c, name: text })} />}
              <Kind path={path} node={c} onChange={(next) => set(c, next)} />
              <Value path={path} node={c} label={only ? label : name} onChange={(next) => set(c, next)} />
            </div>
            {!only && <IconButton icon="close" danger label={t('testEdit.removeNamed', { name: name || t('testField.value') })} about={t('testHint.removeEntry')} onClick={() => remove(c)} />}
          </div>
        );
      })}
      {!only && (
        <div className="row">
          {missing.map((k) => <AddButton key={k.name} label={k.name} about={t('testHint.addKnown', { name: k.name })} onClick={() => onChange({ ...node, children: [...node.children, newNode(k.kind, k.name)] })} />)}
          <AddButton label={t(group ? 'testEdit.addValue' : 'testEdit.addEntry')} about={t(group ? 'testHint.addArgument' : 'testHint.addEntry')} onClick={() => onChange({ ...node, children: [...node.children, newNode('text')] })} />
        </div>
      )}
    </div>
  );
}
