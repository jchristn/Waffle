import type { SettingInfo } from '../api/types.ts';
import { ENGLISH } from '../i18n/resources.ts';
import i18next from '../i18n/index.ts';
import { formatNumber } from '../i18n/formatters.ts';
import { labelFor } from '../i18n/useText.ts';
import { formatQuantity, joinQuantity, splitQuantity, unitsFor, type Quantity } from './quantity.ts';
import { validateField, type FieldRules } from './validate.ts';

/** A text for a setting. `translated` is false when the server sent words that this dashboard has no translation of. */
export interface SettingText { text: string; translated: boolean }

/** What is in the controls of a setting. The unit is empty for a value that has none. */
export type SettingDraft = Quantity;

const NAMES: Readonly<Record<string, string>> = {
  sqlite: 'SQLite',
  postgresql: 'PostgreSQL',
  grpc: 'gRPC',
  http: 'HTTP',
  Public: 'Public leaderboard',
  Unlisted: 'Unlisted link',
  Unknown: 'Auto-detect',
  Local: 'Local machine',
  Cloud: 'Cloud API',
  SelfHosted: 'Self-hosted',
};

/** The translation, but only of the very words that the server sent. A server of another version may mean something else. */
function translate(key: string, sent: string): SettingText {
  const translated = (ENGLISH as Readonly<Record<string, string>>)[key] === sent;
  return { text: translated ? i18next.t(key) : sent, translated };
}
export const settingTitle = (s: SettingInfo): SettingText => translate(`serverSetting.${s.name}`, s.title);
export const settingHelp = (s: SettingInfo): SettingText => translate(`serverSettingHelp.${s.name}`, s.description);

export function serverSettingRules(s: SettingInfo): FieldRules {
  if (s.type === 'boolean') return { type: 'select', options: ['true', 'false'] };
  if (s.allowedValues.length > 0) return { type: 'select', options: s.allowedValues };
  if (s.type === 'integer' || s.type === 'number') return { type: 'number', integer: s.type === 'integer', min: s.minimum ?? undefined, max: s.maximum ?? undefined };
  return { type: s.secret ? 'password' : 'text', maxLength: 4000 };
}

/** A stored value for reading, in the words of the choices and in the units of the field. */
export function settingValueText(s: SettingInfo, value: string | null): string {
  if (value === null || value === '') return i18next.t('setting.unset');
  if (s.type === 'boolean') return i18next.t(value === 'true' ? 'common.yes' : 'common.no');
  if (s.allowedValues.length > 0) return NAMES[value] ?? labelFor(s.name === 'runs.telemetryLevel' ? 'choice' : 'serverSettingValue', value);
  const n = Number(value);
  // A port is a name made of digits, so it has no thousands.
  if (s.type !== 'integer' || !Number.isSafeInteger(n) || /port$/i.test(s.name)) return value;
  return s.unit === null ? formatNumber(n) : formatQuantity(n, s.unit);
}

/** Smallest and largest value for reading, or null when there are none. */
export function settingRange(s: SettingInfo): { min: string; max: string } | null {
  return s.minimum === null || s.maximum === null ? null : { min: settingValueText(s, String(s.minimum)), max: settingValueText(s, String(s.maximum)) };
}

/** Fill the controls from the stored value. An empty field shows the unit of the default. */
export function draftOf(s: SettingInfo): SettingDraft {
  if (s.value) return splitQuantity(s.value, s.unit, s.maximum);
  return { amount: '', unit: splitQuantity(s.defaultValue ?? '', s.unit, s.maximum).unit };
}

/** The text to send, empty for the default, or the translated problem with what was typed. */
export function readDraft(s: SettingInfo, draft: SettingDraft): { value: string; problem: string | null } {
  if (draft.amount.trim() === '') return { value: '', problem: null };
  const rules = serverSettingRules(s);
  if (unitsFor(s.unit).length === 0) return { value: s.secret ? draft.amount : draft.amount.trim(), problem: validateField(draft.amount, rules) };
  const joined = joinQuantity(draft, s.unit);
  if ('problem' in joined) return { value: draft.amount, problem: i18next.t(joined.problem === 'number' ? 'validation.number' : 'validation.wholeUnit') };
  const n = Number(joined.value);
  const range = settingRange(s);
  if (range && (n < s.minimum! || n > s.maximum!)) return { value: joined.value, problem: i18next.t('validation.range', range) };
  return { value: joined.value, problem: null };
}

/** Lower case without accents, so `delai` finds `Délai` and `grosse` finds `Größe`. */
const fold = (text: string) => text.normalize('NFKD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replaceAll('ß', 'ss');

/** Whether every word is in the name, the description, the group or the key of a setting, as shown now. */
export function settingMatches(s: SettingInfo, search: string): boolean {
  const text = fold([settingTitle(s).text, settingHelp(s).text.replaceAll('`', ''), labelFor('serverGroup', s.group), s.name, s.environmentVariable].join(' '));
  return fold(search).split(/\s+/).every((word) => text.includes(word));
}
