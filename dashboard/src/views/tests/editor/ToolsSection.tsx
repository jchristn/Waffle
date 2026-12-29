import { useState } from 'react';
import { Tag } from '../../../components/Badge.tsx';
import { Notice } from '../../../components/States.tsx';
import { useFeedback } from '../../../context/FeedbackContext.tsx';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { allToolNames, joinTools, newCall, newTools, pair, sharesTools, splitTools, talksOf, toolNames, type Draft, type DraftCall, type DraftResult, type DraftTool, type DraftTools, type DraftTurn } from '../../../testcases/draft.ts';
import { LIMITS, STANDARD_TOOLS } from '../../../testcases/fields.ts';
import { kindForType, type ValueKind } from '../../../testcases/jsonValue.ts';
import { newKey } from '../../../testcases/keys.ts';
import { toolAbout } from '../parts.tsx';
import { turnPath } from '../../../testcases/problems.ts';
import ActionsEditor from './ActionsEditor.tsx';
import { Section, TalkScope } from './scope.tsx';
import { DataField } from './dataInputs.tsx';
import { useEditor } from './EditorContext.ts';
import { AddButton, CheckField, IconButton, MoveButtons, moved, NumberField, PlainField, ProblemText, replaced, SelectField, TextField, TextRows, without } from './inputs.tsx';
import SchemaBuilder from './SchemaBuilder.tsx';
import Entries from './ValueBuilder.tsx';

/** The arguments that a tool of the test expects. */
export function argumentsOf(d: Pick<Draft, 'tools'>, name: string): { name: string; kind: ValueKind }[] {
  const standard = STANDARD_TOOLS.find((x) => x.name === name);
  if (standard) return standard.args.map((a) => ({ name: a, kind: 'text' }));
  return (d.tools?.custom.find((x) => x.name === name)?.schema.node?.fields ?? []).filter((f) => f.name !== '').map((f) => ({ name: f.name, kind: kindForType(f.schema.types[0] ?? 'string') }));
}

/** A choice between the tools of the test. */
export function ToolField({ path, value, onChange, label, about, required, empty }: { path: string; value: string; onChange: (name: string) => void; label: string; about: string; required?: boolean; empty?: string }) {
  const { draft, session } = useEditor();
  return <SelectField path={path} required={required} empty={empty} label={label} about={about} choices={(session === null ? allToolNames(draft) : toolNames(draft)).map((n) => ({ value: n, label: n }))} value={value} onChange={onChange} />;
}

/** The tools of the conversations. Most tests give all of them the same ones, which are then shown once. */
export default function ToolsSection() {
  const { t } = useText();
  const { draft, change } = useEditor();
  const { confirm } = useFeedback();
  const [chosen, setChosen] = useState(0);
  const count = draft.others.length + 1, shared = sharesTools(draft), at = shared ? 0 : Math.min(chosen, count - 1);
  const join = async () => { if (await confirm({ title: t('testEdit.joinToolsTitle'), message: t('testEdit.joinToolsBody'), action: t('testEdit.joinTools'), danger: true })) change(joinTools); };
  return (
    <Section name="tools">
      {count > 1 && (shared ? (
        <div className="row spread"><p className="muted small">{t('testEdit.sameTools')}</p>{draft.tools && <button type="button" className="btn btn-small" {...hint(t('testHint.splitTools'), t('testEdit.splitTools'))} onClick={() => change(splitTools)}>{t('testEdit.splitTools')}</button>}</div>
      ) : (
        <div className="row spread">
          <div className="segmented" role="group" aria-label={t('testEdit.toolsOf')}>{Array.from({ length: count }, (_, i) => <button key={i} type="button" aria-pressed={at === i} {...hint(t('testHint.toolsOf'), t('tests.session', { number: i + 1 }))} onClick={() => setChosen(i)}>{t('tests.session', { number: i + 1 })}</button>)}</div>
          <button type="button" className="btn btn-small" {...hint(t('testHint.joinTools'), t('testEdit.joinTools'))} onClick={() => void join()}>{t('testEdit.joinTools')}</button>
        </div>
      ))}
      <TalkScope key={at} session={at}><Tools /></TalkScope>
      {(draft.toolIterations !== '' || talksOf(draft).some((s) => s.tools)) && <NumberField path="toolIterations" label={t('testField.toolIterations')} unit={t('testUnit.rounds')} about={t('testHint.toolIterations')} placeholder={t('testEdit.asInRun')} value={draft.toolIterations} onChange={(toolIterations) => change((d) => ({ ...d, toolIterations }))} />}
    </Section>
  );
}

function Tools() {
  const { t } = useText();
  const { draft, change } = useEditor();
  const { confirm } = useFeedback();
  const { tools } = draft;
  const set = (make: (x: DraftTools) => Partial<DraftTools>) => change((d) => (d.tools ? { ...d, tools: { ...d.tools, ...make(d.tools) } } : d));
  const turnOff = async () => {
    const filled = tools !== null && (tools.custom.length + tools.files.length + tools.scripted.length + tools.actions.length + tools.standard.length > 0 || draft.turns.some((x) => x.calls.length > 0));
    if (filled && !(await confirm({ title: t('testEdit.toolsOffTitle'), message: t('testEdit.toolsOffBody'), action: t('common.remove'), danger: true }))) return;
    change((d) => ({ ...d, tools: null, turns: d.turns.map((x) => ({ ...x, calls: [] })) }));
  };
  return (
    <>
      <CheckField path="tools" checked={tools !== null} label={t('testEdit.toolsOn')} about={t('testHint.toolsOn')} onChange={(on) => { if (on) change((d) => ({ ...d, tools: d.tools ?? newTools() })); else void turnOff(); }} />
      {tools && (
        <>
          <fieldset className="stack-sm">
            <legend {...hint(t('testHint.standardTools'), t('testEdit.standardTools'))}>{t('testEdit.standardTools')}</legend>
            <div className="tool-cards">
              {STANDARD_TOOLS.map((x) => (
                <label key={x.name} className="tool-card tool-choice" {...hint(t('testHint.toolChoice'), x.name)}>
                  <input type="checkbox" checked={tools.standard.includes(x.name)} onChange={(e) => { const on = e.target.checked; set((y) => ({ standard: on ? [...y.standard, x.name] : y.standard.filter((n) => n !== x.name) })); }} />
                  <span className="stack-xs"><span className="row"><strong className="mono ltr wrap-anywhere">{x.name}</strong>{x.destructive && <Tag help={t('testHint.destructive')}>{t('tests.destructive')}</Tag>}</span><span className="muted small">{toolAbout(t, x.name)}</span></span>
                </label>
              ))}
            </div>
            <ProblemText path="tools.tools" />
          </fieldset>

          <div className="stack-sm">
            <h3 {...hint(t('testHint.ownTools'), t('testEdit.ownTools'))}>{t('testEdit.ownTools')}</h3>
            {tools.custom.map((x, i) => <OwnTool key={x.key} tool={x} index={i} onChange={(more) => set((y) => ({ custom: replaced(y.custom, x.key, more) }))} onRemove={() => set((y) => ({ custom: without(y.custom, x.key) }))} />)}
            <AddButton label={t('testEdit.addTool')} about={t('testHint.ownTools')} onClick={() => set((y) => ({ custom: [...y.custom, { key: newKey(), name: '', description: '', destructive: false, schema: { source: '', node: null, changed: false } }] }))} />
          </div>

          <div className="stack-sm">
            <h3 {...hint(t('testHint.filesEdit'), t('tests.files'))}>{t('tests.files')}</h3>
            {tools.fixture !== '' && <Notice>{t('tests.storedFiles', { path: tools.fixture })}</Notice>}
            {tools.files.map((x, i) => (
              <div key={x.key} className="edit-card" role="group" aria-label={x.name || t('testEdit.fileNumber', { number: i + 1 })}>
                <div className="with-remove">
                  <PlainField path={`tools.files[${i}].name`} code required label={t('testField.fileName')} about={t('testHint.fileName')} length={LIMITS.line} value={x.name} onChange={(name) => set((y) => ({ files: replaced(y.files, x.key, { name }) }))} />
                  <IconButton icon="trash" danger label={t('testEdit.removeNamed', { name: x.name || t('testField.fileName') })} about={t('testHint.removeEntry')} onClick={() => set((y) => ({ files: without(y.files, x.key) }))} />
                </div>
                <DataField path={`tools.files[${i}].text`} label={t('testField.fileText')} about={t('testHint.fileText')} value={x.text} onChange={(text) => set((y) => ({ files: replaced(y.files, x.key, { text }) }))} />
              </div>
            ))}
            <AddButton label={t('testEdit.addFile')} about={t('testHint.filesEdit')} path="tools.files" onClick={() => set((y) => ({ files: [...y.files, pair()] }))} />
          </div>

          <div className="stack-sm">
            <h3 {...hint(t('testHint.resultsEdit'), t('tests.results'))}>{t('tests.results')}</h3>
            <p className="muted small">{t('testEdit.resultsHelp')}</p>
            {tools.scripted.map((x, i) => <Result key={x.key} result={x} index={i} count={tools.scripted.length} onMove={(to) => set((y) => ({ scripted: moved(y.scripted, i, to) }))} onChange={(more) => set((y) => ({ scripted: replaced(y.scripted, x.key, more) }))} onRemove={() => set((y) => ({ scripted: without(y.scripted, x.key) }))} />)}
            <AddButton label={t('testEdit.addResult')} about={t('testHint.resultsEdit')} onClick={() => set((y) => ({ scripted: [...y.scripted, { key: newKey(), tool: y.standard[0] ?? y.custom[0]?.name ?? '', when: '', result: '', isError: false, exitCode: '' }] }))} />
          </div>

          <TextRows path="tools.failWrites" code label={t('testField.locked')} about={t('testHint.lockedEdit')} add={t('testEdit.addLocked')} rows={tools.failWrites} onChange={(failWrites) => set(() => ({ failWrites }))} />

          <ActionsEditor actions={tools.actions} onChange={(make) => set((y) => ({ actions: make(y.actions) }))} />
        </>
      )}
    </>
  );
}

function OwnTool({ tool, index, onChange, onRemove }: { tool: DraftTool; index: number; onChange: (more: Partial<DraftTool>) => void; onRemove: () => void }) {
  const { t } = useText();
  const at = `tools.customTools[${index}]`, name = tool.name || t('testEdit.toolNumber', { number: index + 1 });
  return (
    <div className="edit-card" role="group" aria-label={name}>
      <div className="with-remove">
        <PlainField path={`${at}.name`} code required label={t('testField.toolName')} about={t('testHint.toolName')} length={64} value={tool.name} onChange={(text) => onChange({ name: text })} />
        <IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeTool')} onClick={onRemove} />
      </div>
      <TextField path={`${at}.description`} long required label={t('testField.toolDescription')} about={t('testHint.toolDescription')} length={LIMITS.line} value={tool.description} onChange={(description) => onChange({ description })} />
      <div className="field"><span className="field-title" {...hint(t('testHint.toolArguments'), t('testField.toolArguments'))}>{t('testField.toolArguments')}</span><SchemaBuilder path={`${at}.parametersSchemaJson`} args schema={tool.schema} onChange={(schema) => onChange({ schema })} /></div>
      <CheckField checked={tool.destructive} label={t('tests.destructive')} about={t('testHint.destructive')} onChange={(destructive) => onChange({ destructive })} />
    </div>
  );
}

function Result({ result, index, count, onChange, onRemove, onMove }: { result: DraftResult; index: number; count: number; onChange: (more: Partial<DraftResult>) => void; onRemove: () => void; onMove: (to: number) => void }) {
  const { t } = useText();
  const at = `tools.scripted[${index}]`, name = t('testEdit.resultNumber', { number: index + 1 });
  return (
    <div className="edit-card" role="group" aria-label={name}>
      <div className="with-remove">
        <ToolField path={`${at}.tool`} required label={t('testField.resultTool')} about={t('testHint.resultTool')} value={result.tool} onChange={(tool) => onChange({ tool })} />
        <span className="row-tight"><MoveButtons index={index} count={count} name={name} onMove={onMove} /><IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={onRemove} /></span>
      </div>
      <TextField path={`${at}.whenArgumentContains`} code label={t('testField.resultWhen')} about={t('testHint.resultWhen')} length={LIMITS.line} value={result.when} onChange={(when) => onChange({ when })} />
      <DataField path={`${at}.result`} label={t('testField.result')} about={t('testHint.result')} value={result.result} onChange={(text) => onChange({ result: text })} />
      <div className="pair-grid pair-low">
        <CheckField checked={result.isError} label={t('testEdit.isError')} about={t('testHint.resultFailed')} onChange={(isError) => onChange({ isError })} />
        <NumberField path={`${at}.exitCode`} label={t('testField.exitCode')} about={t('testHint.exitCode')} placeholder="0" value={result.exitCode} onChange={(exitCode) => onChange({ exitCode })} />
      </div>
    </div>
  );
}

/** The tool calls that a correct run makes before it answers a message. */
export function Calls({ turn, index }: { turn: DraftTurn; index: number }) {
  const { t } = useText();
  const { draft, change } = useEditor();
  if (!draft.tools && turn.calls.length === 0) return null;
  const at = turnPath(draft, index, 'referenceToolCalls');
  const set = (make: (calls: DraftCall[]) => DraftCall[]) => change((d) => ({ ...d, turns: d.turns.map((x) => (x.key === turn.key ? { ...x, calls: make(x.calls) } : x)) }));
  return (
    <div className="stack-sm">
      <h3 {...hint(t('testHint.calls'), t('testEdit.calls'))}>{t('testEdit.calls')}</h3>
      <p className="muted small">{t('testEdit.callsHelp')}</p>
      {turn.calls.map((x, i) => <Call key={x.key} call={x} calls={turn.calls} index={i} path={at} set={set} />)}
      <AddButton path={at} label={t('testEdit.addCall')} about={t('testHint.calls')} onClick={() => { const name = toolNames(draft)[0] ?? ''; set((calls) => [...calls, newCall(name, String(calls.length === 0 ? 0 : Math.max(...calls.map((c) => Number(c.step) || 0)) + 1))]); }} />
    </div>
  );
}

function Call({ call, calls, index, path, set: change }: { call: DraftCall; calls: readonly DraftCall[]; index: number; path: string; set: (make: (calls: DraftCall[]) => DraftCall[]) => void }) {
  const { t } = useText();
  const { draft } = useEditor();
  const at = `${path}[${index}]`, name = t('testEdit.callNumber', { number: index + 1 });
  const set = (more: Partial<DraftCall>) => change((list) => replaced(list, call.key, more));
  return (
    <div className="edit-card" role="group" aria-label={name}>
      <div className="with-remove">
        <div className="pair-grid">
          <ToolField path={`${at}.name`} required label={t('testField.callTool')} about={t('testHint.callTool')} value={call.name} onChange={(tool) => set({ name: tool })} />
          <SelectField
            path={`${at}.step`} required label={t('testField.step')} about={t('testHint.step')} value={call.step} onChange={(step) => set({ step })}
            choices={[...new Set([...calls.map((c) => Number(c.step) || 0), Math.max(...calls.map((c) => Number(c.step) || 0)) + 1])].sort((a, b) => a - b).map((n) => ({ value: String(n), label: t('testEdit.stepNumber', { number: n + 1 }) }))}
          />
        </div>
        <IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={() => change((list) => without(list, call.key))} />
      </div>
      <div className="field">
        <span className="field-title" {...hint(t('testHint.callArguments'), t('testField.callArguments'))}>{t('testField.callArguments')}</span>
        {call.args ? <Entries path={`${at}.argumentsJson`} node={call.args} known={argumentsOf(draft, call.name)} label={t('testField.callArguments')} onChange={(args) => set({ args, changed: true })} /> : (
          <><p className="muted small">{t('tests.argumentsKept')}</p><AddButton label={t('testEdit.argumentsNew')} about={t('testHint.argumentsNew')} onClick={() => set({ args: newCall().args, changed: true })} /></>
        )}
        <ProblemText path={`${at}.argumentsJson`} />
      </div>
    </div>
  );
}
