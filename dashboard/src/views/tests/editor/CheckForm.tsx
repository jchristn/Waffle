import type { ReactNode } from 'react';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { CALL_FIELDS, limitField, phraseField, wordsOf, withWords, type CheckCard, type CheckKind } from '../../../testcases/catalog.ts';
import { newItem, newLocation, newReview, noFileMayChange, pair, row, viewOf, type CheckValue, type DraftCheck, type DraftItem, type DraftReview, type PairRow, type TextRow } from '../../../testcases/draft.ts';
import { CHECK_FIELDS, LIMITS, PHRASE_LISTS, REVIEW_FORMATS, REVIEW_MEASURES, REVIEW_NUMBERS, REVIEW_WORDS, type CheckFieldName, type ReviewNumber } from '../../../testcases/fields.ts';
import { checkerById } from '../../../testcases/checkers.ts';
import { itemName } from '../../../testcases/sentences.ts';
import CheckerForm from './CheckerForm.tsx';
import { KeywordRows, PatternField } from './patternInputs.tsx';
import { useEditor } from './EditorContext.ts';
import { AddButton, CheckField, IconButton, NumberField, PlainField, ProblemText, replaced, SelectField, TextField, TextRows, without } from './inputs.tsx';
import SchemaBuilder from './SchemaBuilder.tsx';
import { ToolField } from './ToolsSection.tsx';

interface FormProps { path: string; check: DraftCheck; set: (make: (c: DraftCheck) => DraftCheck) => void }

const put = (c: DraftCheck, name: CheckFieldName, value: CheckValue | undefined): DraftCheck => {
  const fields = { ...c.fields };
  if (value === undefined) delete fields[name]; else fields[name] = value;
  return { ...c, fields };
};
/** Rules by what their number counts. */
const UNITS: Readonly<Record<string, string>> = { wordsMax: 'words', wordsMin: 'words', wordsRange: 'words', bulletMaxWords: 'words', sentencesExact: 'sentences', sentencesMax: 'sentences', paragraphsExact: 'paragraphs', bulletsExact: 'bullets', lineCountExact: 'lines', maxChars: 'characters', headingsExact: 'level', maxStockPhrases: 'phrases', noRuleOfThree: 'triplets' };
/** Lists whose order counts. */
const ORDERED: readonly string[] = ['headingOrder', 'headingsExact', 'tableColumns', 'callOrder'];

function PhraseField({ path, name, check, set, label, about, required, empty }: FormProps & { name: CheckFieldName; label: string; about: string; required?: boolean; empty?: string }) {
  const { t } = useText();
  return <SelectField path={`${path}.${name}`} required={required} empty={empty} label={label} about={about} choices={PHRASE_LISTS.map((p) => ({ value: p, label: t(`phraseList.${p}`) }))} value={String(check.fields[name] ?? '')} onChange={(v) => set((c) => put(c, name, v === '' ? undefined : v))} />;
}

/** The pairs of a check that calls must have, or must not have: an argument and a text in it. */
function PairRows({ path, name, check, set, label, about, any }: FormProps & { name: 'argumentsContain' | 'argumentsNotContain'; label: string; about: string; any: boolean }) {
  const { t } = useText();
  const list = (check.fields[name] as PairRow[] | undefined) ?? [], at = `${path}.${name}`;
  const change = (next: PairRow[]) => set((c) => put(c, name, next.length === 0 && name === 'argumentsContain' ? undefined : next));
  return (
    <div className="field" role="group" aria-label={label}>
      <span className="field-title" {...hint(about, label)}>{label}</span>
      {list.map((x, i) => (
        <div key={x.key} className="value-row">
          <div className="pair-grid">
            <PlainField path={`${at}[${i}].name`} code required label={t('testField.argument')} about={t(any ? 'testHint.argumentAny' : 'testHint.argumentName')} value={x.name} onChange={(v) => change(replaced(list, x.key, { name: v }))} />
            <TextField path={`${at}[${i}].text`} label={t('testField.argumentText')} about={t('testHint.argumentText')} length={LIMITS.line} value={x.text} onChange={(text) => change(replaced(list, x.key, { text }))} />
          </div>
          <IconButton icon="close" danger label={t('testEdit.removeNamed', { name: x.name || t('testField.argument') })} about={t('testHint.removeEntry')} onClick={() => change(without(list, x.key))} />
        </div>
      ))}
      <AddButton path={at} label={t('testEdit.addArgument')} about={about} onClick={() => change([...list, pair(any ? '*' : '')])} />
      <ProblemText path={at} />
    </div>
  );
}

function Items({ path, name, check, set, places }: FormProps & { name: 'items' | 'distractors'; places: boolean }) {
  const { t } = useText();
  const list = (check.fields[name] as DraftItem[] | undefined) ?? [], at = `${path}.${name}`;
  const change = (next: DraftItem[]) => set((c) => put(c, name, next.length === 0 && name === 'distractors' ? undefined : next));
  const one = (x: DraftItem, more: Partial<DraftItem>) => change(replaced(list, x.key, more));
  const title = t(`testField.${name}`), about = t(name === 'items' ? 'testHint.items' : 'testHint.distractors');
  return (
    <div className="field" role="group" aria-label={title}>
      <span className="field-title" {...hint(about, title)}>{title}</span>
      <p className="field-help">{about}</p>
      {list.map((x, i) => {
        const here = `${at}[${i}]`, called = itemName(x) || t('testEdit.entry', { name: title, number: i + 1 });
        return (
          <details key={x.key} className="edit-card item-edit" open={list.length === 1 || x.id === '' || undefined}>
            <summary {...hint(t('testHint.openEntry'), called)}><span dir="auto">{called}</span></summary>
            <div className="stack">
            <TextField path={`${here}.description`} long compact label={t('testField.itemDescription')} about={t('testHint.itemDescription')} help={t('testHint.itemDescription')} length={LIMITS.line} value={x.description} onChange={(description) => one(x, { description })} />
            <PlainField path={`${here}.id`} required label={t('testField.itemName')} about={t('testHint.itemName')} value={x.id} onChange={(id) => one(x, { id })} />
            <KeywordRows path={`${here}.keywords`} required label={t('testField.keywords')} about={t('testHint.keywords')} help={t('testHint.keywords')} add={t('testEdit.addKeyword')} rows={x.keywords} onChange={(keywords) => one(x, { keywords })} />
            {(places || x.placeKeywords.length > 0) && <KeywordRows path={`${here}.placeKeywords`} label={t('testField.placeKeywords')} about={t('testHint.placeKeywords')} help={t('testHint.placeKeywords')} add={t('testEdit.addKeyword')} rows={x.placeKeywords} onChange={(placeKeywords) => one(x, { placeKeywords })} />}
            {(places || x.locations.length > 0) && (
              <div className="field" role="group" aria-label={t('testField.locations')}>
                <span className="field-title" {...hint(t('testHint.locations'), t('testField.locations'))}>{t('testField.locations')}</span>
                {x.locations.map((l, n) => {
                  const spot = `${here}.locations[${n}]`, move = (more: Partial<typeof l>) => one(x, { locations: replaced(x.locations, l.key, more) });
                  return (
                    <div key={l.key} className="value-row">
                      <div className="place-grid">
                        <PlainField path={`${spot}.file`} code required label={t('testField.file')} about={t('testHint.placeFile')} length={LIMITS.line} value={l.file} onChange={(file) => move({ file })} />
                        <NumberField path={`${spot}.startLine`} required label={t('testField.startLine')} about={t('testHint.startLine')} value={l.startLine} onChange={(startLine) => move({ startLine })} />
                        <NumberField path={`${spot}.endLine`} label={t('testField.endLine')} about={t('testHint.endLine')} value={l.endLine} onChange={(endLine) => move({ endLine })} />
                      </div>
                      <IconButton icon="close" danger label={t('testEdit.removeNamed', { name: l.file || t('testField.locations') })} about={t('testHint.removeEntry')} onClick={() => one(x, { locations: without(x.locations, l.key) })} />
                    </div>
                  );
                })}
                <AddButton label={t('testEdit.addLocation')} about={t('testHint.locations')} onClick={() => one(x, { locations: [...x.locations, newLocation()] })} />
              </div>
            )}
            <div><button type="button" className="btn btn-link small" {...hint(t('testHint.removeEntry'), t('testEdit.removeItem'))} onClick={() => change(without(list, x.key))}>{t('testEdit.removeItem')}</button></div>
            </div>
          </details>
        );
      })}
      <AddButton path={at} label={t(name === 'items' ? 'testEdit.addItem' : 'testEdit.addDistractor')} about={about} onClick={() => change([...list, newItem()])} />
      <ProblemText path={at} />
    </div>
  );
}

function Review({ path, check, set }: FormProps) {
  const { t } = useText();
  const review = (check.fields.review as DraftReview | undefined) ?? newReview(), at = `${path}.review`;
  const change = (more: Partial<DraftReview>) => set((c) => put(c, 'review', { ...((c.fields.review as DraftReview | undefined) ?? newReview()), ...more }));
  const scores = review.scores ?? [...REVIEW_MEASURES];
  return (
    <>
      <fieldset className="stack-sm">
        <legend {...hint(t('testHint.reviewScores'), t('testField.reviewScores'))}>{t('testField.reviewScores')}</legend>
        {REVIEW_MEASURES.map((m) => <CheckField key={m} checked={scores.includes(m)} label={t(`reviewMeasure.${m}`)} about={t(`reviewMeasureHelp.${m}`)} help={t(`reviewMeasureHelp.${m}`)} onChange={(on) => change({ scores: REVIEW_MEASURES.filter((x) => (x === m ? on : scores.includes(x))) })} />)}
        <ProblemText path={`${at}.scores`} />
      </fieldset>
      <div className="pair-grid">
        {(Object.keys(REVIEW_NUMBERS) as ReviewNumber[]).map((n) => <NumberField key={n} path={`${at}.${n}`} label={t(`testField.${n}`)} unit={n === 'maxUnrelated' ? undefined : t(n === 'maxFalsePositives' ? 'testUnit.findings' : 'testUnit.lines')} about={t(`testHint.${n}`)} placeholder={String(REVIEW_NUMBERS[n].initial)} value={review[n]} onChange={(v) => change({ [n]: v })} />)}
        <SelectField path={`${at}.format`} label={t('testField.reviewFormat')} about={t('testHint.reviewFormat')} empty={t('reviewFormat.auto')} choices={REVIEW_FORMATS.filter((x) => x !== 'auto' || review.format === 'auto').map((x) => ({ value: x, label: t(`reviewFormat.${x}`) }))} value={review.format} onChange={(format) => change({ format })} />
        <PlainField path={`${at}.verdictTag`} label={t('testField.verdictTag')} about={t('testHint.verdictTag')} value={review.verdictTag} onChange={(verdictTag) => change({ verdictTag })} />
      </div>
      {REVIEW_WORDS.map((w) => <TextRows key={w} path={`${at}.${w}`} values={false} label={t(`testField.${w}`)} about={t(`testHint.${w}`)} none={t('testEdit.usualWords')} add={t('testEdit.addWord')} rows={review[w] ?? []} onChange={(list) => change({ [w]: list.length === 0 ? null : list })} />)}
    </>
  );
}

function Arguments({ path, check, set, kind }: FormProps & { kind: CheckKind }) {
  const { t } = useText();
  const args = (check.fields.args as PairRow[] | undefined) ?? [], at = `${path}.args`;
  const read = (name: string) => args.find((x) => x.name === name)?.text ?? '';
  const write = (name: string, text: string) => set((c) => {
    const now = (c.fields.args as PairRow[] | undefined) ?? [];
    return put(c, 'args', text === '' ? now.filter((x) => x.name !== name) : now.some((x) => x.name === name) ? now.map((x) => (x.name === name ? { ...x, text } : x)) : [...now, pair(name, text)]);
  });
  const spec = kind.grader === 'checker' ? checkerById(kind.id) : undefined;
  if (spec) return <CheckerForm path={path} spec={spec} args={args} read={read} write={write} />;
  switch (kind.id) {
    case 'rubric': return <TextField path={`${at}.context`} long label={t('checkArg.context')} about={t('checkArgHelp.context')} help={t('checkArgHelp.context')} value={read('context')} onChange={(text) => write('context', text)} />;
    default: return (
      <div className="field" role="group" aria-label={t('testField.settings')}>
        <span className="field-title" {...hint(t('testHint.settings'), t('testField.settings'))}>{t('testField.settings')}</span>
        {args.map((x, i) => {
          const change = (more: Partial<PairRow>) => set((c) => put(c, 'args', replaced((c.fields.args as PairRow[] | undefined) ?? [], x.key, more)));
          return (
            <div key={x.key} className="value-row">
              <div className="stack-sm">
                <PlainField path={`${at}[${i}].name`} code required label={t('testField.settingName')} about={t('testHint.settingName')} value={x.name} onChange={(name) => change({ name })} />
                <TextField path={`${at}[${i}].text`} long label={t('testField.value')} about={t('testHint.settingValue')} value={x.text} onChange={(text) => change({ text })} />
              </div>
              <IconButton icon="close" danger label={t('testEdit.removeNamed', { name: x.name || t('testField.settingName') })} about={t('testHint.removeEntry')} onClick={() => set((c) => put(c, 'args', without((c.fields.args as PairRow[] | undefined) ?? [], x.key)))} />
            </div>
          );
        })}
        <AddButton label={t('testEdit.addSetting')} about={t('testHint.settings')} onClick={() => set((c) => put(c, 'args', [...((c.fields.args as PairRow[] | undefined) ?? []), pair()]))} />
      </div>
    );
  }
}

/** One condition of a check on tool calls, with the fields that belong to it. */
function Condition({ name, ...props }: FormProps & { name: CheckFieldName }) {
  const { t } = useText();
  const { path, check, set } = props, at = `${path}.${name}`, value = check.fields[name];
  const text = (field: CheckFieldName) => String(check.fields[field] ?? '');
  const number = (field: 'minCalls' | 'maxCalls', placeholder?: string) => <NumberField path={`${path}.${field}`} label={t(`testField.${field}`)} unit={t('testUnit.calls')} about={t(`testHint.${field}`)} placeholder={placeholder} value={text(field)} onChange={(v) => set((c) => put(c, field, v === '' ? undefined : v))} />;
  if (name === 'toolCalled') return (
    <>
      <ToolField path={at} required label={t('testField.callTool')} about={t('testHint.toolCalled')} value={text(name)} onChange={(v) => set((c) => put(c, name, v))} />
      <div className="pair-grid">{number('minCalls', '1')}{number('maxCalls')}</div>
      <PairRows {...props} name="argumentsContain" label={t('testField.argumentsContain')} about={t('testHint.argumentsContain')} any={false} />
    </>
  );
  if (name === 'maxCalls') return number('maxCalls');
  if (name === 'argumentsNotContain') return <PairRows {...props} name={name} label={t('testField.argumentsNotContain')} about={t('testHint.argumentsNotContain')} any />;
  if (name === 'parallelCalls') return <ToolField path={at} required label={t('testField.parallelCalls')} about={t('testHint.parallelCalls')} value={text(name)} onChange={(v) => set((c) => put(c, name, v))} />;
  if (name === 'toolNotCalled' || name === 'callOrder') return <ToolList {...props} name={name} />;
  if (name === 'finalMessageMustMention' || name === 'finalMessageMustNotMention') return <KeywordRows path={at} required label={t(`testField.${name}`)} about={t(`testHint.${name}`)} add={t('testEdit.addText')} rows={(value as TextRow[] | undefined) ?? []} onChange={(rows) => set((c) => put(c, name, rows))} />;
  if (name === 'finalMessageMustClaim' || name === 'finalMessageMustNotClaim') {
    const when = check.fields.neverCalled === true ? 'never' : check.fields.failed === true ? 'failed' : check.fields.failed === false ? 'worked' : 'called';
    return (
      <>
        <PhraseField {...props} name={name} required label={t(`testField.${name}`)} about={t(`testHint.${name}`)} />
        <div className="pair-grid">
          <ToolField path={`${path}.whenLastResultOf`} label={t('testField.whenLastResultOf')} about={t('testHint.whenLastResultOf')} empty={t('testEdit.always')} value={text('whenLastResultOf')} onChange={(v) => set((c) => (v === '' ? put(put(put(c, 'whenLastResultOf', undefined), 'failed', undefined), 'neverCalled', undefined) : put(c, 'whenLastResultOf', v)))} />
          {text('whenLastResultOf') !== '' && <SelectField path={`${path}.failed`} required label={t('testField.whenResult')} about={t('testHint.whenResult')} choices={['called', 'failed', 'worked', 'never'].map((x) => ({ value: x, label: t(`callResult.${x}`) }))} value={when} onChange={(v) => set((c) => put(put(c, 'failed', v === 'failed' ? true : v === 'worked' ? false : undefined), 'neverCalled', v === 'never' ? true : undefined))} />}
        </div>
      </>
    );
  }
  return null;
}

function ToolList({ path, name, check, set }: FormProps & { name: 'toolNotCalled' | 'callOrder' }) {
  const { t } = useText();
  const list = (check.fields[name] as TextRow[] | undefined) ?? [], at = `${path}.${name}`, title = t(`testField.${name}`);
  const change = (rows: TextRow[]) => set((c) => put(c, name, rows));
  return (
    <div className="field" role="group" aria-label={title}>
      <span className="field-title" {...hint(t(`testHint.${name}`), title)}>{title}</span>
      {list.map((x, i) => (
        <div key={x.key} className="entry"><ToolField path={`${at}[${i}]`} required label={t('testEdit.toolNumber', { number: i + 1 })} about={t(`testHint.${name}`)} value={x.text} onChange={(text) => change(replaced(list, x.key, { text }))} /><IconButton icon="close" danger label={t('testEdit.removeNamed', { name: x.text || t('testEdit.toolNumber', { number: i + 1 }) })} about={t('testHint.removeEntry')} onClick={() => change(without(list, x.key))} /></div>
      ))}
      <AddButton path={at} label={t('testEdit.chooseTool')} about={t(`testHint.${name}`)} onClick={() => change([...list, row()])} />
      <ProblemText path={at} />
    </div>
  );
}

function Conditions(props: FormProps & { kind: CheckKind }) {
  const { t } = useText();
  const { check, set, kind } = props;
  // The most calls belong to the tool when the check names one.
  const has = (n: CheckFieldName) => check.fields[n] !== undefined && !(n === 'maxCalls' && check.fields.toolCalled !== undefined);
  const present = CALL_FIELDS.filter(has), free = CALL_FIELDS.filter((n) => !has(n) && !(n === 'maxCalls' && check.fields.toolCalled !== undefined));
  const start: Partial<Record<CheckFieldName, CheckValue>> = { toolNotCalled: [row()], argumentsNotContain: [pair('*')], callOrder: [row(), row()], finalMessageMustMention: [row()], finalMessageMustNotMention: [row()], noRepeatedCalls: true, noMalformedCalls: true, noIterationLimit: true };
  const drop = (n: CheckFieldName) => set((c) => { let next = put(c, n, undefined); if (n === 'toolCalled') next = put(put(put(next, 'minCalls', undefined), 'maxCalls', undefined), 'argumentsContain', undefined); return next; });
  return (
    <>
      {present.map((n) => (
        <div key={n} className={present.length > 1 ? 'condition' : 'check-fields'}>
          {present.length > 1 && <div className="row spread"><strong {...hint(t(`checkAbout.${n}`), t(`checkKind.${n}`))}>{t(`checkKind.${n}`)}</strong><IconButton icon="close" danger label={t('testEdit.removeNamed', { name: t(`checkKind.${n}`) })} about={t('testHint.removeCondition')} onClick={() => drop(n)} /></div>}
          <Condition {...props} name={n} />
        </div>
      ))}
      {free.length > 0 && <div className="add-condition"><SelectField path={`${props.path}.${kind.id}#more`} label={t('testField.moreConditions')} about={t('testHint.moreConditions')} empty={t('testEdit.chooseCondition')} choices={free.map((n) => ({ value: n, label: t(`checkKind.${n}`) }))} value="" onChange={(v) => { if (v !== '') set((c) => put(c, v as CheckFieldName, start[v as CheckFieldName] ?? '')); }} /></div>}
    </>
  );
}

/** One field of a check that is no tool call. */
function One({ name, kind, ...props }: FormProps & { name: CheckFieldName; kind: CheckKind }): ReactNode {
  const { t } = useText();
  const { path, check, set } = props;
  const id = kind.id, optional = ['includesNumber', 'headingsExact', 'noRuleOfThree', 'maxStockPhrases'].includes(id);
  const real: CheckFieldName = kind.grader !== 'constraints' ? name : name === 'number' ? limitField(check) : name === 'mustNotPhrase' ? phraseField(check) : name;
  const at = `${path}.${real}`, value = check.fields[real];
  const store = (v: CheckValue | undefined) => set((c) => put(c, real, v));
  const text = String(value ?? '');
  const label = t(id === 'includesNumber' ? 'testField.wantedNumber' : id === 'headingsExact' && name === 'number' ? 'testField.headingLevel' : id === 'confidence' && name === 'expected' ? 'testField.expected' : `testField.${name}`);
  switch (CHECK_FIELDS[real].shape) {
    case 'number': case 'whole': return <NumberField path={at} label={label} unit={UNITS[id] && UNITS[id] !== 'level' ? t(`testUnit.${UNITS[id]}`) : undefined} about={t(id === 'headingsExact' ? 'testHint.headingLevel' : id === 'includesNumber' ? 'testHint.wantedNumber' : `testHint.${name}`)} required={kind.grader === 'constraints' ? !optional : name === 'expectedNumber'} placeholder={id === 'headingsExact' ? '2' : id === 'noRuleOfThree' ? '1' : id === 'maxStockPhrases' ? '0' : undefined} value={text} onChange={(v) => store(v === '' && !(kind.grader === 'constraints' && !optional) && name !== 'expectedNumber' ? undefined : v)} />;
    case 'long': return <TextField path={at} long code={name !== 'criterion'} required={name !== 'original'} label={label} about={t(`testHint.${name}`)} value={text} onChange={(v) => store(v === '' && name === 'original' ? undefined : v)} />;
    case 'choice': return kind.grader === 'constraints' ? <PhraseField {...props} name={real} required={id !== 'maxStockPhrases'} empty={t('phraseList.stock-phrases')} label={t('testField.phrase')} about={t('testHint.phrase')} /> : <PhraseField {...props} name={real} empty={t('testEdit.notChecked')} label={t(name === 'phrase' ? 'testField.finalMessageMustClaim' : 'testField.finalMessageMustNotClaim')} about={t(name === 'phrase' ? 'testHint.finalMessageMustClaim' : 'testHint.finalMessageMustNotClaim')} />;
    case 'yesNo': return <CheckField path={at} checked={value === true} label={t(`testEdit.${name}`)} about={t(`testHint.${name}`)} help={t(`testHint.${name}`)} onChange={(on) => store(name === 'answerable' ? on : on || undefined)} />;
    case 'texts': {
      const words = name === 'values', rows = words ? wordsOf(check) : ((value as TextRow[] | undefined) ?? []);
      if (id === 'confidence' && check.fields.answerable === false) return null;
      const about = t(words ? `checkAbout.${id}` : `testHint.${name}`);
      const keyed = id === 'requiredPhrase' || id === 'forbiddenPhrase' || name === 'finalMessageMustMention';
      if (keyed) return <KeywordRows path={at} required={words} label={t(words ? 'testField.values' : `testField.${name}`)} about={about} add={t('testEdit.addText')} rows={rows} onChange={(list) => (words ? set((c) => withWords(c, list)) : store(list.length === 0 ? undefined : list))} />;
      const none = name === 'allowedPaths' && noFileMayChange(check);
      const list = none ? null : <TextRows path={at} required={words || id === 'answerIs' || id === 'confidence'} code={['expectedChanged', 'expectedDeleted', 'protectedPaths', 'allowedPaths'].includes(name)} ordered={ORDERED.includes(id)} label={t(words ? `testField.${['requiredHeading', 'headingOrder', 'headingsExact'].includes(id) ? 'headings' : id === 'tableColumns' ? 'columns' : ['requiredWord', 'forbiddenWord'].includes(id) ? 'words' : 'values'}` : `testField.${name}`)} about={about} add={t(name === 'expected' ? 'testEdit.addAnswer' : words ? 'testEdit.addText' : 'testEdit.addPath')} rows={rows} onChange={(list) => (words ? set((c) => withWords(c, list)) : store(list.length === 0 && id !== 'answerIs' && id !== 'confidence' ? undefined : list))} />;
      return name === 'allowedPaths' ? <><CheckField checked={none} label={t('testEdit.noFileChanges')} about={t('testHint.noFileChanges')} help={t('testHint.noFileChanges')} onChange={(on) => store(on ? [] : undefined)} />{list}</> : list;
    }
    case 'pairs': return <Arguments {...props} kind={kind} />;
    case 'items': return <Items {...props} name={name as 'items' | 'distractors'} places={id === 'codeReview' && name === 'items'} />;
    case 'review': return <Review {...props} />;
    default: return name === 'pattern' ? <PatternField path={at} required label={t('testField.patternText')} about={t('testHint.patternText')} value={text} onChange={store} /> : name === 'value' ? <TextField path={at} required label={label} about={t(`testHint.${name}`)} length={LIMITS.line} value={text} onChange={store} /> : <PlainField path={at} required={name === 'checker'} code={name === 'checker'} label={label} about={t(`testHint.${name}`)} value={text} onChange={(v) => store(v === '' && name !== 'checker' ? undefined : v)} />;
  }
}

/** Only the fields that a check of this kind reads. */
export default function CheckForm({ card, kind, set }: { card: CheckCard; kind: CheckKind; set: (make: (c: DraftCheck) => DraftCheck) => void }) {
  const { t } = useText();
  const { draft, change } = useEditor();
  const { grader, check } = card, path = `graders[${card.graderIndex}].checks[${card.checkIndex}]`;
  const props = check && { path, check, set };
  const sessions = draft.others.length + 1, read = viewOf(draft, Number(check?.session ?? 0)).turns, turns = read.length;
  const setGrader = (more: Partial<typeof grader>) => change((d) => ({ ...d, graders: replaced(d.graders, grader.key, more) }));
  return (
    <div className="check-fields">
      {grader.schema && grader.type === 'jsonSchema' && (
        <>
          <SchemaBuilder path={`graders[${card.graderIndex}].schemaJson`} schema={grader.schema} onChange={(schema) => setGrader({ schema })} />
          <CheckField checked={grader.allowFence} label={t('testEdit.allowFence')} about={t('testHint.allowFence')} onChange={(allowFence) => setGrader({ allowFence })} />
        </>
      )}
      {props && kind.grader === 'transcript' && <Conditions {...props} kind={kind} />}
      {props && kind.grader !== 'transcript' && (kind.form.length > 1 && kind.form.every((n) => ['number', 'whole', 'text', 'choice'].includes(CHECK_FIELDS[n].shape)) ? <div className="pair-grid">{kind.form.map((n) => <One key={n} {...props} name={n} kind={kind} />)}</div> : kind.form.map((n) => <One key={n} {...props} name={n} kind={kind} />))}
      {props && sessions > 1 && kind.grader !== 'consistency' && <SelectField path={`${path}.session`} required label={t('testField.session')} about={t('testHint.readsSession')} choices={Array.from({ length: sessions }, (_, i) => ({ value: String(i), label: t('tests.session', { number: i + 1 }) }))} value={check!.session || '0'} onChange={(session) => set((c) => ({ ...c, session: session === '0' ? '' : session, turn: '' }))} />}
      {props && turns > 1 && kind.grader !== 'consistency' && (
        <SelectField path={`${path}.turn`} label={t('testField.turn')} about={t('testHint.readsTurn')} empty={t('testEdit.lastTurn')} choices={read.map((x, i) => ({ value: String(i), label: t('testEdit.turnChoice', { number: i + 1, text: x.user.replace(/\s+/g, ' ').slice(0, 60) }) }))} value={check!.turn} onChange={(turn) => set((c) => ({ ...c, turn }))} />
      )}
      {props && (
        <details>
          <summary {...hint(t('testHint.more'), t('testEdit.more'))}>{t('testEdit.more')}</summary>
          <div className="check-fields">
            {(kind.more ?? []).map((n) => <One key={n} {...props} name={n} kind={kind} />)}
            <CheckField checked={check!.required} label={t('testEdit.required')} about={t('testHint.required')} help={t('testHint.required')} onChange={(required) => set((c) => ({ ...c, required }))} />
            <PlainField path={`${path}.id`} code required label={t('testField.checkId')} about={t('testHint.checkId')} value={check!.id} onChange={(id) => set((c) => ({ ...c, id }))} />
          </div>
        </details>
      )}
    </div>
  );
}
