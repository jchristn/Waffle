import { useSearchParams } from 'react-router-dom';
import type { Query } from '../../api/query.ts';
import UnlistedOption from '../../components/UnlistedOption.tsx';
import { hint } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';

const RANGES = [7, 30, 90, 365] as const;

/** Range, subject and dimension of an analytics page. They live in the address, in one row above the charts. */
export function useAnalyticsFilter(defaultDays: number): { query: Query; days: number; from: number; value: (name: string) => string; set: (name: string, value: string) => void } {
  const [params, setParams] = useSearchParams();
  const asked = Number(params.get('days'));
  const days = RANGES.find((d) => d === asked) ?? defaultDays;
  // Whole days, so the question stays the same while the page is open.
  const from = new Date().setUTCHours(0, 0, 0, 0) - (days - 1) * 86400000;
  const value = (name: string) => params.get(name) ?? '';
  return {
    query: { createdAfterUtc: new Date(from).toISOString(), subjectId: value('subjectId'), model: value('model'), dimension: value('dimension') }, days, from, value,
    set: (name, v) => setParams((old) => { const next = new URLSearchParams(old); if (v === '') next.delete(name); else next.set(name, v); return next; }, { replace: true }),
  };
}

export function AnalyticsFilters({ filter, selects }: { filter: ReturnType<typeof useAnalyticsFilter>; selects: readonly { name: string; label: string; choices: readonly { value: string; label: string }[]; any?: string; value?: string; /** What the choice does to the page. */ hint: string }[] }) {
  const { t } = useText();
  return (
    <div className="row filter-row">
      <div className="segmented" role="group" aria-label={t('analytics.range')}>{RANGES.map((d) => <button key={d} type="button" {...hint(t('hint.analyticsDays', { count: d }), t('analytics.days', { count: d }))} aria-pressed={filter.days === d} onClick={() => filter.set('days', String(d))}>{t('analytics.days', { count: d })}</button>)}</div>
      {selects.map((s) => <label key={s.name} className="filter" {...hint(s.hint, s.label)}><span>{s.label}</span><select value={s.value ?? filter.value(s.name)} onChange={(e) => filter.set(s.name, e.target.value)}><option value="">{s.any ?? t('table.any')}</option><UnlistedOption value={s.value ?? filter.value(s.name)} listed={s.choices.map((c) => c.value)} text={t('form.notListed')} />{s.choices.map((c) => <option key={c.value} value={c.value}>{c.label}</option>)}</select></label>)}
    </div>
  );
}
