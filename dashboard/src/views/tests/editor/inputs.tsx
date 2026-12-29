import { useCallback, useEffect, useId, useRef, useState, type ReactNode, type RefObject } from 'react';
import { createPortal } from 'react-dom';
import Icon, { type IconName } from '../../../components/Icon.tsx';
import { useMenu } from '../../../hooks/useMenu.ts';
import { formatNumber } from '../../../i18n/formatters.ts';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { row, type TextRow } from '../../../testcases/draft.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { markOf } from '../../../testcases/values.ts';
import { hasCode } from '../../../testcases/textBlocks.ts';
import { useFields } from './EditorContext.ts';

/** The problem of a place, below its field. */
export function ProblemText({ path, id }: { path: string; id?: string }) {
  const { problem } = useFields();
  const found = problem(path);
  return found === null ? null : <p id={id} className={found.warning ? 'field-error field-warning' : 'field-error'}><Icon name={found.warning ? 'info' : 'alert'} size={12} /><span dir="auto">{found.text}</span></p>;
}

/** Offers the changing values. The chosen one goes to where the person typed last inside the box. */
function InsertValue({ box }: { box: RefObject<HTMLDivElement | null> }) {
  const { t } = useText();
  const { values, addValue } = useFields();
  const names = (values ?? []).filter((n) => n !== '');
  const { open, trigger, menu, style, toggle, close, onKeyDown } = useMenu(230, names.length + 1);
  const insert = (name: string) => {
    close(false);
    const fields = [...(box.current?.querySelectorAll('textarea') ?? [])], target = fields.find((f) => 'last' in f.dataset) ?? fields.at(-1);
    if (!target) return;
    target.focus();
    target.setRangeText(markOf(name), target.selectionStart, target.selectionEnd, 'end');
    // React hears of the change through the event.
    target.dispatchEvent(new Event('input', { bubbles: true }));
  };
  const title = t('testEdit.insertValue');
  return (
    <>
      <button ref={trigger} type="button" className="btn btn-ghost btn-small insert-value" aria-haspopup="menu" aria-expanded={open} {...hint(t('testHint.insertValue'), title)} onClick={toggle}><Icon name="plus" size={12} />{title}</button>
      {open && createPortal(
        <div ref={menu} className="menu" role="menu" tabIndex={-1} aria-label={title} style={style} onKeyDown={onKeyDown}>
          {names.map((n) => <button key={n} type="button" role="menuitem" className="menu-item" {...hint(t('testHint.insertThis'), n)} onClick={() => insert(n)}><span className="value-chip">{n}</span></button>)}
          <button type="button" role="menuitem" className="menu-item" {...hint(t('testHint.insertNew'), t('testEdit.newValue'))} onClick={() => insert(addValue())}><Icon name="plus" size={14} /><span>{t('testEdit.newValue')}</span></button>
        </div>,
        document.body,
      )}
    </>
  );
}

const PIECES = /(\{\{\s*[A-Za-z0-9_]+\s*\}\})/;

/** One press deletes a value as a whole, as it looks like one thing. */
function takeWhole(field: HTMLTextAreaElement, back: boolean): void {
  const { selectionStart: at, selectionEnd: end, value } = field;
  if (at !== end) return;
  const found = back ? /\{\{\s*[A-Za-z0-9_]+\s*\}\}$/.exec(value.slice(0, at)) : /^\{\{\s*[A-Za-z0-9_]+\s*\}\}/.exec(value.slice(at));
  if (found) field.setSelectionRange(back ? at - found[0].length : at, back ? at : at + found[0].length);
}

interface TextProps { path: string; value: string; onChange: (text: string) => void; label: string; about: string; long?: boolean; /** A long text that starts as one line. */ compact?: boolean; code?: boolean; placeholder?: string; required?: boolean; length?: number }

/** From this many characters on, drawing the whole text at every letter would take too long. */
export const HUGE = 60_000;
const ENDS = 1200, PAUSE = 400;

/** A very long text, such as a document of many pages. It shows both ends, and all of it only while somebody changes it. */
function HugeText({ path, value, onChange, label, about, code = false, length = LIMITS.text, id }: TextProps & { id?: string }) {
  const { t } = useText();
  const { touch, placed, problem } = useFields();
  const [open, setOpen] = useState(false);
  const timer = useRef(0), waiting = useRef<string | null>(null), send = useRef(onChange), bad = problem(path);
  useEffect(() => { send.current = onChange; });
  const commit = useCallback(() => { window.clearTimeout(timer.current); if (waiting.current !== null) { const text = waiting.current; waiting.current = null; send.current(text); } }, []);
  // What was typed last must not get lost when the field goes away.
  useEffect(() => commit, [commit]);
  const size = t('testEdit.hugeSize', { count: value.length, value: formatNumber(value.length) });
  return (
    <div className="huge-text">
      <div className="row spread">
        <span className="muted small">{size}</span>
        <button type="button" className="btn btn-small" data-path={open ? undefined : placed(path)} aria-expanded={open} aria-label={`${t(open ? 'testEdit.hugeClose' : 'testEdit.hugeOpen')}: ${label}`} {...hint(t(open ? 'testHint.hugeClose' : 'testHint.hugeOpen'), t(open ? 'testEdit.hugeClose' : 'testEdit.hugeOpen'))} onClick={() => { commit(); setOpen((v) => !v); }}>{t(open ? 'testEdit.hugeClose' : 'testEdit.hugeOpen')}</button>
      </div>
      {open ? (
        <textarea
          id={id} data-path={placed(path)} className={code ? 'mono' : undefined} dir={code ? 'ltr' : 'auto'} rows={18} spellCheck={false} defaultValue={value} maxLength={length} aria-label={id ? undefined : label} aria-invalid={(bad !== null && !bad.warning) || undefined} {...hint(about, label)}
          onChange={(e) => { waiting.current = e.target.value; window.clearTimeout(timer.current); timer.current = window.setTimeout(commit, PAUSE); }} onBlur={() => { commit(); touch(path); }}
        />
      ) : (
        <div className="huge-ends" dir={code ? 'ltr' : 'auto'} {...hint(about, label)}><p>{value.slice(0, ENDS)}</p><p className="muted small" dir="auto">{t('testEdit.hugeBetween', { count: value.length - 2 * ENDS, value: formatNumber(value.length - 2 * ENDS) })}</p><p>{value.slice(-ENDS)}</p></div>
      )}
    </div>
  );
}

/** A text that grows with its content. Changing values have a colored ground. */
export function BareText(props: TextProps & { id?: string }) {
  return props.value.length > HUGE ? <HugeText {...props} /> : <GrowingText {...props} />;
}
function GrowingText({ path, value, onChange, label, about, long = false, compact = false, code = false, placeholder, required, length = LIMITS.text, id }: TextProps & { id?: string }) {
  const { values, problem, touch, placed } = useFields();
  const known = new Set(values);
  const own = useId(), field = id ?? own, found = problem(path), bad = found !== null && !found.warning;
  return (
    <div className={`value-text${long && !compact ? ' value-long' : ''}${code || (long && !compact && hasCode(value)) ? ' value-code' : ''}`}>
      <div className="value-mirror" aria-hidden="true" dir={code ? 'ltr' : 'auto'}>{(values ? value.split(PIECES) : [value]).map((p, i) => (i % 2 === 1 ? <mark key={i} className={known.has(p.slice(2, -2).trim()) ? undefined : 'value-unknown'}><i>{'{{'}</i>{p.slice(2, -2)}<i>{'}}'}</i></mark> : p))}{'\n'}</div>
      <textarea
        id={field} data-path={placed(path)} dir={code ? 'ltr' : 'auto'} rows={1} spellCheck={!code} value={value} placeholder={placeholder} maxLength={length} aria-label={id ? undefined : label} aria-invalid={bad || undefined} aria-describedby={found ? `${field}-error` : undefined} aria-required={required || undefined} {...hint(about, label)}
        onFocus={(e) => { for (const other of e.target.closest('.field')?.querySelectorAll('textarea') ?? []) delete other.dataset.last; e.target.dataset.last = ''; }}
        onBlur={() => touch(path)} onKeyDown={(e) => { if (!long && e.key === 'Enter') e.preventDefault(); else if (values && (e.key === 'Backspace' || e.key === 'Delete')) takeWhole(e.currentTarget, e.key === 'Backspace'); }}
        onChange={(e) => onChange(long ? e.target.value : e.target.value.replace(/\r?\n/g, ' '))}
      />
    </div>
  );
}

/** A labelled text field. `values` offers the changing values of the test. */
export function TextField({ values = true, help, ...props }: TextProps & { values?: boolean; help?: string }) {
  const { t } = useText();
  const offered = useFields().values !== null && values;
  const id = useId(), box = useRef<HTMLDivElement>(null);
  return (
    <div className="field" ref={box}>
      <div className="field-top"><label htmlFor={id} {...hint(props.about, props.label)}>{props.label}{props.required && <span className="required" data-hint={t('form.required')} aria-hidden="true"> *</span>}</label>{offered && <InsertValue box={box} />}</div>
      <BareText {...props} id={id} />
      {help && <p className="field-help">{help}</p>}
      <ProblemText path={props.path} id={`${id}-error`} />
    </div>
  );
}

/** A name, a word or another short text without changing values. */
export function PlainField({ path, value, onChange, label, about, help, required, length = LIMITS.name, code = false, prefix, suggestions, readOnly }: { path: string; value: string; onChange: (text: string) => void; label: string; about: string; help?: string; required?: boolean; length?: number; code?: boolean; prefix?: string; suggestions?: readonly string[]; readOnly?: boolean }) {
  const { t } = useText();
  const { problem, touch, placed } = useFields();
  const id = useId(), found = problem(path), bad = found !== null && !found.warning;
  const input = <input id={id} data-path={placed(path)} type="text" dir={code ? 'ltr' : 'auto'} autoComplete="off" spellCheck={!code} maxLength={length} readOnly={readOnly} value={value} list={suggestions ? `${id}-list` : undefined} aria-invalid={bad || undefined} aria-describedby={found ? `${id}-error` : undefined} aria-required={required || undefined} {...hint(about, label)} onBlur={() => touch(path)} onChange={(e) => onChange(e.target.value)} />;
  return (
    <div className="field">
      <label htmlFor={id} {...hint(about, label)}>{label}{required && !readOnly && <span className="required" data-hint={t('form.required')} aria-hidden="true"> *</span>}</label>
      {prefix ? <div className="with-prefix ltr"><span className="prefix mono" {...hint(t('testHint.prefix'), prefix)}>{prefix}</span>{input}</div> : input}
      {suggestions && <datalist id={`${id}-list`}>{suggestions.map((s) => <option key={s} value={s} />)}</datalist>}
      {help && <p className="field-help">{help}</p>}
      <ProblemText path={path} id={`${id}-error`} />
    </div>
  );
}

/** A number with its unit after the name. */
export function NumberField({ path, value, onChange, label, unit, about, required, placeholder }: { path: string; value: string; onChange: (text: string) => void; label: string; unit?: string; about: string; required?: boolean; placeholder?: string }) {
  const { t } = useText();
  const { problem, touch, placed } = useFields();
  const id = useId(), found = problem(path), bad = found !== null && !found.warning, named = unit ? `${label} (${unit})` : label;
  return (
    <div className="field">
      <label htmlFor={id} {...hint(about, named)}>{named}{required && <span className="required" data-hint={t('form.required')} aria-hidden="true"> *</span>}</label>
      <input id={id} data-path={placed(path)} type="text" inputMode="decimal" dir="ltr" autoComplete="off" className="number-input" maxLength={24} placeholder={placeholder} value={value} aria-invalid={bad || undefined} aria-describedby={found ? `${id}-error` : undefined} aria-required={required || undefined} {...hint(about, named)} onBlur={() => touch(path)} onChange={(e) => onChange(e.target.value)} />
      <ProblemText path={path} id={`${id}-error`} />
    </div>
  );
}

export interface Choice { value: string; label: string; group?: string }

/** One of several values. A stored value that is not offered stays and is shown. */
export function SelectField({ path, value, onChange, label, about, choices, required, empty, help }: { path: string; value: string; onChange: (value: string) => void; label: string; about: string; choices: readonly Choice[]; required?: boolean; /** Name of the empty choice. */ empty?: string; help?: ReactNode }) {
  const { t } = useText();
  const { problem, touch, placed } = useFields();
  const id = useId(), found = problem(path), bad = found !== null && !found.warning, groups = [...new Set(choices.map((c) => c.group ?? ''))];
  const option = (c: Choice) => <option key={c.value} value={c.value}>{c.label}</option>;
  return (
    <div className="field">
      <label htmlFor={id} {...hint(about, label)}>{label}{required && <span className="required" data-hint={t('form.required')} aria-hidden="true"> *</span>}</label>
      <select id={id} data-path={placed(path)} value={value} aria-invalid={bad || undefined} aria-describedby={found ? `${id}-error` : undefined} aria-required={required || undefined} {...hint(about, label)} onBlur={() => touch(path)} onChange={(e) => onChange(e.target.value)}>
        {(!required || value === '') && <option value="">{empty ?? t('form.choose')}</option>}
        {value !== '' && !choices.some((c) => c.value === value) && <option value={value}>{value}</option>}
        {groups.map((g) => (g === '' ? choices.filter((c) => !c.group).map(option) : <optgroup key={g} label={g}>{choices.filter((c) => c.group === g).map(option)}</optgroup>))}
      </select>
      {help && <p className="field-help">{help}</p>}
      <ProblemText path={path} id={`${id}-error`} />
    </div>
  );
}

export function CheckField({ checked, onChange, label, about, help, path }: { checked: boolean; onChange: (on: boolean) => void; label: string; about: string; help?: string; path?: string }) {
  const { placed } = useFields();
  return (
    <div className="field">
      <label className="check" {...hint(about, label)}><input type="checkbox" data-path={path === undefined ? undefined : placed(path)} checked={checked} onChange={(e) => onChange(e.target.checked)} /><span>{label}</span></label>
      {help && <p className="field-help">{help}</p>}
      {path && <ProblemText path={path} />}
    </div>
  );
}

export function IconButton({ icon, label, about, onClick, disabled, danger }: { icon: IconName; label: string; about: string; onClick: () => void; disabled?: boolean; danger?: boolean }) {
  return <button type="button" className={danger ? 'icon-btn icon-danger' : 'icon-btn'} aria-label={label} disabled={disabled} {...hint(about, label)} onClick={onClick}><Icon name={icon} /></button>;
}

/** Moves an entry up or down. The entries keep their keys, so the focus stays on the button. */
export function MoveButtons({ index, count, name, onMove }: { index: number; count: number; name: string; onMove: (to: number) => void }) {
  const { t } = useText();
  if (count < 2) return null;
  return <><IconButton icon="up" label={t('testEdit.up', { name })} about={t('testHint.up')} disabled={index === 0} onClick={() => onMove(index - 1)} /><IconButton icon="down" label={t('testEdit.down', { name })} about={t('testHint.down')} disabled={index === count - 1} onClick={() => onMove(index + 1)} /></>;
}
export function moved<T>(list: readonly T[], from: number, to: number): T[] {
  const next = [...list], [entry] = next.splice(from, 1);
  if (entry !== undefined) next.splice(to, 0, entry);
  return next;
}
export function replaced<T extends { key: string }>(list: readonly T[], key: string, more: Partial<T>): T[] {
  return list.map((x) => (x.key === key ? { ...x, ...more } : x));
}
export const without = <T extends { key: string }>(list: readonly T[], key: string): T[] => list.filter((x) => x.key !== key);

export function AddButton({ label, about, onClick, path }: { label: string; about: string; onClick: () => void; path?: string }) {
  const { placed } = useFields();
  return <div><button type="button" className="btn btn-small" data-path={path === undefined ? undefined : placed(path)} {...hint(about, label)} onClick={onClick}><Icon name="plus" size={13} />{label}</button></div>;
}

/** A list of texts, one row for each. */
export function TextRows({ path, rows, onChange, label, about, add, long, code, values = true, ordered = false, help, required, length = LIMITS.line, none }: { path: string; rows: readonly TextRow[]; onChange: (rows: TextRow[]) => void; label: string; about: string; add: string; long?: boolean; code?: boolean; values?: boolean; ordered?: boolean; help?: string; required?: boolean; length?: number; /** Shown while the list is empty. */ none?: string }) {
  const { t } = useText();
  const offered = useFields().values !== null && values;
  const box = useRef<HTMLDivElement>(null), id = useId();
  return (
    <div className="field" ref={box} role="group" aria-labelledby={id}>
      <div className="field-top"><span id={id} className="field-title" {...hint(about, label)}>{label}{required && <span className="required" data-hint={t('form.required')} aria-hidden="true"> *</span>}</span>{offered && rows.length > 0 && <InsertValue box={box} />}</div>
      {help && <p className="field-help">{help}</p>}
      {rows.length === 0 && none && <p className="muted small">{none}</p>}
      {rows.map((r, i) => {
        const name = t('testEdit.entry', { name: label, number: i + 1 });
        return (
          <div key={r.key}>
            <div className="entry">
              <BareText path={`${path}[${i}]`} value={r.text} label={name} about={about} long={long} code={code} length={length} onChange={(text) => onChange(replaced(rows, r.key, { text }))} />
              {ordered && <MoveButtons index={i} count={rows.length} name={name} onMove={(to) => onChange(moved(rows, i, to))} />}
              <IconButton icon="close" danger label={t('testEdit.removeNamed', { name })} about={t('testHint.removeEntry')} onClick={() => onChange(without(rows, r.key))} />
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
