import type { ReactNode } from 'react';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { newNode, VALUE_KINDS, type ValueKind, type ValueNode } from '../../../testcases/jsonValue.ts';
import { AddButton, BareText, IconButton, PlainField, ProblemText, replaced, SelectField, without } from './inputs.tsx';

interface Props { path: string; node: ValueNode; onChange: (node: ValueNode) => void; label: string }

function Kind({ path, node, onChange }: Omit<Props, 'label'>) {
  const { t } = useText();
  return <SelectField path={`${path}#${node.key}.kind`} required label={t('testField.valueKind')} about={t('testHint.valueKind')} choices={VALUE_KINDS.map((k) => ({ value: k, label: t(`dataKind.${k}`) }))} value={node.kind} onChange={(kind) => onChange({ ...newNode(kind as ValueKind, node.name), key: node.key, text: kind === 'text' || kind === 'number' ? (node.kind === 'text' || node.kind === 'number' ? node.text : '') : kind === 'yesNo' ? 'true' : '' })} />;
}

function Value({ path, node, onChange, label }: Props): ReactNode {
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

/** The named values of a group, or the entries of a list. `known` are names that a tool expects. */
export default function Entries({ path, node, onChange, label, known }: Props & { known?: readonly { name: string; kind: ValueKind }[] }) {
  const { t } = useText();
  const group = node.kind === 'group', missing = (known ?? []).filter((k) => !node.children.some((c) => c.name === k.name));
  const set = (child: ValueNode, next: ValueNode) => onChange({ ...node, children: replaced(node.children, child.key, next) });
  return (
    <div className="stack-sm">
      {node.children.map((c, i) => {
        const name = group ? c.name : t('testEdit.entry', { name: label, number: i + 1 }), expected = known?.some((k) => k.name === c.name);
        return (
          <div key={c.key} className="value-row" role="group" aria-label={name || t('testField.valueName')}>
            <div className="value-main">
              {group && <PlainField path={`${path}#${c.key}.name`} code required label={t('testField.valueName')} about={t('testHint.argumentName')} value={c.name} readOnly={expected} onChange={(text) => set(c, { ...c, name: text })} />}
              <Kind path={path} node={c} onChange={(next) => set(c, next)} />
              <Value path={path} node={c} label={name} onChange={(next) => set(c, next)} />
            </div>
            <IconButton icon="close" danger label={t('testEdit.removeNamed', { name: name || t('testField.value') })} about={t('testHint.removeEntry')} onClick={() => onChange({ ...node, children: without(node.children, c.key) })} />
          </div>
        );
      })}
      <div className="row">
        {missing.map((k) => <AddButton key={k.name} label={k.name} about={t('testHint.addKnown', { name: k.name })} onClick={() => onChange({ ...node, children: [...node.children, newNode(k.kind, k.name)] })} />)}
        <AddButton label={t(group ? 'testEdit.addValue' : 'testEdit.addEntry')} about={t(group ? 'testHint.addArgument' : 'testHint.addEntry')} onClick={() => onChange({ ...node, children: [...node.children, newNode('text')] })} />
      </div>
    </div>
  );
}
