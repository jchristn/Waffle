import { useState } from 'react';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import type { PartSpec, PartsSpec } from '../../../testcases/argParts.ts';
import type { CheckerArg, ReadArg } from '../../../testcases/checkers.ts';
import { row } from '../../../testcases/draft.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { newKey, type Keyed } from '../../../testcases/keys.ts';
import { useRows } from './dataInputs.tsx';
import { useEditor } from './EditorContext.ts';
import { AddButton, CheckField, IconButton, MoveButtons, moved, NumberField, PlainField, ProblemText, replaced, SelectField, TextField, TextRows, without } from './inputs.tsx';
import { Keyword } from './patternInputs.tsx';
import { ToolField } from './ToolsSection.tsx';

export interface ArgProps { path: string; arg: CheckerArg; value: string; read: ReadArg; onChange: (text: string) => void; /** Changes another setting of the check. */ write: (name: string, text: string) => void }

/** A list inside of an entry, such as the names of several pools. */
function PartList({ path, part: c, value, onChange, label, about }: { path: string; part: PartSpec; value: string; onChange: (text: string) => void; label: string; about: string }) {
  const { t } = useText();
  const [rows, set] = useRows(value, c.sep ?? ',', onChange);
  return <TextRows path={path} required={!c.optional} label={label} about={about} add={t('testEdit.addEntry')} rows={rows} onChange={set} />;
}

/** One part of an entry, in the field that fits it. */
function Part({ path, part: c, value, onChange }: { path: string; part: PartSpec; value: string; onChange: (text: string) => void }) {
  const { t } = useText();
  const label = t(`checkPart.${c.label}`), about = t(`checkPartHelp.${c.label}`), same = { path, label, about, required: !c.optional, value, onChange };
  switch (c.kind) {
    case 'number': return <NumberField {...same} />;
    case 'choice': return <SelectField {...same} empty={c.optional ? t(`partChoice.${c.group}_none`) : undefined} choices={(c.choices ?? []).map((x) => ({ value: x, label: t(`partChoice.${c.group}_${x}`) }))} />;
    case 'tool': return <ToolField {...same} />;
    case 'list': return <PartList path={path} part={c} value={value} onChange={onChange} label={label} about={about} />;
    case 'keyword': return <div className="field" role="group" aria-label={label}><span className="field-title" {...hint(about, label)}>{label}</span><Keyword path={path} value={value} label={label} about={about} bare={false} onChange={onChange} /><ProblemText path={path} /></div>;
    default: return <TextField {...same} placeholder={c.placeholder} length={LIMITS.line} />;
  }
}

function Parts({ path, spec, sep, text, onChange }: { path: string; spec: PartsSpec; sep: string; text: string; onChange: (text: string) => void }) {
  const [kept, setKept] = useState<{ of: string; parts: string[] } | null>(null);
  // Reading takes blanks off the ends. What somebody types now keeps them, so that another word can follow.
  const parts = kept?.of === text ? kept.parts : spec.read(text);
  const set = (at: number, next: string, plain: boolean) => {
    // A sign that stands between the parts would start another part.
    const clean = plain ? [...spec.cut, ...(sep === '' ? [] : [sep])].reduce((all, sign) => all.replaceAll(sign, ' '), next) : next;
    const length = Math.max(parts.length, at + 1);
    const all = at === 0 && spec.resets ? [clean] : Array.from({ length }, (_, i) => (i === at ? clean : parts[i] ?? '')), made = spec.write(all);
    setKept({ of: made, parts: all });
    onChange(made);
  };
  return <div className="pair-grid">{spec.columns(parts).map((c, i) => <Part key={`${i} ${c.label}`} path={`${path}.${i}`} part={c} value={parts[i] ?? ''} onChange={(next) => set(i, next, c.kind === 'text')} />)}</div>;
}

/** Entries that consist of several parts, each part with a field of its own. */
export function PartsArg({ path, arg, value, onChange }: ArgProps) {
  const { t } = useText();
  const [rows, set] = useRows(value, arg.sep || '\n', onChange), spec = arg.parts!, label = t(`checkArg.${arg.label}`), about = t(`checkArgHelp.${arg.label}`);
  const title = <><span className="field-title" {...hint(about, label)}>{label}{arg.required && <span className="required" data-hint={t('form.required')} aria-hidden="true"> *</span>}</span><p className="field-help">{about}</p></>;
  if (arg.sep === '') return <div className="field" role="group" aria-label={label} data-path={path} tabIndex={-1}>{title}<Parts path={`${path}[0]`} spec={spec} sep="" text={value} onChange={onChange} /><ProblemText path={path} /></div>;
  return (
    <div className="field" role="group" aria-label={label}>
      {title}
      {rows.map((r, i) => {
        const name = t('testEdit.entry', { name: label, number: i + 1 });
        return (
          <div key={r.key} className="condition" role="group" aria-label={name}>
            <div className="with-remove"><Parts path={`${path}[${i}]`} spec={spec} sep={arg.sep} text={r.text} onChange={(text) => set(replaced(rows, r.key, { text }))} /><IconButton icon="close" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={() => set(without(rows, r.key))} /></div>
          </div>
        );
      })}
      <AddButton path={path} label={t('testEdit.addEntry')} about={t('testHint.addEntry')} onClick={() => set([...rows, row(spec.fresh)])} />
      <ProblemText path={path} />
    </div>
  );
}

/** A setting that is on or off. */
export function FlagArg({ path, arg, value, onChange }: ArgProps) {
  const { t } = useText();
  return <CheckField path={path} checked={arg.strict ? value === arg.on : value !== ''} label={t(`checkArg.${arg.label}`)} about={t(`checkArgHelp.${arg.label}`)} help={t(`checkArgHelp.${arg.label}`)} onChange={(on) => onChange(on ? arg.on : '')} />;
}

/** One keyword: a text, one of several texts, or a pattern. */
export function KeywordArg({ path, arg, value, onChange }: ArgProps) {
  const { t } = useText();
  const label = t(`checkArg.${arg.label}`), about = t(`checkArgHelp.${arg.label}`);
  return (
    <div className="field" role="group" aria-label={label} data-path={path} tabIndex={-1}>
      <span className="field-title" {...hint(about, label)}>{label}{arg.required && <span className="required" data-hint={t('form.required')} aria-hidden="true"> *</span>}</span>
      <p className="field-help">{about}</p>
      <Keyword path={`${path}#text`} value={value} label={label} about={about} bare={false} onChange={onChange} />
      <ProblemText path={path} />
    </div>
  );
}

/** A message of the conversation. Checks count from zero, and people from one. */
export function TurnArg({ path, arg, value, onChange }: ArgProps) {
  const { t } = useText();
  const { draft } = useEditor();
  const count = Math.max(draft.turns.length, ...draft.others.map((s) => s.turns.length)), about = t(`checkArgHelp.${arg.label}`);
  return <SelectField path={path} required={arg.required} label={t(`checkArg.${arg.label}`)} about={about} help={about} choices={Array.from({ length: count }, (_, i) => ({ value: String(i), label: t('tests.userTurn', { turn: i + 1 }) }))} value={value} onChange={onChange} />;
}

interface Line extends Keyed { words: string; has: string; starts: string }
/** What each sentence of a reply must be like. Three settings of the check hold one list each. */
export function SentencesArg({ path, arg, read, write }: ArgProps) {
  const { t } = useText();
  const [kept, setKept] = useState<{ of: string; lines: Line[] } | null>(null), [keys] = useState<string[]>([]);
  const stored = [read('words'), read('contains'), read('starts')] as const, of = JSON.stringify(stored), label = t(`checkArg.${arg.label}`), about = t(`checkArgHelp.${arg.label}`);
  const list = (text: string) => (text === '' ? [] : text.split(',')), words = list(stored[0]), has = list(stored[1]), starts = stored[2].split('');
  const key = (i: number) => (keys[i] ??= newKey());
  const lines = kept?.of === of ? kept.lines : Array.from({ length: Math.max(words.length, has.length, starts.length) }, (_, i): Line => ({ key: key(i), words: (words[i] ?? '').trim(), has: has[i] ?? '', starts: (starts[i] ?? '').trim() }));
  const store = (next: Line[]) => {
    const all = [next.map((x) => x.words.replaceAll(',', '')).join(','), next.some((x) => x.has !== '') ? next.map((x) => x.has.replaceAll(',', ' ').trim()).join(',') : '', next.some((x) => x.starts !== '') ? next.map((x) => x.starts || ' ').join('') : ''];
    setKept({ of: JSON.stringify(all), lines: next });
    ['words', 'contains', 'starts'].forEach((name, i) => write(name, all[i]!));
  };
  return (
    <div className="field" role="group" aria-label={label}>
      <span className="field-title" {...hint(about, label)}>{label}<span className="required" data-hint={t('form.required')} aria-hidden="true"> *</span></span>
      <p className="field-help">{about}</p>
      {lines.map((x, i) => {
        const name = t('testEdit.sentenceNumber', { number: i + 1 }), set = (more: Partial<Line>) => store(replaced(lines, x.key, more));
        return (
          <div key={x.key} className="condition" role="group" aria-label={name}>
            <div className="row spread"><strong {...hint(about, name)}>{name}</strong><span className="row-tight"><MoveButtons index={i} count={lines.length} name={name} onMove={(to) => store(moved(lines, i, to))} /><IconButton icon="close" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={() => store(without(lines, x.key))} /></span></div>
            <div className="pair-grid">
              <NumberField path={`${path}[${i}]`} required label={t('checkPart.sentenceWords')} about={t('checkPartHelp.sentenceWords')} value={x.words} onChange={(text) => set({ words: text })} />
              <PlainField path={`${path}[${i}].has`} label={t('checkPart.sentenceHas')} about={t('checkPartHelp.sentenceHas')} value={x.has} onChange={(text) => set({ has: text })} />
              <PlainField path={`${path}[${i}].starts`} length={1} label={t('checkPart.sentenceStarts')} about={t('checkPartHelp.sentenceStarts')} value={x.starts} onChange={(text) => set({ starts: text.trim() })} />
            </div>
          </div>
        );
      })}
      <AddButton path={path} label={t('testEdit.addSentence')} about={t('testHint.addEntry')} onClick={() => store([...lines, { key: newKey(), words: '', has: '', starts: '' }])} />
      <ProblemText path={path} />
    </div>
  );
}

function OneOrMany({ path, sep, value, onChange, label, about, required }: { path: string; sep: string; value: string; onChange: (text: string) => void; label: string; about: string; required: boolean }) {
  const { t } = useText();
  const [rows, set] = useRows(value, sep || '\n', onChange);
  return sep === '' ? <TextField path={path} required={required} label={label} about={about} help={about} length={LIMITS.line} value={value} onChange={onChange} /> : <TextRows path={path} required={required} label={label} about={about} help={about} add={t('testEdit.addEntry')} rows={rows} onChange={set} />;
}

/** A setting that holds for every conversation, unless one of them has its own. */
export function PerTalkArg({ path, arg, value, read, onChange, write }: ArgProps) {
  const { t } = useText();
  const { draft } = useEditor();
  const [begun, setBegun] = useState<readonly number[]>([]);
  const label = t(`checkArg.${arg.label}`), about = t(`checkArgHelp.${arg.label}`), count = draft.others.length + 1, own = (i: number) => read(`${arg.name}.${i}`) !== '' || begun.includes(i);
  // A conversation that is gone can still have its own setting, which must be seen to be removed.
  const all = Array.from({ length: Math.max(count, 50) }, (_, i) => i), shown = all.filter(own), free = all.filter((i) => i < count && !own(i));
  return (
    <div className="stack-sm">
      <OneOrMany path={path} sep={arg.sep} required={free.length > 0} label={label} about={about} value={value} onChange={onChange} />
      {shown.map((i) => {
        const name = t('testEdit.inTalk', { name: label, number: i + 1 });
        return <div key={i} className="condition with-remove"><OneOrMany path={`${path}.${i}`} sep={arg.sep} required label={name} about={t('testHint.ownInTalk')} value={read(`${arg.name}.${i}`)} onChange={(text) => { setBegun((x) => (x.includes(i) ? x : [...x, i])); write(`${arg.name}.${i}`, text); }} /><IconButton icon="close" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={() => { setBegun((x) => x.filter((n) => n !== i)); write(`${arg.name}.${i}`, ''); }} /></div>;
      })}
      {count > 1 && free.length > 0 && <div className="row">{free.map((i) => <AddButton key={i} label={t('testEdit.ownInTalk', { number: i + 1 })} about={t('testHint.ownInTalk')} onClick={() => setBegun((x) => [...x, i])} />)}</div>}
    </div>
  );
}
