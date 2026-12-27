import type { Column, Filter } from './DataTable.tsx';
import FieldValue, { isWithheld } from './FieldValue.tsx';
import type { Query } from '../api/query.ts';
import type { Option } from './Form.tsx';
import { percentLabel } from '../i18n/formatters.ts';
import { fieldHelp } from '../i18n/hints.ts';
import i18next from '../i18n/index.ts';
import { eventText, labelFor } from '../i18n/useText.ts';

const NUMERIC = /(Ms|Bytes|Usd|Count|Tokens|PerSecond|Score|Total|Passed|Number|Before|After|Added|Removed)$|^(score|low|high|tolerance|agreement|confidence|count|runs|cases|trials|requests|attempts|number|concurrency|retries|kappa|statusCode|exitCode|seed|suites|templates|tasks|activeRuns)$/;

/** Table columns from field names. `!name` is always shown and opens the row, `-name` starts hidden, `name=sort` can be sorted. */
export function columnsFor<T extends object>(...specs: string[]): Column<T>[] {
  return specs.map((spec) => {
    const [, mark = '', name = '', sort] = /^([!-]?)(\w+)(?:=(\w+))?$/.exec(spec) ?? [];
    return {
      key: name, label: labelFor('field', name), sort, pinned: mark === '!', hidden: mark === '-', numeric: NUMERIC.test(name),
      help: fieldHelp(name),
      render: (row: T) => {
        if (isWithheld(row as Record<string, unknown>, name)) return <span className="muted" data-hint={i18next.t('missing.withheld')}>{i18next.t('missing.withheldShort')}</span>;
        const value = (row as Record<string, unknown>)[name];
        return mark === '!' && typeof value === 'string' ? (name === 'eventType' ? eventText(value) : value) : <FieldValue name={name} value={value} compact />;
      },
    };
  });
}

/** The same column with its own cell. */
export function withCell<T>(columns: Column<T>[], key: string, render: Column<T>['render'], change: Partial<Column<T>> = {}): Column<T>[] {
  return columns.map((c) => (c.key === key ? { ...c, ...change, render } : c));
}

/** Adds the tenant of each record after the name, for a table with records of every tenant. */
export function withTenant<T>(columns: readonly Column<T>[], names: ((id: string | null) => string) | null): Column<T>[] {
  if (!names) return [...columns];
  const tenant: Column<T> = { key: 'tenantId', label: i18next.t('shell.tenant'), help: fieldHelp('tenantId'), render: (row) => <span dir="auto">{names((row as { tenantId?: string | null }).tenantId ?? null)}</span> };
  const rest = columns.filter((c) => c.key !== 'tenantId');
  return [...rest.slice(0, 1), tenant, ...rest.slice(1)];
}

export function options(group: string, values: readonly string[]): Option[] {
  return values.map((v) => ({ value: v, label: labelFor(group, v) }));
}

export const textFilter = (name: string): Filter => ({ name, label: labelFor('field', name), type: 'text' });
export const searchFilter = (): Filter => ({ name: 'search', label: i18next.t('table.search'), help: i18next.t('hint.search'), type: 'text' });
export const choiceFilter = (name: string, group: string, values: readonly string[]): Filter => ({ name, label: labelFor('field', name), type: 'select', choices: options(group, values) });
export const yesNoFilter = (name: string): Filter => ({ name, label: labelFor('field', name), type: 'select', choices: [{ value: 'true', label: i18next.t('common.yes') }, { value: 'false', label: i18next.t('common.no') }] });
export const numberFilter = (name: string, min: number, max: number, integer = false): Filter => ({ name, label: labelFor('field', name), type: 'number', min, max, integer });
/** A score or rate from 0 to 100%. The address and the server keep the ratio, so links stay the same in every language. */
export const percentFilter = (name: string): Filter => ({ name, label: percentLabel(labelFor('field', name)), type: 'percent', min: 0, max: 1 });
export const timeFilters = (): Filter[] => [
  { name: 'createdAfterUtc', label: i18next.t('table.after'), help: i18next.t('hint.after'), type: 'datetime' },
  { name: 'createdBeforeUtc', label: i18next.t('table.before'), help: i18next.t('hint.before'), type: 'datetime' },
];

/** Largest page the server returns, for choices in forms. */
export const ALL: Query = { maxResults: 1000, ordering: 'nameAscending' };
