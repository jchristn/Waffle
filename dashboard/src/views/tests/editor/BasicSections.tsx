import type { ReactNode } from 'react';
import Icon from '../../../components/Icon.tsx';
import { useChoices } from '../../../hooks/useChoices.ts';
import { hint, valueHelp } from '../../../i18n/hints.ts';
import { dimensionText, useText } from '../../../i18n/useText.ts';
import { addParameter, moveTurn, nameParameter, newTurn, removeTurn, type DraftParameter } from '../../../testcases/draft.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { hasTurns, SECTIONS, turnPath, unknownValues, type SectionName } from '../../../testcases/problems.ts';
import { ChipText } from '../parts.tsx';
import { useEditor } from './EditorContext.ts';
import { AddButton, CheckField, IconButton, MoveButtons, NumberField, PlainField, ProblemText, replaced, SelectField, TextField, TextRows, without } from './inputs.tsx';

/** One part of the editor, with its number and what it is for. */
export function Section({ name, children, aside }: { name: SectionName; children: ReactNode; aside?: ReactNode }) {
  const { t } = useText();
  return (
    <section className="panel editor-section" id={`part-${name}`} aria-labelledby={`part-${name}-title`} tabIndex={-1}>
      <div className="editor-head"><span className="step-number" aria-hidden="true">{SECTIONS.indexOf(name) + 1}</span><h2 id={`part-${name}-title`} {...hint(t(`testSectionHelp.${name}`), t(`testSection.${name}`))}>{t(`testSection.${name}`)}</h2>{aside}</div>
      <p className="muted small">{t(`testSectionHelp.${name}`)}</p>
      {children}
    </section>
  );
}

export function BasicsSection({ children }: { /** Suite and name of a new test. */ children: ReactNode }) {
  const { t, label } = useText();
  const { draft, change, stored } = useEditor();
  const dimensions = useChoices('dimensions');
  const templates = useChoices('templates');
  const prefix = `${draft.dimension}.`;
  const known = [...new Set(templates.filter((x) => x.dimension === draft.dimension).map((x) => x.subDimension.slice(prefix.length)))];
  return (
    <Section name="basics">
      {children}
      <div className="pair-grid">
        <SelectField
          path="dimension" required label={t('testField.ability')} about={t(stored ? 'testHint.abilityFixed' : 'testHint.ability')} choices={(stored ? dimensions.filter((d) => d.id === draft.dimension) : dimensions).map((d) => ({ value: d.id, label: dimensionText(d.id) }))} value={draft.dimension}
          help={valueHelp('dimension', draft.dimension) || undefined}
          onChange={(dimension) => change((d) => ({ ...d, dimension, subDimension: dimension === '' ? '' : `${dimension}.${d.subDimension.slice(d.dimension.length + 1)}` }))}
        />
        <PlainField path="subDimension" code required label={t('testField.subAbility')} about={t('testHint.subAbility')} prefix={draft.dimension === '' ? undefined : prefix} suggestions={known} value={draft.dimension === '' ? draft.subDimension : draft.subDimension.slice(prefix.length)} onChange={(text) => change((d) => ({ ...d, subDimension: d.dimension === '' ? text : `${d.dimension}.${text.trim().replace(/\s+/g, '-')}` }))} />
      </div>
      <fieldset className="kind-cards">
        <legend {...hint(t('testHint.kind'), t('testField.kind'))}>{t('testField.kind')}</legend>
        {['standard', 'trap', 'control'].map((k) => (
          <label key={k} className="kind-card" {...hint(valueHelp('kind', k), label('kind', k))}>
            <input type="radio" name="kind" value={k} checked={draft.kind === k} onChange={() => change((d) => ({ ...d, kind: k }))} />
            <span><strong>{label('kind', k)}</strong><span className="muted small">{t(`testKindAbout.${k}`)}</span></span>
          </label>
        ))}
      </fieldset>
      <TextField path="description" long values={false} label={t('testField.about')} about={t('testHint.about')} placeholder={t('testEdit.aboutExample')} length={LIMITS.line} value={draft.description} onChange={(description) => change((d) => ({ ...d, description }))} />
    </Section>
  );
}

export function ConversationSection() {
  const { t } = useText();
  const { draft, change } = useEditor();
  const many = draft.turns.length > 1, listed = hasTurns(draft);
  return (
    <Section name="conversation">
      <div className="bubbles">
        {draft.system === '' ? <SystemNote /> : <div className="bubble bubble-system"><SystemNote /></div>}
        {draft.turns.map((turn, i) => {
          const name = many ? t('tests.userTurn', { turn: i + 1 }) : t('tests.user');
          return (
            <div key={turn.key} className="bubble bubble-user">
              <TextField path={turnPath(draft, i, 'user')} long required label={name} about={t('testHint.userEdit')} placeholder={t('testEdit.userExample')} value={turn.user} onChange={(user) => change((d) => ({ ...d, turns: replaced(d.turns, turn.key, { user }) }))} />
              {many && (
                <div className="row bubble-foot">
                  <details className="turn-more" open={turn.tag !== ''}><summary {...hint(t('testHint.turnTag'), t('testField.turnTag'))}>{t('testField.turnTag')}</summary><PlainField path={turnPath(draft, i, 'tag')} label={t('testField.turnTag')} about={t('testHint.turnTag')} value={turn.tag} onChange={(tag) => change((d) => ({ ...d, turns: replaced(d.turns, turn.key, { tag }) }))} /></details>
                  <span className="row-tight"><MoveButtons index={i} count={draft.turns.length} name={name} onMove={(to) => change((d) => moveTurn(d, i, to))} /><IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeTurn')} onClick={() => change((d) => removeTurn(d, i))} /></span>
                </div>
              )}
            </div>
          );
        })}
      </div>
      <AddButton label={t('testEdit.addTurn')} about={t('testHint.addTurn')} onClick={() => change((d) => ({ ...d, turns: [...d.turns, newTurn()] }))} />
      {(!listed || draft.paraphrases.length > 0) && <TextRows path="paraphrases" long label={t('testField.wordings')} about={t('testHint.wordings')} help={t(listed ? 'testEdit.wordingsUnused' : 'testEdit.wordingsHelp')} add={t('testEdit.addWording')} length={LIMITS.text} rows={draft.paraphrases} onChange={(paraphrases) => change((d) => ({ ...d, paraphrases }))} />}
    </Section>
  );
}

/** The note that comes before the conversation. Many tests have none. */
function SystemNote() {
  const { t } = useText();
  const { draft, change, opened, toggle } = useEditor();
  const shown = draft.system !== '' || opened.has('system');
  if (!shown) return <AddButton path="system" label={t('testEdit.addSystem')} about={t('testHint.system')} onClick={() => toggle('system', true)} />;
  return (
    <div className="with-remove">
      <TextField path="system" long label={t('tests.system')} about={t('testHint.system')} placeholder={t('testEdit.systemExample')} value={draft.system} onChange={(system) => { toggle('system', true); change((d) => ({ ...d, system })); }} />
      <IconButton icon="close" danger label={t('testEdit.removeNamed', { name: t('tests.system') })} about={t('testHint.removeSystem')} onClick={() => { toggle('system', false); change((d) => ({ ...d, system: '' })); }} />
    </div>
  );
}

function Parameter({ value: p, index }: { value: DraftParameter; index: number }) {
  const { t } = useText();
  const { change } = useEditor();
  const at = `parameters[${index}]`, name = p.name || t('testEdit.valueNumber', { number: index + 1 });
  const set = (more: Partial<DraftParameter>) => change((d) => ({ ...d, parameters: replaced(d.parameters, p.key, more) }));
  return (
    <div className="edit-card" role="group" aria-label={name}>
      <div className="with-remove">
        <div className="pair-grid">
          <PlainField path={`${at}.name`} code required label={t('testField.valueName')} about={t('testHint.parameterName')} length={64} value={p.name} onChange={(text) => change((d) => nameParameter(d, p.key, text))} />
          <SelectField path={`${at}.kind`} required label={t('testField.drawn')} about={t('testHint.drawnFrom')} choices={[{ value: 'list', label: t('testEdit.fromList') }, { value: 'range', label: t('testEdit.fromRange') }]} value={p.kind} onChange={(kind) => set({ kind: kind === 'range' ? 'range' : 'list' })} />
        </div>
        <IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeValue')} onClick={() => change((d) => ({ ...d, parameters: without(d.parameters, p.key) }))} />
      </div>
      {p.kind === 'list' ? <TextRows path={`${at}.pick`} values={false} label={t('testField.picks')} about={t('testHint.picks')} add={t('testEdit.addPick')} rows={p.picks} onChange={(picks) => set({ picks })} /> : (
        <div className="pair-grid">
          <NumberField path={`${at}.min`} required label={t('testField.smallest')} about={t('testHint.smallest')} value={p.min} onChange={(min) => set({ min })} />
          <NumberField path={`${at}.max`} required label={t('testField.largest')} about={t('testHint.largest')} value={p.max} onChange={(max) => set({ max })} />
        </div>
      )}
    </div>
  );
}

export function ValuesSection() {
  const { t } = useText();
  const { draft, change, addValue } = useEditor();
  const unknown = unknownValues(draft);
  return (
    <Section name="values">
      {unknown.length > 0 && (
        <div className="notice notice-warning" role="note"><Icon name="alert" /><div className="notice-body stack-sm"><span>{t('testEdit.unknownValues')}</span><div className="row">{unknown.map((n) => <AddButton key={n} label={t('testEdit.defineValue', { name: n })} about={t('testHint.defineValue')} onClick={() => change((d) => addParameter(d, n).draft)} />)}</div></div></div>
      )}
      {draft.parameters.map((p, i) => <Parameter key={p.key} value={p} index={i} />)}
      <AddButton label={t('testEdit.addParameter')} about={t('testHint.addParameter')} onClick={() => addValue()} />
    </Section>
  );
}

export function AnswerSection() {
  const { t } = useText();
  const { draft, change } = useEditor();
  const many = draft.turns.length > 1;
  return (
    <Section name="answer">
      {draft.turns.map((turn, i) => (
        <div key={turn.key} className="stack-sm">
          {many && <div className="asked"><span className="muted small">{t('tests.userTurn', { turn: i + 1 })}</span><div className="clamped" dir="auto">{turn.user === '' ? <span className="muted">{t('tests.emptyText')}</span> : <ChipText text={turn.user.slice(0, 400)} />}</div></div>}
          <TextField path={turnPath(draft, i, 'reference')} long required label={many ? t('testEdit.answerTo', { turn: i + 1 }) : t('tests.answer')} about={t('testHint.answerEdit')} placeholder={t('testEdit.answerExample')} value={turn.reference} onChange={(reference) => change((d) => ({ ...d, turns: replaced(d.turns, turn.key, { reference }) }))} />
        </div>
      ))}
      <details>
        <summary {...hint(t('testHint.requiresEdit'), t('testField.requires'))}>{t('testField.requires')}</summary>
        <div className="stack-sm">
          {['simulatedTools', 'judge'].map((x) => <CheckField key={x} checked={draft.requires.includes(x)} label={t(`testRequirement.${x}`)} about={t(`testRequirementHelp.${x}`)} help={t(`testRequirementHelp.${x}`)} onChange={(on) => change((d) => ({ ...d, requires: on ? [...d.requires, x] : d.requires.filter((y) => y !== x) }))} />)}
          <ProblemText path="requires" />
        </div>
      </details>
    </Section>
  );
}
