import { useText } from '../../../i18n/useText.ts';
import { formatLanguage } from '../../../i18n/formatters.ts';
import { hint } from '../../../i18n/hints.ts';
import { COMPLEXITIES, complexityText, LANGUAGES, LINE_RULES, type CheckerArg, type CheckerSpec, type ReadArg } from '../../../testcases/checkers.ts';
import { row } from '../../../testcases/draft.ts';
import { LIMITS, PHRASE_LISTS } from '../../../testcases/fields.ts';
import { readData, writeGrid } from '../../../testcases/jsonValue.ts';
import { StoredData, useRows } from './dataInputs.tsx';
import Grid from './GridEdit.tsx';
import { AddButton, BareText, IconButton, NumberField, ProblemText, replaced, SelectField, TextField, TextRows, without } from './inputs.tsx';
import { KeywordRows, PatternField } from './patternInputs.tsx';
import { ToolField } from './ToolsSection.tsx';

interface ArgProps { path: string; arg: CheckerArg; value: string; read: ReadArg; onChange: (text: string) => void }

/** Entries that the check stores as one text. */
function ListArg({ path, arg, value, onChange }: ArgProps) {
  const { t } = useText();
  const [rows, set] = useRows(value, arg.sep, onChange), label = t(`checkArg.${arg.label}`), about = t(`checkArgHelp.${arg.label}`);
  if (arg.shape === 'names') return <TextRows path={path} required={arg.required} label={label} about={about} help={about} add={t('testEdit.addEntry')} rows={rows} onChange={set} />;
  if (arg.shape === 'keywords' || arg.shape === 'patterns') return <KeywordRows path={path} bare={arg.shape === 'patterns'} required={arg.required} label={label} about={about} help={about} add={t('testEdit.addEntry')} rows={rows} onChange={set} />;
  // A rule or a pair has parts of its own.
  const parts = (text: string): string[] => text.split(arg.shape === 'links' ? arg.link : '|');
  const cut = (text: string) => text.replaceAll(arg.sep, ' ').replaceAll(arg.shape === 'links' ? arg.link : '|', ' ');
  return (
    <div className="field" role="group" aria-label={label}>
      <span className="field-title" {...hint(about, label)}>{label}</span>
      <p className="field-help">{about}</p>
      {rows.map((r, i) => {
        const p = parts(r.text), name = t('testEdit.entry', { name: label, number: i + 1 }), store = (next: readonly string[]) => set(replaced(rows, r.key, { text: next.join(arg.shape === 'links' ? arg.link : '|') }));
        return (
          <div key={r.key} className="entry">
            {arg.shape === 'links' ? (
              <div className="link-edit">
                <BareText path={`${path}[${i}]`} label={t('testEdit.entry', { name, number: 1 })} about={about} value={p[0] ?? ''} length={LIMITS.line} onChange={(text) => store([cut(text), p[1] ?? ''])} />
                <span className="muted small">{t(arg.name === 'before' ? 'testEdit.linkBefore' : 'testEdit.linkApart')}</span>
                <BareText path={`${path}[${i}]#1`} label={t('testEdit.entry', { name, number: 2 })} about={about} value={p[1] ?? ''} length={LIMITS.line} onChange={(text) => store([p[0] ?? '', cut(text)])} />
              </div>
            ) : (
              <div className="link-edit">
                <select data-path={`${path}[${i}]`} value={p[0] ?? ''} aria-label={name} {...hint(t('testHint.lineRule'), name)} onChange={(e) => store([e.target.value, ...(LINE_RULES[e.target.value] ?? []).map(() => '')])}>{[...Object.keys(LINE_RULES), ...(p[0] && !(p[0] in LINE_RULES) ? [p[0]] : [])].map((x) => <option key={x} value={x}>{x in LINE_RULES ? t(`lineRule.${x}`) : x}</option>)}</select>
                {(LINE_RULES[p[0] ?? ''] ?? []).map((kind, n) => { const what = t(kind === 'number' ? ['end', 'question', 'capitals', 'parentheses'].includes(p[0]!) ? 'testField.lineNumber' : 'testField.number' : 'testField.wordOrLetter'); return <BareText key={n} path={`${path}[${i}]#${n + 1}`} label={`${name}: ${what}`} about={t('testHint.lineRulePart')} placeholder={what} value={p[n + 1] ?? ''} length={LIMITS.line} onChange={(text) => store((LINE_RULES[p[0]!] ?? []).reduce<string[]>((all, _, k) => [...all, k === n ? cut(text) : p[k + 1] ?? ''], [p[0]!]))} />; })}
              </div>
            )}
            <IconButton icon="close" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={() => set(without(rows, r.key))} />
          </div>
        );
      })}
      <AddButton path={path} label={t('testEdit.addEntry')} about={t('testHint.addEntry')} onClick={() => set([...rows, row(arg.shape === 'links' ? arg.link : 'lines|')])} />
      <ProblemText path={path} />
    </div>
  );
}

/** A table of lines with commas, such as the houses of a puzzle. */
function LinesArg({ path, arg, value, onChange }: ArgProps) {
  const { t } = useText();
  return <Grid path={path} plain label={t(`checkArg.${arg.label}`)} about={t(`checkArgHelp.${arg.label}`)} value={value === '' ? '' : writeGrid(value.split('\n').map((r) => r.split(',').map((c) => c.trim())))} onChange={(text) => onChange((readData(text)?.children ?? []).map((r) => r.children.map((c) => c.text.replace(/[,\n]/g, ' ')).join(',')).filter((r) => /[^,\s]/.test(r)).join('\n'))} />;
}

function Arg({ path, arg, value, read, onChange }: ArgProps) {
  const { t } = useText();
  const label = t(`checkArg.${arg.label}`), about = t(`checkArgHelp.${arg.label}`), same = { path, label, about, required: arg.required, value, onChange };
  switch (arg.shape) {
    case 'number': return <NumberField {...same} unit={arg.unit ? t(`testUnit.${arg.unit}`) : undefined} placeholder={arg.placeholder} />;
    case 'long': case 'code': return <TextField {...same} long code={arg.shape === 'code'} help={about} />;
    case 'phrase': return <SelectField {...same} help={about} empty={t('testEdit.notChecked')} choices={PHRASE_LISTS.map((p) => ({ value: p, label: t(`phraseList.${p}`) }))} />;
    case 'tool': return <ToolField {...same} empty={arg.required ? undefined : t('testEdit.noTool')} />;
    case 'language': return <SelectField {...same} help={about} choices={LANGUAGES.map((x) => ({ value: x, label: formatLanguage(x) }))} />;
    case 'choice': return <SelectField {...same} help={about} empty={arg.placeholder ? t(`checkChoice.${arg.placeholder}`) : undefined} choices={arg.choices.filter((x) => x !== arg.placeholder || value === x).map((x) => ({ value: x, label: arg.choices === COMPLEXITIES ? complexityText(x) : t(`checkChoice.${x}`) }))} />;
    case 'pattern': return <PatternField {...same} mark="re:" />;
    case 'names': case 'keywords': case 'patterns': case 'lineRules': case 'links': return <ListArg path={path} arg={arg} value={value} read={read} onChange={onChange} />;
    case 'rows': return <LinesArg path={path} arg={arg} value={value} read={read} onChange={onChange} />;
    case 'grid': return <Grid path={path} label={label} about={about} value={value} onChange={onChange} />;
    case 'value': case 'files': case 'calls': case 'functionTests': case 'programCases': return <StoredData {...same} shape={arg.shape} name={read('function') || t('checkArg.function')} />;
    default: return <TextField {...same} help={about} placeholder={arg.placeholder} length={LIMITS.line} />;
  }
}

/** The settings of a check that Waffle knows, each in the form that fits it. */
export default function CheckerForm({ path, spec, read, write }: { path: string; spec: CheckerSpec; read: ReadArg; write: (name: string, text: string) => void }) {
  return <>{spec.args(read).map((a) => <Arg key={a.name} path={`${path}.args.${a.name}`} arg={a} value={read(a.name)} read={read} onChange={(text) => write(a.name, text)} />)}</>;
}
