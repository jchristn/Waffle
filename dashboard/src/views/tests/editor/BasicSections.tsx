import type { ReactNode } from 'react';
import Icon from '../../../components/Icon.tsx';
import { useFeedback } from '../../../context/FeedbackContext.tsx';
import { useChoices } from '../../../hooks/useChoices.ts';
import { hint, valueHelp } from '../../../i18n/hints.ts';
import { dimensionText, useText } from '../../../i18n/useText.ts';
import { addParameter, addSession, moveTurn, nameParameter, newTurn, removeSession, removeTurn, repeatSession, viewOf, type DraftParameter } from '../../../testcases/draft.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { hasTurns, turnPath, unknownValues } from '../../../testcases/problems.ts';
import { ChipText } from '../parts.tsx';
import { useEditor } from './EditorContext.ts';
import { Section, TalkScope } from './scope.tsx';
import { Calls } from './ToolsSection.tsx';
import { AddButton, CheckField, IconButton, MoveButtons, NumberField, PlainField, ProblemText, replaced, SelectField, TextField, TextRows, without } from './inputs.tsx';

export function BasicsSection({ children }: { /** Suite and name of a new test. */ children: ReactNode }) {
  const { t } = useText();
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
      <KindCards value={draft.kind} onChange={(kind) => change((d) => ({ ...d, kind }))} />
      <TextField path="description" long values={false} label={t('testField.about')} about={t('testHint.about')} placeholder={t('testEdit.aboutExample')} length={LIMITS.line} value={draft.description} onChange={(description) => change((d) => ({ ...d, description }))} />
    </Section>
  );
}

/** What a written case has of its own: a name, whether runs use it, and its kind. */
export function CaseSection({ children }: { children?: ReactNode }) {
  const { t } = useText();
  const { draft, change } = useEditor();
  const own = draft.case;
  if (!own) return null;
  const set = (more: Partial<typeof own>) => change((d) => (d.case ? { ...d, case: { ...d.case, ...more } } : d));
  return (
    <Section name="basics">
      {children}
      <PlainField path="name" label={t('testField.caseName')} about={t('testHint.caseName')} help={t('testHint.caseName')} length={LIMITS.caseName} value={own.name} onChange={(name) => set({ name })} />
      <CheckField path="enabled" checked={own.enabled} label={t('testEdit.caseOn')} about={t('testHint.caseOn')} onChange={(enabled) => set({ enabled })} />
      <KindCards value={draft.kind} own={own.testKind} onChange={(kind) => change((d) => ({ ...d, kind: kind === own.testKind ? '' : kind }))} />
    </Section>
  );
}

/** The kinds of a test. A written case can take the one of its test, which is the empty choice. */
export function KindCards({ value, onChange, own }: { value: string; onChange: (kind: string) => void; /** The kind of the test, for a case. */ own?: string }) {
  const { t, label } = useText();
  return (
    <fieldset className="kind-cards">
      <legend {...hint(t('testHint.kind'), t(own === undefined ? 'testField.kind' : 'testField.caseKind'))}>{t(own === undefined ? 'testField.kind' : 'testField.caseKind')}</legend>
      {['standard', 'trap', 'control'].map((k) => (
        <label key={k} className="kind-card" {...hint(valueHelp('kind', k), label('kind', k))}>
          <input type="radio" name="kind" value={k} checked={(value || own) === k} onChange={() => onChange(k)} />
          <span><strong>{label('kind', k)}</strong><span className="muted small">{t(`testKindAbout.${k}`)}</span></span>
        </label>
      ))}
    </fieldset>
  );
}

export function ConversationSection() {
  const { t } = useText();
  const { draft, change } = useEditor();
  const { confirm } = useFeedback();
  const count = draft.others.length + 1, written = draft.case !== null;
  const remove = async (i: number) => {
    const filled = viewOf(draft, i).turns.some((x) => x.user !== '' || x.reference !== ''), name = t('tests.session', { number: i + 1 });
    if (!filled || (await confirm({ title: t('testEdit.removeTalkTitle', { name }), message: t('testEdit.removeTalkBody'), action: t('common.remove'), danger: true }))) change((d) => removeSession(d, i));
  };
  return (
    <Section name="conversation">
      {Array.from({ length: count }, (_, i) => {
        const name = t('tests.session', { number: i + 1 }), key = i === 0 ? 'first' : draft.others[i - 1]!.key;
        return (
          <TalkScope key={key} session={i}>
            {count === 1 ? <Talk /> : (
              <div className="talk" role="group" aria-label={name}>
                <div className="row spread">
                  <h3 {...hint(t('testHint.session'), name)}>{name}</h3>
                  <span className="row-tight"><IconButton icon="copy" label={t('testEdit.repeatNamed', { name })} about={t('testHint.repeatTalk')} onClick={() => change((d) => repeatSession(d, i))} /><IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeTalk')} onClick={() => void remove(i)} /></span>
                </div>
                <Talk />
              </div>
            )}
          </TalkScope>
        );
      })}
      <AddButton label={t('testEdit.addTalk')} about={t('testHint.addTalk')} onClick={() => change(addSession)} />
      {!written && (!hasTurns(draft) || draft.paraphrases.length > 0) && <TextRows path="paraphrases" long label={t('testField.wordings')} about={t('testHint.wordings')} help={t(hasTurns(draft) ? 'testEdit.wordingsUnused' : 'testEdit.wordingsHelp')} add={t('testEdit.addWording')} length={LIMITS.text} rows={draft.paraphrases} onChange={(paraphrases) => change((d) => ({ ...d, paraphrases }))} />}
    </Section>
  );
}

/** The messages of one conversation. */
function Talk() {
  const { t } = useText();
  const { draft, change, session } = useEditor();
  const many = draft.turns.length > 1, at = session ?? 0;
  return (
    <>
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
                  <span className="row-tight"><MoveButtons index={i} count={draft.turns.length} name={name} onMove={(to) => change((d) => moveTurn(d, i, to, at))} /><IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeTurn')} onClick={() => change((d) => removeTurn(d, i, at))} /></span>
                </div>
              )}
            </div>
          );
        })}
      </div>
      <AddButton label={t('testEdit.addTurn')} about={t('testHint.addTurn')} onClick={() => change((d) => ({ ...d, turns: [...d.turns, newTurn()] }))} />
    </>
  );
}

/** The note that comes before the conversation. Many tests have none. */
function SystemNote() {
  const { t } = useText();
  const { draft, change, opened, toggle, session } = useEditor();
  const key = `system ${session ?? 0}`, shown = draft.system !== '' || opened.has(key);
  if (!shown) return <AddButton path="system" label={t('testEdit.addSystem')} about={t('testHint.system')} onClick={() => toggle(key, true)} />;
  return (
    <div className="with-remove">
      <TextField path="system" long label={t('tests.system')} about={t('testHint.system')} placeholder={t('testEdit.systemExample')} value={draft.system} onChange={(system) => { toggle(key, true); change((d) => ({ ...d, system })); }} />
      <IconButton icon="close" danger label={t('testEdit.removeNamed', { name: t('tests.system') })} about={t('testHint.removeSystem')} onClick={() => { toggle(key, false); change((d) => ({ ...d, system: '' })); }} />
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
  const count = draft.others.length + 1;
  return (
    <Section name="answer">
      {Array.from({ length: count }, (_, i) => {
        const name = t('tests.session', { number: i + 1 });
        return <TalkScope key={i === 0 ? 'first' : draft.others[i - 1]!.key} session={i}>{count === 1 ? <Answers /> : <div className="talk" role="group" aria-label={name}><h3 {...hint(t('testHint.session'), name)}>{name}</h3><Answers /></div>}</TalkScope>;
      })}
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

/** The correct answers to the messages of one conversation, with the calls that come before them. */
function Answers() {
  const { t } = useText();
  const { draft, change } = useEditor();
  const many = draft.turns.length > 1;
  return draft.turns.map((turn, i) => (
    <div key={turn.key} className="stack">
      {many && <div className="asked"><span className="muted small">{t('tests.userTurn', { turn: i + 1 })}</span><div className="clamped" dir="auto">{turn.user === '' ? <span className="muted">{t('tests.emptyText')}</span> : <ChipText text={turn.user.slice(0, 400)} />}</div></div>}
      <Calls turn={turn} index={i} />
      <TextField path={turnPath(draft, i, 'reference')} long required={turn.calls.length === 0} label={many ? t('testEdit.answerTo', { turn: i + 1 }) : t('tests.answer')} about={t('testHint.answerEdit')} placeholder={t('testEdit.answerExample')} value={turn.reference} onChange={(reference) => change((d) => ({ ...d, turns: replaced(d.turns, turn.key, { reference }) }))} />
    </div>
  ));
}
