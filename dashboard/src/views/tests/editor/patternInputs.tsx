import { useEffect, useId, useMemo, useState } from 'react';
import Icon from '../../../components/Icon.tsx';
import { useSession } from '../../../context/SessionContext.tsx';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { row, type TextRow } from '../../../testcases/draft.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { PATTERN_FORMS, readKeyword, readPattern, writeKeyword, writePattern, type PatternForm, type ReadPattern } from '../../../testcases/patterns.ts';
import { likeText } from '../../../testcases/speak.ts';
import { namesIn } from '../../../testcases/values.ts';
import { usePatternBook } from '../patternBook.ts';
import { AddButton, BareText, IconButton, ProblemText, replaced, SelectField, without } from './inputs.tsx';

const WAIT = 300;

/** A text to try, and at once whether the pattern fits it. */
function Sample({ pattern }: { pattern: string }) {
  const { t } = useText();
  const { api } = useSession();
  const book = usePatternBook(), id = useId();
  const [typed, setTyped] = useState<string | null>(null), [fits, setFits] = useState<{ of: string; fits: boolean | null } | null>(null);
  const known = book.get(pattern), text = typed ?? known?.match ?? known?.examples[0] ?? '', asked = JSON.stringify([pattern, text]);
  const waits = pattern === '' || text === '' || namesIn(pattern).length > 0;
  useEffect(() => {
    if (waits) return undefined;
    const abort = new AbortController();
    const timer = window.setTimeout(() => { api.explainPatterns({ patterns: [pattern], sample: text }, abort.signal).then((r) => setFits({ of: asked, fits: r.patterns[0]?.valid ? r.patterns[0].fits : null }), () => undefined); }, WAIT);
    return () => { window.clearTimeout(timer); abort.abort(); };
  }, [api, asked, pattern, text, waits]);
  if (namesIn(pattern).length > 0) return null;
  return (
    <div className="field sample">
      <label htmlFor={id} {...hint(t('testHint.sample'), t('testEdit.sample'))}>{t('testEdit.sample')}</label>
      <textarea id={id} rows={2} dir="auto" maxLength={LIMITS.line} value={text} {...hint(t('testHint.sample'), t('testEdit.sample'))} onChange={(e) => setTyped(e.target.value)} />
      <span aria-live="polite">{!waits && fits?.of === asked && fits.fits !== null && <span className={`result-mark result-${fits.fits ? 'passed' : 'failed'}`} {...hint(t('testHint.sample'), t(fits.fits ? 'testEdit.fits' : 'testEdit.fitsNot'))}><Icon name={fits.fits ? 'check' : 'close'} size={13} />{t(fits.fits ? 'testEdit.fits' : 'testEdit.fitsNot')}</span>}</span>
    </div>
  );
}

const useForms = () => { const { t } = useText(); return PATTERN_FORMS.map((x) => ({ value: x, label: t(`patternForm.${x}`) })); };
/** Another meaning for the same texts. A pattern of a person starts from what was there, and its texts come back when it still is one of the simple ones. */
function turned(now: ReadPattern, form: PatternForm, source: string): ReadPattern {
  if (form === 'own') return { form, texts: [source] };
  const { texts, form: found } = now.form === 'own' ? readPattern(now.texts[0] ?? '') : now;
  return { form, texts: found === 'own' ? [''] : texts };
}

function Own({ path, value, known = value, onChange, label, start }: { path: string; value: string; /** Name of the pattern in the book. */ known?: string; onChange: (text: string) => void; label: string; start: boolean }) {
  const { t } = useText();
  const book = usePatternBook();
  return (
    <div className="stack-sm">
      {value !== '' && <p className="small" {...hint(t('testHint.fitsText'), t('testEdit.fitsText'))}>{t('testEdit.fitsText', { text: likeText(book, known) })}</p>}
      <details className="exact-pattern" open={start || undefined}>
        <summary {...hint(t('testHint.exactPattern'), t('tests.exactPattern', { count: 1 }))}>{t('tests.exactPattern', { count: 1 })}</summary>
        <BareText path={path} code label={label} about={t('testHint.exactPattern')} value={value} length={LIMITS.line} onChange={onChange} />
        <p className="field-help">{t('testEdit.patternHelp')}</p>
      </details>
    </div>
  );
}

/** The texts of a pattern or a keyword, with "or" between them. */
function Texts({ path, texts, label, about, onChange }: { path: string; texts: readonly string[]; label: string; about: string; onChange: (texts: string[]) => void }) {
  const { t } = useText();
  return (
    <div className="or-list">
      {texts.map((x, i) => (
        <div key={i} className="or-item">
          {i > 0 && <span className="muted small">{t('tests.or')}</span>}
          <BareText path={i === 0 ? path : `${path}#${i}`} label={texts.length > 1 ? t('testEdit.entry', { name: label, number: i + 1 }) : label} about={about} value={x} length={LIMITS.line} onChange={(text) => onChange(texts.map((y, n) => (n === i ? text : y)))} />
          {texts.length > 1 && <IconButton icon="close" danger label={t('testEdit.removeNamed', { name: x || label })} about={t('testHint.removeEntry')} onClick={() => onChange(texts.filter((_, n) => n !== i))} />}
        </div>
      ))}
      <AddButton label={t('testEdit.addOr')} about={t('testHint.addOr')} onClick={() => onChange([...texts, ''])} />
    </div>
  );
}

/** What a reply must have, said in simple words. A pattern of one's own is the last choice. */
export function PatternField({ path, value, onChange, label, about, required, mark = '' }: { path: string; value: string; onChange: (pattern: string) => void; label: string; about: string; required?: boolean; /** What the server puts before the pattern when it ignores capital letters. */ mark?: '' | 're:' }) {
  const { t } = useText();
  const forms = useForms();
  // A choice that the text cannot show yet, such as "own pattern" for a simple text, is kept here.
  const [kept, setKept] = useState<{ of: string; read: ReadPattern; fresh: boolean } | null>(null);
  const read = useMemo(() => readPattern(value), [value]), now = kept?.of === value ? kept.read : read;
  const store = (next: ReadPattern, fresh = false) => { const text = writePattern(next); setKept({ of: text, read: next, fresh }); onChange(text); };
  return (
    <div className="field" role="group" aria-label={label} data-path={path} tabIndex={-1}>
      <span className="field-title" {...hint(about, label)}>{label}{required && <span className="required" data-hint={t('form.required')} aria-hidden="true"> *</span>}</span>
      <div className="pattern-edit">
        <SelectField path={`${path}#form`} required label={t('testField.patternForm')} about={t('testHint.patternForm')} choices={forms} value={now.form} onChange={(form) => store(turned(now, form as PatternForm, value), true)} />
        {now.form === 'own' ? <Own path={`${path}#own`} value={now.texts[0] ?? ''} known={mark + value} label={label} start={kept?.of === value && kept.fresh} onChange={(text) => store({ form: 'own', texts: [text] }, kept?.fresh)} />
          : <Texts path={`${path}#text`} texts={now.texts} label={t('testField.value')} about={about} onChange={(texts) => store({ ...now, texts })} />}
      </div>
      {value !== '' && <Sample pattern={mark + value} />}
      <ProblemText path={path} />
    </div>
  );
}

/** One keyword: a text, one of several texts, or a pattern. */
export function Keyword({ path, value, onChange, label, about, bare }: { path: string; value: string; onChange: (text: string) => void; label: string; about: string; bare: boolean }) {
  const { t } = useText();
  const forms = useForms();
  const [kept, setKept] = useState<{ of: string; read: ReadPattern; fresh: boolean } | null>(null);
  const read = useMemo(() => (bare ? readPattern(value) : readKeyword(value)), [value, bare]), now = kept?.of === value ? kept.read : read;
  const store = (next: ReadPattern, fresh = false) => { const text = bare ? writePattern(next) : writeKeyword(next); setKept({ of: text, read: next, fresh }); onChange(text); };
  const source = value.replace(/^re:/, '');
  return (
    <div className="keyword-edit">
      <select value={now.form} aria-label={`${label}: ${t('testField.patternForm')}`} {...hint(t('testHint.patternForm'), t('testField.patternForm'))} onChange={(e) => store(turned(now, e.target.value as PatternForm, value.startsWith('re:') || bare ? source : writePattern(now)), true)}>{forms.map((f) => <option key={f.value} value={f.value}>{f.label}</option>)}</select>
      {now.form === 'own' ? <div className="stack-sm"><Own path={path} value={now.texts[0] ?? ''} known={bare ? `re:${value}` : value} label={label} start={kept?.of === value && kept.fresh} onChange={(text) => store({ form: 'own', texts: [text] }, kept?.fresh)} />{source !== '' && <details><summary {...hint(t('testHint.sample'), t('testEdit.tryPattern'))}>{t('testEdit.tryPattern')}</summary><Sample pattern={bare ? `re:${value}` : value} /></details>}</div>
        : <Texts path={path} texts={now.texts} label={label} about={about} onChange={(texts) => store({ ...now, texts })} />}
    </div>
  );
}

/** Keywords, one below the other. `bare` ones are patterns that are stored without a mark. */
export function KeywordRows({ path, rows, onChange, label, about, add, required, help, bare = false }: { path: string; rows: readonly TextRow[]; onChange: (rows: TextRow[]) => void; label: string; about: string; add: string; required?: boolean; help?: string; bare?: boolean }) {
  const { t } = useText();
  return (
    <div className="field" role="group" aria-label={label}>
      <span className="field-title" {...hint(about, label)}>{label}{required && <span className="required" data-hint={t('form.required')} aria-hidden="true"> *</span>}</span>
      {help && <p className="field-help">{help}</p>}
      {rows.map((r, i) => {
        const name = t('testEdit.entry', { name: label, number: i + 1 });
        return (
          <div key={r.key}>
            <div className="entry keyword-row">
              <Keyword path={`${path}[${i}]`} value={r.text} label={name} about={about} bare={bare} onChange={(text) => onChange(replaced(rows, r.key, { text }))} />
              <IconButton icon="trash" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={() => onChange(without(rows, r.key))} />
            </div>
            <ProblemText path={`${path}[${i}]`} />
          </div>
        );
      })}
      <AddButton label={add} about={t('testHint.addEntry')} path={path} onClick={() => onChange([...rows, row()])} />
      <ProblemText path={path} />
    </div>
  );
}
