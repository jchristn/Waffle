import { useCallback, useId, useMemo, useState, type ReactNode } from 'react';
import Icon from './Icon.tsx';
import { Notice } from './States.tsx';
import type { ApiError } from '../api/errors.ts';
import { errorText, fieldErrorText } from '../utils/errorText.ts';
import { fromWire, toWire, validateField, type FieldRules, type FieldValue } from '../utils/validate.ts';
import { formatNumber, formatPercent, percentLabel } from '../i18n/formatters.ts';
import { looksPadded } from '../utils/headers.ts';
import HeaderSecrets from './HeaderSecrets.tsx';
import UnlistedOption from './UnlistedOption.tsx';
import { fieldHelp, hint } from '../i18n/hints.ts';
import i18next from '../i18n/index.ts';
import { useText } from '../i18n/useText.ts';

export interface Option {
  value: string;
  label: string;
  disabled?: boolean;
  /** Tenant of the record behind the choice. A form that asks for a tenant offers only the records of that one. */
  tenantId?: string | null;
}

export interface FieldSpec extends Omit<FieldRules, 'options'> {
  /** Property name in the request, with dots for nested objects. */
  name: string;
  label: string;
  help?: string;
  /** Explanation on the name and the input. Without it, `help` or the explanation of the field with this name is shown. */
  hint?: string;
  /** What the number counts, shown after the name: tokens, requests. */
  unit?: string;
  placeholder?: string;
  choices?: readonly Option[];
  /** Offered while typing. Other values are still accepted. */
  suggestions?: readonly string[];
  initial?: FieldValue;
  visible?: (values: FormValues) => boolean;
  autoComplete?: string;
  rows?: number;
  readOnly?: boolean;
  /** Required only with these other values. */
  requiredWhen?: (values: FormValues) => boolean;
  /** A problem that does not stop anybody from saving, such as a key where everybody can read it. */
  warning?: (values: FormValues) => string | null;
  /** Values for other fields after a person changed this one. Only empty fields take them. */
  fills?: (value: FieldValue, values: FormValues) => FormValues;
  /** Something around the input of a text field, such as a button that offers values. */
  around?: (input: ReactNode, inputId: string, form: FormState) => ReactNode;
  /** Give the field a whole row, or not. Without it, its type decides. */
  wide?: boolean;
  /** Title of the part of the form that the field belongs to. Fields without one come first. */
  section?: string;
  /** Keep the section closed until somebody opens it. */
  folded?: boolean;
  /** The server leaves out white space around the value, as for a pasted key. The field says so. Never for a password. */
  trimmed?: boolean;
}

export type FormValues = Record<string, FieldValue>;

export interface FormState {
  values: FormValues;
  errors: Record<string, string>;
  /** Problems to show: only fields the person has left, or all after a submit. */
  shown: Record<string, string>;
  set: (name: string, value: FieldValue) => void;
  touch: (name: string) => void;
  /** Validate everything. Returns the wire values, or null and shows every problem. */
  submit: () => Record<string, unknown> | null;
  serverError: ApiError | null;
  setServerError: (error: ApiError | null) => void;
  reset: (source?: Record<string, unknown>) => void;
  dirty: boolean;
  /** Names of the fields on screen, to tell whether a problem of the server can be shown at one. */
  places: ReadonlySet<string>;
}

/** The choices of a field. In a form with a tenant, records of other tenants are left out. */
export function choicesOf(spec: FieldSpec, values: FormValues): readonly Option[] | undefined {
  if (!('tenantId' in values)) return spec.choices;
  return spec.choices?.filter((c) => c.tenantId === undefined || c.tenantId === null || c.tenantId === values.tenantId);
}

/** Whether a field still has no value of its own. */
export function isEmptyField(spec: FieldSpec, values: FormValues): boolean {
  const value = values[spec.name] ?? '';
  return value === '' || value === (spec.initial ?? '');
}

const isRequired = (spec: FieldSpec, values: FormValues): boolean => spec.required === true || spec.requiredWhen?.(values) === true;

function rulesOf(spec: FieldSpec, values: FormValues = {}): FieldRules {
  return { ...spec, required: isRequired(spec, values), options: choicesOf(spec, values)?.map((c) => c.value) };
}

export function readPath(source: Record<string, unknown> | undefined, path: string): unknown {
  return path.split('.').reduce<unknown>((node, part) => (node !== null && typeof node === 'object' ? (node as Record<string, unknown>)[part] : undefined), source);
}

export function writePath(target: Record<string, unknown>, path: string, value: unknown): void {
  const parts = path.split('.');
  let node = target;
  for (const part of parts.slice(0, -1)) {
    if (node[part] === null || typeof node[part] !== 'object') node[part] = {};
    node = node[part] as Record<string, unknown>;
  }
  node[parts.at(-1)!] = value;
}

function initialValues(specs: readonly FieldSpec[], source?: Record<string, unknown>): FormValues {
  return Object.fromEntries(specs.map((s) => {
    const stored = readPath(source, s.name);
    return [s.name, stored === undefined && s.initial !== undefined ? s.initial : fromWire(stored, rulesOf(s))];
  }));
}

/** Form state for a list of field specs. Every value is checked before anything is sent. */
export function useForm(specs: readonly FieldSpec[], source?: Record<string, unknown>): FormState {
  const [start, setStart] = useState<FormValues>(() => initialValues(specs, source));
  const [values, setValues] = useState<FormValues>(start);
  const [touched, setTouched] = useState<ReadonlySet<string>>(new Set());
  const [all, setAll] = useState(false);
  const [serverError, setServerError] = useState<ApiError | null>(null);

  const errors = useMemo(() => {
    const found: Record<string, string> = {};
    for (const s of specs) {
      if (s.readOnly || (s.visible && !s.visible(values))) continue;
      const problem = validateField(values[s.name] ?? s.initial ?? '', rulesOf(s, values));
      if (problem) found[s.name] = problem;
    }
    return found;
  }, [specs, values]);

  const shown = useMemo(() => {
    const result: Record<string, string> = {};
    for (const f of serverError?.fields ?? []) {
      // The server names the exact place, such as `settings.trials`. Without an input of its own, the one around it shows the problem.
      const place = specs.some((s) => s.name === f.field) ? f.field : (specs.find((s) => f.field.startsWith(`${s.name}.`) || f.field.startsWith(`${s.name}[`))?.name ?? f.field);
      result[place] ??= fieldErrorText(f);
    }
    for (const [name, problem] of Object.entries(errors)) if (all || touched.has(name)) result[name] = problem;
    return result;
  }, [errors, all, touched, serverError, specs]);

  const set = useCallback((name: string, value: FieldValue) => {
    setValues((old) => {
      const next = { ...old, [name]: value };
      // Another tenant has other records, so choices that belong to the old one are taken back.
      if (name === 'tenantId') for (const s of specs) if (s.type === 'select' && s.choices && next[s.name] && !choicesOf(s, next)?.some((c) => c.value === next[s.name])) next[s.name] = '';
      for (const [other, filled] of Object.entries(specs.find((s) => s.name === name)?.fills?.(value, next) ?? {})) if (next[other] === '') next[other] = filled;
      return next;
    });
    setServerError(null);
  }, [specs]);
  const touch = useCallback((name: string) => setTouched((old) => (old.has(name) ? old : new Set(old).add(name))), []);
  const submit = useCallback(() => {
    setAll(true);
    if (Object.keys(errors).length > 0) return null;
    const result: Record<string, unknown> = {};
    for (const s of specs) {
      if (s.readOnly || (s.visible && !s.visible(values))) continue;
      writePath(result, s.name, toWire(values[s.name] ?? s.initial ?? '', rulesOf(s)));
    }
    return result;
  }, [errors, specs, values]);
  const reset = useCallback((next?: Record<string, unknown>) => {
    const fresh = initialValues(specs, next);
    setStart(fresh);
    setValues(fresh);
    setTouched(new Set());
    setAll(false);
    setServerError(null);
  }, [specs]);
  const dirty = useMemo(() => Object.keys(values).some((k) => values[k] !== start[k]), [values, start]);
  const places = useMemo(() => new Set(specs.filter((s) => !s.visible || s.visible(values)).map((s) => s.name)), [specs, values]);
  return { places, values, errors, shown, set, touch, submit, serverError, setServerError, reset, dirty };
}

/** The numbers that a field takes, such as "From 1 to 100." */
function limitsText(spec: FieldSpec): string {
  if (spec.type !== 'number' && spec.type !== 'percent') return '';
  const say = (n: number) => (spec.type === 'percent' ? formatPercent(n) : formatNumber(n));
  if (spec.min !== undefined && spec.max !== undefined) return i18next.t('hint.fromTo', { min: say(spec.min), max: say(spec.max) });
  return spec.min !== undefined ? i18next.t('hint.from', { min: say(spec.min) }) : spec.max !== undefined ? i18next.t('hint.upTo', { max: say(spec.max) }) : '';
}

/** One labelled control with help and its problem below it. */
export function Field({ spec, form, extra }: { spec: FieldSpec; form: FormState; extra?: ReactNode }) {
  const { t } = useText();
  const id = useId();
  const [reveal, setReveal] = useState(false);
  // An input of one line drops pasted line ends by itself, so they are noticed while pasting.
  const [padded, setPadded] = useState(false);
  if (spec.visible && !spec.visible(form.values)) return null;
  const value = form.values[spec.name] ?? spec.initial ?? '';
  const problem = form.shown[spec.name];
  const describedBy = [spec.help && `${id}-help`, problem && `${id}-error`].filter(Boolean).join(' ') || undefined;
  const named = spec.type === 'percent' ? percentLabel(spec.label) : spec.unit ? `${spec.label} (${spec.unit})` : spec.label;
  const about = hint([spec.hint ?? spec.help ?? fieldHelp(spec.name), limitsText(spec)].filter((x) => x).join('\n'), named);
  const common = {
    ...about,
    id, name: spec.name, 'aria-invalid': problem ? true : undefined, 'aria-describedby': describedBy, 'aria-required': isRequired(spec, form.values) || undefined,
    readOnly: spec.readOnly, placeholder: spec.placeholder, onBlur: () => form.touch(spec.name),
  };
  const text = typeof value === 'string' ? value : '';
  const warning = spec.warning?.(form.values) ?? null;

  if (spec.type === 'checkbox') {
    return (
      <div className="field">
        <label className="check" {...about}><input type="checkbox" id={id} name={spec.name} checked={value === true} disabled={spec.readOnly} aria-describedby={describedBy} onChange={(e) => form.set(spec.name, e.target.checked)} /><span>{spec.label}</span></label>
        {spec.help && <p id={`${id}-help`} className="field-help">{spec.help}</p>}
        {extra}
      </div>
    );
  }
  const choices = choicesOf(spec, form.values);
  const required = isRequired(spec, form.values);
  if (spec.type === 'headerSecrets') {
    return (
      <HeaderSecrets id={id} label={spec.label} help={spec.help} problem={problem} value={text} choices={choices ?? []} onChange={(v) => form.set(spec.name, v)} onLeave={() => form.touch(spec.name)}>{extra}</HeaderSecrets>
    );
  }
  let control: ReactNode;
  if (spec.type === 'select') {
    control = (
      <select {...about} id={id} name={spec.name} aria-invalid={common['aria-invalid']} aria-describedby={describedBy} aria-required={required || undefined} value={text} disabled={spec.readOnly} onBlur={common.onBlur} onChange={(e) => form.set(spec.name, e.target.value)}>
        {(!required || text === '') && <option value="">{form.values.tenantId === '' && spec.choices?.some((c) => c.tenantId) ? t('form.tenantFirst') : t('form.choose')}</option>}
        <UnlistedOption value={text} listed={choices?.map((o) => o.value) ?? []} text={t(choices?.length ? 'form.notListed' : 'form.choose')} />
        {choices?.map((o) => <option key={o.value} value={o.value} disabled={o.disabled}>{o.label}</option>)}
      </select>
    );
  } else if (['textarea', 'json', 'list', 'pairs'].includes(spec.type)) {
    control = <textarea {...common} rows={spec.rows ?? (spec.type === 'json' ? 12 : 3)} spellCheck={spec.type === 'textarea'} dir={spec.type === 'textarea' ? 'auto' : 'ltr'} value={text} onChange={(e) => form.set(spec.name, e.target.value)} />;
  } else if (spec.type === 'password') {
    control = (
      <div className="with-button">
        <input {...common} type={reveal ? 'text' : 'password'} dir="ltr" autoComplete={spec.autoComplete ?? 'off'} value={text} onPaste={(e) => { if (spec.trimmed && looksPadded(e.clipboardData.getData('text'))) setPadded(true); }} onChange={(e) => { form.set(spec.name, e.target.value); if (e.target.value === '') setPadded(false); }} />
        <button type="button" className="icon-btn" aria-pressed={reveal} aria-label={reveal ? t('form.hide') : t('form.reveal')} data-hint={t('hint.reveal')} onClick={() => setReveal((v) => !v)}><Icon name="eye" /></button>
      </div>
    );
  } else {
    const technical = spec.type !== 'text' || spec.format === 'url' || spec.format === 'email' || spec.format === 'id';
    control = (
      <>
        <input {...common} type="text" inputMode={spec.type === 'number' || spec.type === 'percent' ? 'decimal' : spec.format === 'email' ? 'email' : undefined} dir={technical ? 'ltr' : 'auto'} autoComplete={spec.autoComplete ?? 'off'} list={spec.suggestions ? `${id}-list` : undefined} value={text} onChange={(e) => form.set(spec.name, e.target.value)} />
        {spec.suggestions && <datalist id={`${id}-list`}>{spec.suggestions.map((s) => <option key={s} value={s} />)}</datalist>}
      </>
    );
  }
  return (
    <div className="field">
      <label htmlFor={id} {...about}>{named}{required ? <span className="required" data-hint={t('form.required')} aria-hidden="true"> *</span> : null}</label>
      {spec.around ? spec.around(control, id, form) : control}
      {spec.help && <p id={`${id}-help`} className="field-help">{spec.help}</p>}
      {spec.warning && <div role="status">{warning && <Notice tone="warning">{warning}</Notice>}</div>}
      {spec.trimmed && <p className="field-help" role="status">{text.trim() !== '' && (padded || looksPadded(text)) ? t('form.trimmed') : ''}</p>}
      {problem && <p id={`${id}-error`} className="field-error"><Icon name="alert" size={12} />{problem}</p>}
      {extra}
    </div>
  );
}

/** Problems at the top of a form: a server error, or how many fields need attention. */
export function FormSummary({ form, attempted }: { form: FormState; attempted: boolean }) {
  const { t } = useText();
  const count = Object.keys(form.errors).length;
  // Problems that stand at their fields need no second text here.
  const fields = form.serverError?.fields ?? [];
  if (fields.length > 0 && Object.keys(form.shown).length > 0 && fields.every((f) => form.places.has(f.field))) return <Notice tone="danger">{t('form.problems', { count: fields.length })}</Notice>;
  if (form.serverError) return <Notice tone="danger">{errorText(form.serverError)}</Notice>;
  if (attempted && count > 0) return <Notice tone="danger">{t('form.problems', { count })}</Notice>;
  return null;
}
