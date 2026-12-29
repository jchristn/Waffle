import { useState } from 'react';
import Icon from '../../../components/Icon.tsx';
import { Notice } from '../../../components/States.tsx';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { newKey } from '../../../testcases/keys.ts';
import { limitsFor, newField, newSchema, SCHEMA_TYPES, startSchema, withTypes, type SchemaDraft, type SchemaField, type SchemaNode, type SchemaType } from '../../../testcases/schema.ts';
import { PatternField } from './patternInputs.tsx';
import { useFields } from './EditorContext.ts';
import { AddButton, CheckField, IconButton, MoveButtons, moved, NumberField, PlainField, ProblemText, replaced, SelectField, without } from './inputs.tsx';

interface NodeProps { path: string; node: SchemaNode; onChange: (node: SchemaNode) => void }

/** Limits, allowed values and a description. Rarely needed, so they are folded away while they are empty. */
function Rules({ path, node, onChange }: NodeProps) {
  const { t } = useText();
  const limits = limitsFor(node.types), simple = node.types.some((x) => x === 'string' || x === 'integer' || x === 'number');
  const set = limits.some((l) => node[l] !== '') || node.choices !== null || node.pattern !== '' || node.description !== '' || node.empty;
  const [open, setOpen] = useState(set);
  return (
    <details open={open} onToggle={(e) => setOpen(e.currentTarget.open)}>
      <summary {...hint(t('testHint.schemaRules'), t('testEdit.schemaRules'))}>{t('testEdit.schemaRules')}</summary>
      {open && (
        <div className="stack-sm">
          <PlainField path={`${path}description`} label={t('testField.fieldDescription')} about={t('testHint.fieldDescription')} length={10000} value={node.description} onChange={(description) => onChange({ ...node, description })} />
          {limits.length > 0 && <div className="pair-grid">{limits.map((l) => <NumberField key={l} path={`${path}${l}`} label={t(`schemaLimit.${l}`)} about={t(`schemaLimitHelp.${l}`)} value={node[l]} onChange={(text) => onChange({ ...node, [l]: text })} />)}</div>}
          {node.types.includes('string') && <PatternField path={`${path}pattern`} label={t('testField.schemaPattern')} about={t('testHint.schemaPattern')} value={node.pattern} onChange={(pattern) => onChange({ ...node, pattern })} />}
          {simple && (
            <div className="field" role="group" aria-label={t('testEdit.choices')}>
              <span className="field-title" {...hint(t('testHint.choices'), t('testEdit.choices'))}>{t('testEdit.choices')}</span>
              {node.choices?.map((c, i) => (
                <div key={c.key} className="entry">
                  <input type="text" dir="auto" maxLength={10000} value={c.text} aria-label={t('testEdit.entry', { name: t('testEdit.choices'), number: i + 1 })} {...hint(t('testHint.choice'), t('testEdit.choices'))} onChange={(e) => onChange({ ...node, choices: replaced(node.choices!, c.key, { text: e.target.value, raw: undefined }) })} />
                  <IconButton icon="close" danger label={t('testEdit.removeNamed', { name: c.text || t('testEdit.choices') })} about={t('testHint.removeEntry')} onClick={() => { const rest = without(node.choices!, c.key); onChange({ ...node, choices: rest.length > 0 ? rest : null }); }} />
                </div>
              ))}
              <AddButton label={t('testEdit.addChoice')} about={t('testHint.choices')} path={`${path}choices`} onClick={() => onChange({ ...node, choices: [...(node.choices ?? []), { key: newKey(), text: '' }] })} />
              <ProblemText path={`${path}choices`} />
            </div>
          )}
          {node.fixed && <p className="small">{t('tests.always')} <bdi className="mono">{node.fixed.text}</bdi></p>}
          {node.types.length > 0 && <CheckField checked={node.empty} label={t('testEdit.mayBeEmpty')} about={t('testHint.mayBeEmpty')} onChange={(empty) => onChange({ ...node, empty })} />}
        </div>
      )}
    </details>
  );
}

function TypeField({ path, node, onChange }: NodeProps) {
  const { t } = useText();
  const now = node.types.length === 1 ? node.types[0]! : node.types.length === 0 ? 'any' : 'several';
  const choices = [...SCHEMA_TYPES.map((x) => ({ value: x as string, label: t(`dataType.${x}`) })), { value: 'any', label: t('dataType.any') }, ...(now === 'several' ? [{ value: 'several', label: node.types.map((x) => t(`dataType.${x}`)).join(' / ') }] : [])];
  return <SelectField path={`${path}type`} required label={t('testField.dataType')} about={t('testHint.dataType')} choices={choices} value={now} onChange={(v) => { if (v !== 'several') onChange(withTypes(node, v === 'any' ? [] : [v as SchemaType])); }} />;
}

/** What belongs to a list or a group: its fields, or the rule for each entry. */
function Inside({ path, node, onChange }: NodeProps) {
  const { t } = useText();
  const object = node.types.includes('object') || node.fields.length > 0;
  const setField = (f: SchemaField, more: Partial<SchemaField>) => onChange({ ...node, fields: replaced(node.fields, f.key, more) });
  return (
    <>
      {object && (
        <div className="stack-sm">
          {node.fields.map((f, i) => {
            const at = `${path}fields[${i}]`, name = f.name || t('testEdit.fieldNumber', { number: i + 1 });
            return (
              <div key={f.key} className="schema-field" role="group" aria-label={name}>
                <div className="schema-row">
                  <PlainField path={`${at}.name`} code required label={t('testField.fieldName')} about={t('testHint.fieldName')} value={f.name} onChange={(text) => setField(f, { name: text })} />
                  <TypeField path={`${at}.`} node={f.schema} onChange={(schema) => setField(f, { schema })} />
                  <CheckField checked={f.required} label={t('testEdit.fieldRequired')} about={t('testHint.fieldRequired')} onChange={(required) => setField(f, { required })} />
                  <div className="row-tight"><MoveButtons index={i} count={node.fields.length} name={name} onMove={(to) => onChange({ ...node, fields: moved(node.fields, i, to) })} /><IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeField')} onClick={() => onChange({ ...node, fields: without(node.fields, f.key) })} /></div>
                </div>
                <Inside path={`${at}.`} node={f.schema} onChange={(schema) => setField(f, { schema })} />
                <Rules path={`${at}.`} node={f.schema} onChange={(schema) => setField(f, { schema })} />
              </div>
            );
          })}
          <AddButton label={t('testEdit.addField')} about={t('testHint.addField')} onClick={() => onChange({ ...node, fields: [...node.fields, newField()] })} />
          {typeof node.others === 'object' ? <p className="muted small">{t('testEdit.othersKept')}</p> : <CheckField checked={node.others !== 'never'} label={t('testEdit.otherFields')} about={t('testHint.otherFields')} onChange={(on) => onChange({ ...node, others: on ? 'always' : 'never' })} />}
        </div>
      )}
      {node.types.includes('array') && (
        <div className="schema-inner stack-sm">
          <span className="field-title" {...hint(t('testHint.eachEntry'), t('tests.eachEntry'))}>{t('tests.eachEntry')}</span>
          {node.items ? <><TypeField path={`${path}items.`} node={node.items} onChange={(items) => onChange({ ...node, items })} /><Inside path={`${path}items.`} node={node.items} onChange={(items) => onChange({ ...node, items })} /><Rules path={`${path}items.`} node={node.items} onChange={(items) => onChange({ ...node, items })} /></> : <AddButton label={t('testEdit.addEntryRule')} about={t('testHint.eachEntry')} onClick={() => onChange({ ...node, items: newSchema('string') })} />}
        </div>
      )}
    </>
  );
}

/** Builds the shape of data as a list of fields. Rules that it has no form for are kept as they are and only named. */
export default function SchemaBuilder({ path, schema, onChange, args = false }: { path: string; schema: SchemaDraft; onChange: (schema: SchemaDraft) => void; /** The fields are the arguments of a tool. */ args?: boolean }) {
  const { t } = useText();
  const { placed } = useFields();
  const { node } = schema, at = `${path}#`;
  if (!node) {
    const kept = schema.source !== '';
    return (
      <div className="stack-sm">
        {kept ? <Notice>{t('testEdit.schemaKept')}</Notice> : <p className="muted small">{t('tests.noArguments')}</p>}
        <AddButton path={path} label={t(kept ? 'testEdit.schemaNew' : 'testEdit.addArguments')} about={t(kept ? 'testHint.schemaNew' : 'testHint.addArguments')} onClick={() => onChange(startSchema())} />
        <ProblemText path={path} />
      </div>
    );
  }
  const set = (next: SchemaNode) => onChange({ source: schema.source, node: next, changed: true });
  return (
    <div className="stack-sm" data-path={placed(path)}>
      {!args && <><TypeField path={at} node={node} onChange={set} />{!node.types.includes('object') && <Rules path={at} node={node} onChange={set} />}</>}
      <Inside path={at} node={node} onChange={set} />
      {args && <div><button type="button" className="btn btn-link small" {...hint(t('testHint.noArguments'), t('testEdit.noArguments'))} onClick={() => onChange({ source: '', node: null, changed: false })}><Icon name="close" size={12} />{t('testEdit.noArguments')}</button></div>}
      <ProblemText path={path} />
    </div>
  );
}
