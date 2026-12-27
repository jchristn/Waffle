import type { ReactNode } from 'react';
import Badge, { Tag } from './Badge.tsx';
import { JsonViewer } from './CodeViewer.tsx';
import { CopyableId } from './CopyButton.tsx';
import PayloadButton from './PayloadView.tsx';
import { RECORDS, type RecordKind } from '../api/records.ts';
import { formatBoolean, formatBytes, formatCount, formatCurrency, formatDateTime, formatDuration, formatList, formatNumber, formatPercent, formatRate, formatTimestamp, formatUnit } from '../i18n/formatters.ts';
import { fieldHelp, hint, valueHelp } from '../i18n/hints.ts';
import i18next from '../i18n/index.ts';
import { dimensionText, eventText, labelFor } from '../i18n/useText.ts';

export interface RecordField { name: string; type: string; nullable: boolean }

const cache = new Map<RecordKind, readonly RecordField[]>();

/** Every field of a kind of record, in contract order. */
export function fieldsOf(kind: RecordKind): readonly RecordField[] {
  let list = cache.get(kind);
  if (!list) {
    list = RECORDS[kind].split(' ').map((part) => {
      const [name = '', type = 'string'] = part.split(':');
      return { name: name.replace('?', ''), type, nullable: name.endsWith('?') };
    });
    cache.set(kind, list);
  }
  return list;
}

const RATIOS: ReadonlySet<string> = new Set(['score', 'low', 'high', 'overallScore', 'overallLow', 'overallHigh', 'trapScore', 'controlScore', 'trialAgreement', 'paraphraseSpread', 'agreement', 'tolerance', 'solveRate', 'meanScore']);
const STATUSES: ReadonlySet<string> = new Set(['status', 'state', 'severity', 'outcome']);
/** Wire values with translated names: field name to catalog group. */
const GROUPS: Readonly<Record<string, string>> = { dimension: 'dimension', role: 'role', step: 'step', source: 'source', access: 'access', subjectAccess: 'access', kind: 'kind', purpose: 'purpose', tokensSource: 'tokensSource', operation: 'operation', sensitivity: 'sensitivity', executor: 'executor', telemetryLevel: 'choice', streamingMode: 'choice', auth: 'auth', provider: 'provider', retryDecision: 'retryDecision', errorClass: 'errorClass', stopReason: 'stopReason', refusedBy: 'refusedBy', origin: 'origin', keyState: 'keyState' };
const LONG_TEXT: ReadonlySet<string> = new Set(['error', 'errorMessage', 'evidence', 'expected', 'observed', 'argumentsPreview', 'resultPreview', 'commandLine', 'requestBody', 'responseBody']);

/** Numbers that name something. Separators would make them another text, and they could not be copied into a form. */
const NAMES: ReadonlySet<string> = new Set(['seed', 'samplingSeed', 'statusCode', 'exitCode']);

/** Characters of a text that a hint shows. The record has all of it. */
const LONGEST = 400;

/** Text for a number, by what its name says it measures. */
export function numberText(name: string, value: number): string {
  if (NAMES.has(name)) return String(value);
  if (name.endsWith('Ms')) return formatDuration(value);
  if (name.endsWith('Bytes') || name === 'sizeBefore' || name === 'sizeAfter') return formatBytes(value);
  if (name.endsWith('Usd') || name.includes('PricePerMillion')) return formatCurrency(value);
  if (name.endsWith('PerSecond')) return formatRate(value);
  if (name === 'timeoutSeconds') return formatDuration(value * 1000);
  if (/tokens$/i.test(name)) return formatCount(value, 'tokens');
  if (RATIOS.has(name)) return formatPercent(value);
  return formatNumber(value, 3);
}

export function isMissing(value: unknown): boolean {
  return value === null || value === undefined || value === '' || (Array.isArray(value) && value.length === 0) || (typeof value === 'object' && Object.keys(value).length === 0);
}

/**
 * Whether an empty field was left out because the caller may not read captured content. The server marks the whole record,
 * so an error is only called hidden when the record says that there was one.
 */
export function isWithheld(record: Readonly<Record<string, unknown>>, name: string): boolean {
  if (record.contentWithheld !== true || !isMissing(record[name])) return false;
  if (name === 'error') return !isMissing(record.errorClass);
  return /^(evidence|expected|observed|.*Preview|arguments|environmentNames)$/.test(name);
}

/** A part of a selection: a dimension or a group by its name, a sub-dimension or template by its id. */
export function selectionText(part: string): string {
  for (const group of ['preset', 'dimension']) if (i18next.exists(`${group}.${part}`)) return i18next.t(`${group}.${part}`);
  return part;
}

/** The unrounded value behind a text that was rounded or shortened, such as 52,615.99 ms behind 52.6 sec. Empty when nothing was left out. */
export function exactText(name: string, value: number): string {
  if (NAMES.has(name)) return '';
  if (name.endsWith('Ms')) return Math.abs(value) >= 1000 ? formatUnit(value, 'millisecond') : '';
  if (name.endsWith('Bytes') || name === 'sizeBefore' || name === 'sizeAfter') return Math.abs(value) >= 1024 ? formatUnit(value, 'byte') : '';
  if (RATIOS.has(name)) return formatPercent(value, 4);
  return '';
}

/** One value, formatted by its name and type. `compact` is for table cells. */
export default function FieldValue({ name, value, compact = false }: { name: string; value: unknown; compact?: boolean }): ReactNode {
  if (isMissing(value)) return <span className="muted">-</span>;
  if (typeof value === 'boolean') return formatBoolean(value);
  if (typeof value === 'number') return <span className="num" {...hint([exactText(name, value), fieldHelp(name)].filter((x) => x !== '').join('\n'), `${labelFor('field', name)}: ${numberText(name, value)}`)}>{numberText(name, value)}</span>;
  if (typeof value === 'string') {
    if (name.endsWith('PayloadId')) return <PayloadButton id={value} name={labelFor('field', name)} />;
    if (name.endsWith('Utc')) return <time dateTime={value} {...hint([formatTimestamp(value), fieldHelp(name)].filter((x) => x !== '').join('\n'), labelFor('field', name))} className={compact ? 'nowrap' : undefined}>{compact ? formatDateTime(value) : formatTimestamp(value)}</time>;
    if (name === 'confidence') return <Badge status={value} group="confidence" />;
    if (STATUSES.has(name)) return <Badge status={value} />;
    if (name === 'eventType') return eventText(value);
    if (name === 'resourceType') return labelFor('resourceType', value);
    if (name === 'dimension') return <span {...hint(valueHelp('dimension', value), dimensionText(value))}>{dimensionText(value)}</span>;
    const group = GROUPS[name];
    if (group) return <span {...hint(valueHelp(group, value), labelFor(group, value))}>{labelFor(group, value)}</span>;
    if (name === 'id' || name.endsWith('Id') || /^(hash|configurationHash|hashBefore|hashAfter|packHash)$/.test(name)) return <CopyableId value={value} short={compact} />;
    if (compact) return <span className="clip" {...hint([value.length > LONGEST ? `${value.slice(0, LONGEST)}...` : value, fieldHelp(name)].filter((x) => x !== '').join('\n'), labelFor('field', name))} dir="auto">{value}</span>;
    return <span className={LONG_TEXT.has(name) ? 'pre-line wrap-anywhere' : 'wrap-anywhere'} dir="auto">{value}</span>;
  }
  if (Array.isArray(value) && value.every((v) => typeof v === 'string')) {
    const shown = compact ? value.slice(0, 3) : value;
    return <span className="tags">{shown.map((v, i) => <Tag key={i}>{name === 'selection' ? selectionText(v) : v}</Tag>)}{value.length > shown.length && <span className="muted small" data-hint={formatList(value.slice(shown.length).map((v) => (name === 'selection' ? selectionText(v) : v)))}>+{formatNumber(value.length - shown.length)}</span>}</span>;
  }
  if (compact) return <Tag mono>{JSON.stringify(value).slice(0, 60)}</Tag>;
  const flat = !Array.isArray(value) && Object.values(value as object).every((v) => typeof v !== 'object');
  if (flat) return <dl className="pairs">{Object.entries(value as object).map(([k, v]) => <div key={k}><dt className="ltr">{k}</dt><dd className="wrap-anywhere" dir="auto">{typeof v === 'number' ? formatNumber(v, 3) : String(v)}</dd></div>)}</dl>;
  return <JsonViewer value={value} title={labelFor('field', name)} maxHeight={260} />;
}
