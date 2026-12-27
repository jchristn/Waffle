import { useId, useState } from 'react';
import { RUN_SETTINGS, type RunSettingInfo, type ScopeName, type StepName } from '../config/runSettings.ts';
import type { ResolvedSetting } from '../api/types.ts';
import { fromWire, toWire, validateField, type FieldRules } from '../utils/validate.ts';
import { formatNumber, formatPercent, formatSetting, percentLabel } from '../i18n/formatters.ts';
import { hint } from '../i18n/hints.ts';
import i18next from '../i18n/index.ts';
import { labelFor, useText } from '../i18n/useText.ts';
import { readPath, writePath } from './Form.tsx';
import UnlistedOption from './UnlistedOption.tsx';
import Icon from './Icon.tsx';

export type SettingValues = Record<string, unknown>;

export function settingRules(s: RunSettingInfo): FieldRules {
  const limits = { min: s.min, max: s.max };
  if (s.percent) return { type: 'percent', ...limits };
  if (s.type === 'integer' || s.type === 'number') return { type: 'number', integer: s.type === 'integer', odd: s.name === 'votes', ...limits };
  if (s.type === 'integerList') return { type: 'numberList', integer: true, ...limits };
  if (s.type === 'boolean') return { type: 'select', options: ['true', 'false'] };
  return s.choices ? { type: 'select', options: s.choices } : { type: 'text', maxLength: 256 };
}

/** A value of a setting as people read it: a ratio in percent, and any other number with its unit when one is given. */
export function settingText(info: RunSettingInfo | undefined, value: string, unit?: string | null): string {
  if (info?.percent && Number.isFinite(Number(value))) return formatPercent(Number(value), 3);
  return unit ? formatSetting(value, unit) : value;
}

/** The settings that can be given at a place in a profile. A null step means the run-level defaults. */
export function settingsAt(step: StepName | null, scope: ScopeName): RunSettingInfo[] {
  return RUN_SETTINGS.filter((s) => (step === null || s.steps.includes(step)) && s.scopes.includes(scope));
}

/** A quoted number or an object in a hand-written document looks fine as text, but the server refuses it. */
function hasType(value: unknown, type: RunSettingInfo['type']): boolean {
  if (type === 'integerList') return Array.isArray(value) && value.length > 0 && value.every((v) => typeof v === 'number');
  if (type === 'text') return typeof value === 'string';
  return typeof value === (type === 'boolean' ? 'boolean' : 'number');
}

/** Check every value, as text problems by setting name. Values from a hand-written document can be anything. */
export function settingProblems(values: SettingValues, settings: readonly RunSettingInfo[]): Record<string, string> {
  const found: Record<string, string> = {};
  for (const s of settings) {
    const value = readPath(values, s.name);
    if (value === undefined || value === null) continue;
    if (!hasType(value, s.type)) { found[s.name] = i18next.t(s.type === 'text' || s.type === 'boolean' ? 'validation.option' : 'validation.number'); continue; }
    const problem = validateField(s.type === 'boolean' ? String(value) : fromWire(value, settingRules(s)), settingRules(s));
    if (problem) found[s.name] = problem;
  }
  return found;
}

/** A copy with one setting changed. Undefined removes it, so the inherited value applies again. */
export function withSetting(values: SettingValues, name: string, value: unknown): SettingValues {
  const next = structuredClone(values);
  writePath(next, name, value);
  if (value === undefined) {
    const parts = name.split('.');
    const parent = parts.length > 1 ? (next[parts[0]!] as Record<string, unknown>) : next;
    delete parent[parts.at(-1)!];
    if (parts.length > 1 && Object.keys(parent).length === 0) delete next[parts[0]!];
  }
  return next;
}

/**
 * Settings by group. Each shows its own value, or the value it inherits and where that comes from. `onProblem` tells
 * the page whether what is typed can be saved.
 */
export default function SettingsEditor({ settings, values, onChange, onProblem, resolved, readOnly = false, only }: {
  settings: readonly RunSettingInfo[]; values: SettingValues; onChange: (values: SettingValues) => void; onProblem?: (name: string, problem: string | null) => void;
  resolved?: readonly ResolvedSetting[]; readOnly?: boolean; only?: 'set';
}) {
  const { t, label } = useText();
  const groups = [...new Set(settings.map((s) => s.group))];
  return (
    <div className="stack">
      {groups.map((g) => {
        const shown = settings.filter((s) => s.group === g && (only !== 'set' || readPath(values, s.name) !== undefined));
        if (shown.length === 0) return null;
        return (
          <fieldset key={g}>
            <legend data-hint={t(`settingGroupHelp.${g}`)}>{label('settingGroup', g)}</legend>
            <div className="form-grid">
              {shown.map((s) => <SettingInput key={s.name} info={s} value={readPath(values, s.name)} readOnly={readOnly} resolved={resolved?.find((r) => r.name === s.name)} onProblem={onProblem} onChange={(v) => onChange(withSetting(values, s.name, v))} clearText={t('setting.clear', { name: label('settingName', s.name) })} />)}
            </div>
          </fieldset>
        );
      })}
    </div>
  );
}

function SettingInput({ info, value, resolved, readOnly, onChange, onProblem, clearText }: { info: RunSettingInfo; value: unknown; resolved?: ResolvedSetting; readOnly: boolean; onChange: (value: unknown) => void; onProblem?: (name: string, problem: string | null) => void; clearText: string }) {
  const { t, label } = useText();
  const id = useId();
  const rules = settingRules(info);
  const stored = value === undefined || value === null ? '' : info.type === 'boolean' ? String(value) : String(fromWire(value, rules));
  const [draft, setDraft] = useState<string | null>(null);
  const text = draft ?? stored;
  const problem = validateField(text, rules);
  const edit = (next: string) => {
    const issue = validateField(next, rules);
    onProblem?.(info.name, issue);
    if (issue) { setDraft(next); return; }
    // The typed text stays while it has focus, so "0.50" is not rewritten under the cursor.
    setDraft(next);
    onChange(next.trim() === '' ? undefined : info.type === 'boolean' ? next === 'true' : toWire(next, rules));
  };
  const choice = (v: string) => (info.type === 'boolean' ? t(v === 'true' ? 'common.yes' : 'common.no') : label('choice', v));
  const inherited = resolved ? resolved.value : (info.initial ?? null);
  const inheritedText = inherited === null || inherited === '' ? t('setting.unset') : rules.type === 'select' ? choice(inherited) : settingText(info, inherited);
  const range = info.min !== undefined && info.max !== undefined && info.max < 1e12 ? t('setting.range', info.percent ? { min: formatPercent(info.min), max: formatPercent(info.max) } : { min: formatNumber(info.min), max: formatNumber(info.max) }) : '';
  const name = info.percent ? percentLabel(label('settingName', info.name)) : label('settingName', info.name);
  const about = hint([label('settingHelp', info.name), range, info.affectsResults ? '' : t('setting.noEffect')].filter((x) => x !== '').join('\n'), name);
  return (
    <div className={stored !== '' ? 'field setting-set' : 'field'}>
      <label htmlFor={id} {...about}>{name}{info.unit && <span className="muted small"> ({label('settingUnit', info.unit)})</span>}</label>
      <div className="with-button">
        {rules.type === 'select' ? (
          <select {...about} id={id} name={info.name} value={text} disabled={readOnly} aria-describedby={`${id}-h`} onChange={(e) => edit(e.target.value)}>
            <option value="">{t('setting.inherit', { value: inheritedText })}</option>
            <UnlistedOption value={text} listed={rules.options ?? []} />
            {rules.options?.map((o) => <option key={o} value={o}>{choice(o)}</option>)}
          </select>
        ) : (
          <input {...about} id={id} name={info.name} type="text" dir="ltr" inputMode={rules.type === 'number' || rules.type === 'percent' ? 'decimal' : undefined} readOnly={readOnly} value={text} placeholder={inheritedText} aria-invalid={problem ? true : undefined} aria-describedby={`${id}-h`} onChange={(e) => edit(e.target.value)} onBlur={() => { if (!problem) setDraft(null); }} />
        )}
        {!readOnly && text !== '' && <button type="button" className="icon-btn" aria-label={clearText} {...hint(t('hint.settingClear'), clearText)} onClick={() => { edit(''); setDraft(null); }}><Icon name="close" size={13} /></button>}
      </div>
      <p id={`${id}-h`} className="field-help">{label('settingHelp', info.name)} {range}{!info.affectsResults && <> {t('setting.noEffect')}</>}</p>
      {resolved && <p className="field-help"><b>{t('setting.effective')}</b> <span dir="auto">{resolved.value === null ? t('setting.unset') : rules.type === 'select' ? choice(resolved.value) : settingText(info, resolved.value, info.unit)}</span> <span className="tag" data-hint={t('hint.settingOrigin')}>{originText(resolved)}</span></p>}
      {problem && <p className="field-error" role="alert"><Icon name="alert" size={12} />{problem}</p>}
    </div>
  );
}

/** Where a value came from, in the reader's language, with the name of the dimension, template or other place it was set for. */
export function originText(setting: Pick<ResolvedSetting, 'origin' | 'originName'>): string {
  const place = labelFor('origin', setting.origin);
  if (!setting.originName) return place;
  return i18next.t('origin.named', { place, name: setting.origin === 'dimension' ? labelFor('dimension', setting.originName) : setting.originName });
}
