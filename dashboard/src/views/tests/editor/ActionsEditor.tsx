import { useRef, type ReactNode } from 'react';
import Icon from '../../../components/Icon.tsx';
import { hint, valueHelp } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { ACTION_KINDS, actionSentences, RULE_KINDS, ruleSentence } from '../../../testcases/actions.ts';
import { fixedValue, newAction, newField, newRule, toolNames, type DraftAction, type DraftField, type DraftRule, type FieldValue } from '../../../testcases/draft.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { newNode } from '../../../testcases/jsonValue.ts';
import { newKey } from '../../../testcases/keys.ts';
import { FIELD_RULES } from '../../../testcases/problems.ts';
import { speak } from '../../../testcases/speak.ts';
import { argumentsOf } from '../../../testcases/toolArgs.ts';
import { useEditor } from './EditorContext.ts';
import { AddButton, IconButton, MoveButtons, moved, NumberField, PlainField, ProblemText, replaced, SelectField, TextField, TextRows, without } from './inputs.tsx';
import { ToolField } from './ToolsSection.tsx';
import { DataField } from './dataInputs.tsx';
import Entries from './ValueBuilder.tsx';

type Change = (make: (list: DraftAction[]) => DraftAction[]) => void;

/** What the tools do with the files of a conversation, one card for each. A card says in sentences what its fields mean. */
export default function ActionsEditor({ actions, onChange }: { actions: readonly DraftAction[]; onChange: Change }) {
  const { t } = useText();
  const { draft, toggle } = useEditor();
  const add = () => {
    const names = toolNames(draft), taken = new Set(actions.map((a) => a.tool)), next = newAction(names.find((n) => !taken.has(n)) ?? names[0] ?? '');
    onChange((list) => [...list, next]);
    toggle(next.key, true);
  };
  return (
    <div className="stack-sm">
      <h3 {...hint(t('testHint.actions'), t('testEdit.actions'))}>{t('testEdit.actions')}</h3>
      <p className="muted small">{t('testEdit.actionsHelp')}</p>
      {actions.length > 0 && <ul className="checks">{actions.map((x, i) => <ActionCard key={x.key} action={x} index={i} count={actions.length} onChange={onChange} />)}</ul>}
      <AddButton path="tools.actions" label={t('testEdit.addAction')} about={t('testHint.actions')} onClick={add} />
    </div>
  );
}

function ActionCard({ action: x, index, count, onChange }: { action: DraftAction; index: number; count: number; onChange: Change }) {
  const { t, label } = useText();
  const { opened, toggle, draft } = useEditor();
  const at = `tools.actions[${index}]`, open = opened.has(x.key), title = x.tool === '' ? t('testEdit.actionNumber', { number: index + 1 }) : `${x.tool}: ${label('testToolAction', x.kind)}`;
  const set = (more: Partial<DraftAction>) => onChange((list) => replaced(list, x.key, more));
  // Fields that the new kind does not have go away. What two kinds share stays.
  const setKind = (kind: string) => { const writes = kind === 'update' || kind === 'create'; set({ kind, path: kind === 'check' ? '' : x.path, where: kind === 'read' ? x.where : null, fields: kind === 'read' ? x.fields : null, set: writes ? x.set ?? [newField()] : null, append: writes ? x.append : null, newId: kind === 'create' ? x.newId : '', rules: kind === 'check' ? x.rules ?? [newRule()] : null }); };
  const said = actionSentences(x), rules = x.kind === 'check' ? (x.rules ?? []).map(ruleSentence) : [], known = argumentsOf(draft, x.tool).map((a) => a.name);
  return (
    <li className={open ? 'check-card check-open' : 'check-card'}>
      <div className="check-head">
        <Icon name="tool" size={16} />
        <div className="stack-xs">
          <strong className="wrap-anywhere" {...hint(valueHelp('testToolAction', x.kind), title)}>{title}</strong>
          {said.length === 0 ? <p className="muted small">{t('testEdit.actionFillIn')}</p> : said.map((s, i) => <p key={i} className="check-sentence" dir="auto">{speak(s)}</p>)}
          {rules.length > 0 && <ol className="rule-list">{rules.map((s, i) => <li key={x.rules![i]!.key} dir="auto">{s ? speak(s) : <span className="muted">{t('testEdit.unfinished')}</span>}</li>)}</ol>}
        </div>
        <span className="row-tight">
          <button type="button" className="btn btn-small" aria-expanded={open} aria-label={`${t(open ? 'common.close' : 'common.edit')}: ${title}`} {...hint(t('testHint.editAction'), t(open ? 'common.close' : 'common.edit'))} onClick={() => toggle(x.key, !open)}>{t(open ? 'common.close' : 'common.edit')}</button>
          <MoveButtons index={index} count={count} name={title} onMove={(to) => onChange((list) => moved(list, index, to))} />
          <IconButton icon="trash" danger label={t('testEdit.removeNamed', { name: title })} about={t('testHint.removeAction')} onClick={() => onChange((list) => without(list, x.key))} />
        </span>
      </div>
      {open && (
        <div className="check-body check-fields">
          <div className="pair-grid">
            <ToolField path={`${at}.tool`} required label={t('testField.callTool')} about={t('testHint.actionTool')} value={x.tool} onChange={(tool) => set({ tool })} />
            <SelectField path={`${at}.kind`} required label={t('testField.actionKind')} about={t('testHint.actionKind')} choices={ACTION_KINDS.map((k) => ({ value: k, label: label('testToolAction', k) }))} value={x.kind} onChange={setKind} help={valueHelp('testToolAction', x.kind)} />
          </div>
          {x.kind !== 'check' && <GivenText path={`${at}.path`} required names={x.kind === 'create' ? ['new', ...known] : known} label={t(x.where ? 'testField.folder' : 'testField.record')} about={t(x.where ? 'testHint.folder' : x.kind === 'create' ? 'testHint.newRecord' : 'testHint.record')} placeholder={x.where ? 'orders' : x.kind === 'create' ? 'orders/{new}.json' : 'orders/{order_id}.json'} value={x.path} onChange={(path) => set({ path })} />}
          {x.kind === 'create' && <PlainField path={`${at}.newId`} code label={t('testField.newId')} about={t('testHint.newId')} help={t('testEdit.newIdHelp')} value={x.newId} onChange={(newId) => set({ newId })} />}
          {(x.kind === 'read' || x.where) && <Fields path={`${at}.where`} title={t('testField.where')} about={t('testHint.where')} help={t('testHint.where')} add={t('testEdit.addWhere')} names={known} list={x.where ?? []} onChange={(list) => set({ where: list.length === 0 ? null : list })} />}
          {x.kind === 'read' && <TextRows path={`${at}.fields`} code values={false} label={t('testField.readFields')} about={t('testHint.readFields')} help={x.fields === null ? t('testEdit.readsAll') : undefined} add={t('testEdit.addField')} rows={x.fields ?? []} onChange={(fields) => set({ fields: fields.length === 0 ? null : fields })} />}
          {(x.kind === 'update' || x.kind === 'create') && (
            <>
              <Fields path={`${at}.set`} title={t('testField.set')} about={t('testHint.set')} add={t('testEdit.addSet')} names={known} list={x.set ?? []} onChange={(list) => set({ set: list })} />
              <Fields path={`${at}.append`} title={t('testField.append')} about={t('testHint.append')} add={t('testEdit.addAppend')} names={known} list={x.append ?? []} onChange={(list) => set({ append: list.length === 0 ? null : list })} />
            </>
          )}
          {x.kind === 'check' && (
            <div className="field" role="group" aria-label={t('testField.rules')}>
              <span className="field-title" {...hint(t('testHint.rules'), t('testField.rules'))}>{t('testField.rules')}</span>
              <p className="field-help">{t('testHint.rules')}</p>
              {(x.rules ?? []).map((r, i, all) => <Rule key={r.key} rule={r} index={i} count={all.length} path={`${at}.rules[${i}]`} names={known} onChange={(more) => set({ rules: replaced(all, r.key, more) })} onMove={(to) => set({ rules: moved(all, i, to) })} onRemove={() => set({ rules: without(all, r.key) })} />)}
              <AddButton path={`${at}.rules`} label={t('testEdit.addRule')} about={t('testHint.rules')} onClick={() => set({ rules: [...(x.rules ?? []), newRule()] })} />
              <ProblemText path={`${at}.rules`} />
            </div>
          )}
          <GivenText path={`${at}.success`} data names={known} label={t('testField.success')} about={t('testHint.success')} help={t(x.kind === 'check' ? 'testEdit.successCheck' : 'testEdit.successRecord')} value={x.success} onChange={(success) => set({ success })} />
          <TextField path={`${at}.whenArgumentContains`} code label={t('testField.resultWhen')} about={t('testHint.actionWhen')} length={LIMITS.line} value={x.when} onChange={(when) => set({ when })} />
          {known.length > 0 ? <SelectField path={`${at}.whenArgumentMissing`} label={t('testField.missing')} about={t('testHint.missing')} empty={t('testEdit.always')} choices={known.map((n) => ({ value: n, label: n }))} value={x.missing} onChange={(missing) => set({ missing })} /> : <PlainField path={`${at}.whenArgumentMissing`} code label={t('testField.missing')} about={t('testHint.missing')} value={x.missing} onChange={(missing) => set({ missing })} />}
        </div>
      )}
    </li>
  );
}

/** A text that can hold what the model gives. Each button puts a name between braces where the cursor is. */
function GivenText({ path, value, onChange, label, about, help, names, long = false, data = false, required, placeholder }: { path: string; value: string; onChange: (text: string) => void; label: string; about: string; help?: string; names: readonly string[]; long?: boolean; data?: boolean; required?: boolean; placeholder?: string }) {
  const { t } = useText();
  const box = useRef<HTMLDivElement>(null), last = useRef<HTMLInputElement | HTMLTextAreaElement | null>(null);
  const insert = (name: string) => {
    const field = last.current && box.current?.contains(last.current) ? last.current : box.current?.querySelector<HTMLInputElement | HTMLTextAreaElement>('textarea, input[type=text]');
    if (!field) return;
    field.focus();
    field.setRangeText(`{${name}}`, field.selectionStart ?? field.value.length, field.selectionEnd ?? field.value.length, 'end');
    field.dispatchEvent(new Event('input', { bubbles: true }));
  };
  return (
    <div ref={box} className="stack-xs" onFocus={(e) => { const at = e.target as Element; if (at instanceof HTMLTextAreaElement || (at instanceof HTMLInputElement && at.type === 'text')) last.current = at; }}>
      {data ? <><DataField path={path} label={label} about={about} code={false} value={value} onChange={onChange} />{help && <p className="field-help">{help}</p>}</> : <TextField path={path} code={!long} long={long} required={required} label={label} about={about} help={help} placeholder={placeholder} length={long ? LIMITS.text : LIMITS.line} value={value} onChange={onChange} />}
      {names.length > 0 && <div className="row given-names"><span className="muted small">{t('testEdit.insertGiven')}</span>{names.map((n) => <button key={n} type="button" className="btn btn-ghost btn-small" {...hint(t(n === 'new' ? 'testHint.insertNewId' : n === 'value' ? 'testHint.insertWrong' : 'testHint.insertGiven', { name: n }), n)} onClick={() => insert(n)}><span className="mono ltr">{n === 'new' ? t('testEdit.newRecordId') : n === 'value' ? t('testEdit.wrongValue') : n}</span></button>)}</div>}
    </div>
  );
}

/** A value that is either fixed or what the model gives. */
function ValueOf({ path, value, onChange, names, name, fixed = false }: { /** No call belongs to it, so the model gives nothing. */ fixed?: boolean; path: string; value: FieldValue; onChange: (value: FieldValue) => void; names: readonly string[]; name: string }): ReactNode {
  const { t } = useText();
  const from = fixed && value.from === 'fixed' ? null : <SelectField path={`${path}#from`} required label={t('testField.valueFrom')} about={t('testHint.valueFrom')} choices={[{ value: 'argument', label: t('testEdit.fromModel') }, { value: 'fixed', label: t('testEdit.fromFixed') }]} value={value.from} onChange={(next) => onChange(next === 'argument' ? { from: 'argument', name: names.includes(name) ? name : names[0] ?? '' } : fixedValue())} />;
  if (value.from === 'argument') return <div className="pair-grid">{from}{names.length > 0 ? <SelectField path={path} required label={t('testField.givenName')} about={t('testHint.givenName')} choices={names.map((n) => ({ value: n, label: n }))} value={value.name} onChange={(next) => onChange({ from: 'argument', name: next })} /> : <PlainField path={path} code required label={t('testField.givenName')} about={t('testHint.givenName')} value={value.name} onChange={(next) => onChange({ from: 'argument', name: next })} />}</div>;
  // The builder draws the kind and the value of the entries of a list, so the value stands in one of its own.
  return <div className="stack-xs">{from}<Entries path={path} only label={name || t('testField.value')} node={{ ...newNode('list'), key: `${value.node.key} box`, children: [value.node] }} onChange={(box) => { const node = box.children[0]; if (node) onChange({ from: 'fixed', node, source: value.source, changed: true }); }} /></div>;
}

function Fields({ path, title, about, help, add, names, list, onChange }: { path: string; title: string; about: string; help?: string; add: string; names: readonly string[]; list: readonly DraftField[]; onChange: (list: DraftField[]) => void }) {
  const { t } = useText();
  return (
    <div className="field" role="group" aria-label={title}>
      <span className="field-title" {...hint(about, title)}>{title}</span>
      {help && <p className="field-help">{help}</p>}
      {list.map((x, i) => {
        const name = x.name || t('testEdit.fieldNumber', { number: i + 1 });
        return (
          <div key={x.key} className="edit-card" role="group" aria-label={name}>
            <div className="with-remove">
              <PlainField path={`${path}[${i}].name`} code required label={t('testField.recordField')} about={t('testHint.recordField')} length={LIMITS.name} value={x.name} onChange={(text) => onChange(replaced(list, x.key, { name: text }))} />
              <IconButton icon="close" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={() => onChange(without(list, x.key))} />
            </div>
            <ValueOf path={`${path}[${i}].value`} value={x.value} names={names} name={x.name} onChange={(value) => onChange(replaced(list, x.key, { value }))} />
          </div>
        );
      })}
      <AddButton path={path} label={add} about={about} onClick={() => onChange([...list, newField()])} />
      <ProblemText path={path} />
    </div>
  );
}

export function Rule({ rule: r, index, count, path, names, alone = false, onChange, onMove, onRemove }: { /** It belongs to no call, as in the condition of a message. */ alone?: boolean; rule: DraftRule; index: number; count: number; path: string; names: readonly string[]; onChange: (more: Partial<DraftRule>) => void; onMove: (to: number) => void; onRemove: () => void }) {
  const { t, label } = useText();
  const name = t('testEdit.ruleNumber', { number: index + 1 }), sentence = ruleSentence(r), values = r.values ?? [], picks = r.kind === 'fieldIn' || r.kind === 'fieldNotIn';
  const setKind = (kind: string) => onChange({ kind, field: FIELD_RULES.includes(kind) ? r.field : '', values: kind === 'fieldIn' || kind === 'fieldNotIn' ? r.values ?? [{ key: newKey(), value: fixedValue() }] : null, min: kind === 'fieldRange' ? r.min : '', max: kind === 'fieldRange' ? r.max : '', text: kind.startsWith('text') ? r.text : '' });
  return (
    <div className="edit-card" role="group" aria-label={name}>
      <div className="row spread"><strong {...hint(t('testHint.rules'), name)}>{name}</strong><span className="row-tight"><MoveButtons index={index} count={count} name={name} onMove={onMove} /><IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={onRemove} /></span></div>
      {sentence && <p className="check-sentence" dir="auto">{speak(sentence)}</p>}
      <SelectField path={`${path}.kind`} required label={t('testField.ruleKind')} about={t('testHint.ruleKind')} choices={RULE_KINDS.map((k) => ({ value: k, label: label('testToolRule', k) }))} value={r.kind} onChange={setKind} />
      <GivenText path={`${path}.path`} required names={names} label={t('testField.fileName')} about={t(alone ? 'testHint.branchFile' : 'testHint.ruleFile')} placeholder={alone ? 'orders/1042.json' : 'orders/{order_id}.json'} value={r.path} onChange={(text) => onChange({ path: text })} />
      {FIELD_RULES.includes(r.kind) && <PlainField path={`${path}.field`} code required label={t('testField.recordField')} about={t('testHint.ruleField')} help={t('testEdit.ruleFieldHelp')} length={LIMITS.line} value={r.field} onChange={(field) => onChange({ field })} />}
      {picks && (
        <div className="field" role="group" aria-label={t('testField.ruleValues')}>
          <span className="field-title" {...hint(t('testHint.ruleValues'), t('testField.ruleValues'))}>{t('testField.ruleValues')}</span>
          {values.map((v, i) => <div key={v.key} className="value-row"><ValueOf path={`${path}.values[${i}]`} value={v.value} names={names} name="" fixed={alone} onChange={(value) => onChange({ values: replaced(values, v.key, { value }) })} /><IconButton icon="close" danger label={t('testEdit.removeNamed', { name: t('testEdit.valueNumber', { number: i + 1 }) })} about={t('testHint.removeEntry')} onClick={() => onChange({ values: without(values, v.key) })} /></div>)}
          <AddButton path={`${path}.values`} label={t('testEdit.addRuleValue')} about={t('testHint.ruleValues')} onClick={() => onChange({ values: [...values, { key: newKey(), value: fixedValue() }] })} />
          <ProblemText path={`${path}.values`} />
        </div>
      )}
      {r.kind === 'fieldRange' && <div className="pair-grid"><NumberField path={`${path}.min`} label={t('testField.min')} about={t('testHint.ruleMin')} value={r.min} onChange={(min) => onChange({ min })} /><NumberField path={`${path}.max`} label={t('testField.max')} about={t('testHint.ruleMax')} value={r.max} onChange={(max) => onChange({ max })} /></div>}
      {(r.kind === 'textContains' || r.kind === 'textMissing') && <TextField path={`${path}.text`} long code required label={t('testField.text')} about={t('testHint.ruleText')} value={r.text} onChange={(text) => onChange({ text })} />}
      <GivenText path={`${path}.message`} long required names={alone && !FIELD_RULES.includes(r.kind) ? [] : ['value', ...names]} label={t('testField.ruleMessage')} about={t(alone ? 'testHint.branchMessage' : 'testHint.ruleMessage')} value={r.message} onChange={(message) => onChange({ message })} />
    </div>
  );
}
