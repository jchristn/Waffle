import i18next from '../i18n/index.ts';
import { formatNumber, formatPercent, percentInput } from '../i18n/formatters.ts';
import { HEADER_NAME, readHeaderSecrets, writeHeaderSecrets } from './headers.ts';

/** `percent` is a ratio for the server and a percentage for people. Its limits are ratios, such as 0 and 1. */
export type FieldType = 'text' | 'password' | 'number' | 'percent' | 'select' | 'checkbox' | 'textarea' | 'json' | 'list' | 'pairs' | 'numberList' | 'headerSecrets';
export type FieldValue = string | boolean;

export interface FieldRules {
  type: FieldType;
  required?: boolean;
  /** Numbers: smallest and largest value. */
  min?: number;
  max?: number;
  integer?: boolean;
  odd?: boolean;
  minLength?: number;
  maxLength?: number;
  format?: 'url' | 'email' | 'name' | 'host' | 'id';
  options?: readonly string[];
  /** JSON: the kind of value the root must be. */
  root?: 'object' | 'array';
}

export const TEXT_LIMIT = 4000;
export const LONG_TEXT_LIMIT = 1000000;

function say(key: string, params: Record<string, string | number> = {}): string {
  return i18next.t(`validation.${key}`, params);
}

/** Read a number typed with a dot. Grouping marks, exponents and words are refused instead of guessed at. */
export function parseNumber(text: string): number | null {
  const trimmed = text.trim();
  if (!/^[+-]?(\d+(\.\d+)?|\.\d+)$/.test(trimmed)) return null;
  const n = Number(trimmed);
  return Number.isFinite(n) ? n : null;
}

/**
 * Read a percentage typed by a person, as a ratio: 90, 2.5, 2,5, 90 % and digits of other scripts. A comma can only be the
 * decimal mark, because no percentage here has thousands to group.
 */
export function parsePercent(text: string): number | null {
  const plain = text
    .replace(/[\u200e\u200f\u061c\u2066-\u2069]/g, '')
    .replace(/[\u0660-\u0669\u06f0-\u06f9\u0966-\u096f\uff10-\uff19]/g, (d) => String((d.charCodeAt(0) - (d >= '\uff10' ? 0xff10 : d >= '\u0966' ? 0x0966 : d >= '\u06f0' ? 0x06f0 : 0x0660))))
    .replace(/[,\u066b\uff0c\uff0e]/g, '.').replace(/[\u2212\uff0d]/g, '-').replace(/[\u066a\uff05]/g, '%')
    .trim().replace(/^%\s*|\s*%$/, '');
  const n = parseNumber(plain);
  // The decimal point moves in the text, so 57.1 gives the same number as 0.571 in a link or a request.
  return n === null ? null : Number(`${n}e-2`);
}

/** Entries of a list field: one per line or separated by commas. */
export function parseList(text: string): string[] {
  return text.split(/[\n,]/).map((x) => x.trim()).filter((x) => x !== '');
}

/** `name: value` lines. A line without a colon gives null. */
export function parsePairs(text: string): Record<string, string> | null {
  const result: Record<string, string> = {};
  for (const line of text.split('\n')) {
    if (line.trim() === '') continue;
    const at = line.indexOf(':');
    const key = line.slice(0, Math.max(0, at)).trim();
    if (at < 1 || key === '' || key in result) return null;
    result[key] = line.slice(at + 1).trim();
  }
  return result;
}

function checkLimits(n: number, { min, max }: FieldRules): string | null {
  if (min !== undefined && max !== undefined && (n < min || n > max)) return say('range', { min: formatNumber(min), max: formatNumber(max) });
  if (min !== undefined && n < min) return say('min', { min: formatNumber(min) });
  return max !== undefined && n > max ? say('max', { max: formatNumber(max) }) : null;
}

function checkNumber(text: string, rules: FieldRules): string | null {
  const n = parseNumber(text);
  if (n === null) {
    // Too many digits, or an exponent such as 1e400: a number, so the limits say more than an example of one.
    const huge = /^[+-]?(\d+(\.\d+)?|\.\d+)(e[+-]?\d+)?$/i.test(text.trim());
    return (huge ? checkLimits(Number(text.trim()), rules) : null) ?? say('number');
  }
  if (rules.integer && !Number.isInteger(n)) return say('integer');
  const outside = checkLimits(n, rules);
  if (outside) return outside;
  if (!Number.isSafeInteger(Math.trunc(n))) return say('tooLarge');
  if (rules.odd && n % 2 === 0) return say('odd');
  return null;
}

function checkPercent(text: string, rules: FieldRules): string | null {
  const ratio = parsePercent(text);
  if (ratio === null || !Number.isFinite(ratio)) return say('percent', { example: percentInput(0.025) });
  const { min = 0, max = 1 } = rules;
  return ratio < min || ratio > max ? say('range', { min: formatPercent(min), max: formatPercent(max) }) : null;
}

function checkFormat(text: string, format: NonNullable<FieldRules['format']>): string | null {
  if (format === 'email') return /^[^\s@]+@[^\s@]+$/.test(text) ? null : say('email');
  if (format === 'name') return /^[\p{L}\p{N}][\p{L}\p{N} ._:/()-]*$/u.test(text) ? null : say('name');
  if (format === 'id') return /^[A-Za-z0-9_.-]+$/.test(text) ? null : say('id');
  if (format === 'host') return /^[A-Za-z0-9.*:[\]-]+$/.test(text) ? null : say('host');
  try {
    const url = new URL(text);
    if (url.protocol !== 'http:' && url.protocol !== 'https:') return say('url');
    return url.username || url.password ? say('urlCredentials') : null;
  } catch {
    return say('url');
  }
}

/** Check one field: presence, type, range, length and format. Returns translated text, or null when valid. */
export function validateField(value: FieldValue | null | undefined, rules: FieldRules): string | null {
  if (rules.type === 'checkbox') return null;
  const text = typeof value === 'string' ? value : '';
  if (text.trim() === '') return rules.required ? say('required') : null;
  if (text.includes('\u0000')) return say('characters');
  const limit = rules.maxLength ?? (rules.type === 'json' ? LONG_TEXT_LIMIT : TEXT_LIMIT);
  if (text.length > limit) return say('maxLength', { count: limit, limit: formatNumber(limit) });
  if (rules.minLength !== undefined && text.length < rules.minLength) return say('minLength', { count: rules.minLength, limit: formatNumber(rules.minLength) });
  switch (rules.type) {
    case 'number':
      return checkNumber(text, rules);
    case 'percent':
      return checkPercent(text, rules);
    case 'numberList':
      for (const part of parseList(text)) {
        const problem = checkNumber(part, rules);
        if (problem) return problem;
      }
      return null;
    case 'select':
      return rules.options && !rules.options.includes(text) ? say('option') : null;
    case 'pairs':
      return parsePairs(text) === null ? say('pairs') : null;
    case 'headerSecrets': {
      const rows = readHeaderSecrets(text);
      if (rows.some((r) => (r.name.trim() === '') !== (r.secretId === ''))) return say('headerSecret');
      const given = rows.filter((r) => r.name.trim() !== '');
      if (given.some((r) => !HEADER_NAME.test(r.name.trim()))) return say('headerName');
      if (new Set(given.map((r) => r.name.trim().toLowerCase())).size < given.length) return say('headerTwice');
      return given.some((r) => rules.options && !rules.options.includes(r.secretId)) ? say('option') : null;
    }
    case 'json': {
      let parsed: unknown;
      try { parsed = JSON.parse(text); } catch (e) { return say('json', { detail: e instanceof Error ? e.message : '' }); }
      const isObject = parsed !== null && typeof parsed === 'object' && !Array.isArray(parsed);
      if (rules.root === 'object' && !isObject) return say('jsonObject');
      if (rules.root === 'array' && !Array.isArray(parsed)) return say('jsonArray');
      return null;
    }
    case 'list':
      if (rules.format) {
        for (const part of parseList(text)) {
          const problem = checkFormat(part, rules.format);
          if (problem) return problem;
        }
      }
      return null;
    default:
      return rules.format ? checkFormat(text.trim(), rules.format) : null;
  }
}

/** The typed value to send, or null for an empty optional field. Call only after the field passed validation. */
export function toWire(value: FieldValue | null | undefined, rules: FieldRules): unknown {
  if (rules.type === 'checkbox') return value === true;
  const text = typeof value === 'string' ? value : '';
  if (text.trim() === '') return rules.type === 'list' ? [] : rules.type === 'pairs' || rules.type === 'headerSecrets' ? {} : null;
  switch (rules.type) {
    case 'number': return parseNumber(text);
    case 'percent': return parsePercent(text);
    case 'numberList': return parseList(text).map((x) => parseNumber(x));
    case 'list': return parseList(text);
    case 'pairs': return parsePairs(text);
    case 'headerSecrets': return Object.fromEntries(readHeaderSecrets(text).filter((r) => r.name.trim() !== '').map((r) => [r.name.trim(), r.secretId]));
    case 'json': return JSON.parse(text) as unknown;
    case 'password': case 'textarea': return text;
    default: return text.trim();
  }
}

/** Fill a form control from a stored value. */
export function fromWire(value: unknown, rules: FieldRules): FieldValue {
  if (rules.type === 'checkbox') return value === true;
  if (value === null || value === undefined) return '';
  if (rules.type === 'json') return JSON.stringify(value, null, 2);
  if (rules.type === 'percent' && Number.isFinite(Number(value))) return percentInput(Number(value));
  if (rules.type === 'headerSecrets') return writeHeaderSecrets(typeof value === 'object' && !Array.isArray(value) ? Object.entries(value).map(([name, id]) => ({ name, secretId: String(id) })) : []);
  if (Array.isArray(value)) return value.map(String).join(rules.type === 'numberList' ? ', ' : '\n');
  if (typeof value === 'object') return Object.entries(value).map(([k, v]) => `${k}: ${String(v)}`).join('\n');
  return String(value);
}
