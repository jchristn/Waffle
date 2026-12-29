import { useCallback, useState } from 'react';
import { Link } from 'react-router-dom';
import Badge, { Tag } from '../../components/Badge.tsx';
import LocalTable, { type LocalColumn } from '../../components/LocalTable.tsx';
import PageHeader from '../../components/PageHeader.tsx';
import RecordInspector from '../../components/RecordInspector.tsx';
import { Empty, ErrorState, Loading, Notice } from '../../components/States.tsx';
import ColumnChart, { type ColumnDatum } from '../../charts/ColumnChart.tsx';
import type { TestQualityEntry } from '../../api/types.ts';
import { readAll } from '../../api/waffle.ts';
import { useSession } from '../../context/SessionContext.tsx';
import { useChoices } from '../../hooks/useChoices.ts';
import { useRemote } from '../../hooks/useRemote.ts';
import { formatNumber, formatPercent } from '../../i18n/formatters.ts';
import { hint, valueHelp } from '../../i18n/hints.ts';
import { useText } from '../../i18n/useText.ts';
import { AnalyticsFilters, useAnalyticsFilter } from './common.tsx';
import { useTestSets } from './testSets.ts';

const FLAGS = ['nobodySolves', 'everybodySolves', 'negativeDiscrimination'] as const;
/** Steps of a distribution. */
const STEPS = 10;

/** How many values lie in each of ten equal steps. The last one includes its upper end. */
export function spreadOut(values: readonly number[], low: number, high: number): { from: number; to: number; count: number }[] {
  const width = (high - low) / STEPS;
  const counts = Array.from({ length: STEPS }, () => 0);
  // The small amount keeps 0.3 in the step from 0.3, although 0.3 / 0.1 is a little less than 3.
  for (const v of values) counts[Math.min(STEPS - 1, Math.max(0, Math.floor((v - low) / width + 1e-9)))]!++;
  return counts.map((count, i) => ({ from: low + i * width, to: low + (i + 1) * width, count }));
}

/** What the results say about the tests: whether they are too easy, too hard or measure something else than the others. */
export default function TestQuality() {
  const { t, label } = useText();
  const { api } = useSession();
  const filter = useAnalyticsFilter(365);
  const sets = useTestSets(filter), { tests } = sets;
  const dimensions = useChoices('dimensions');
  const [open, setOpen] = useState<TestQualityEntry | null>(null);
  const { createdAfterUtc, dimension } = filter.query;
  const template = filter.value('template'), flag = filter.value('flag');
  const { data, error, reload } = useRemote(useCallback((s: AbortSignal) => readAll((q) => api.list('analytics/test-quality', { ...q, createdAfterUtc, dimension, template, flag, tests }, s), 5000), [api, createdAfterUtc, dimension, template, flag, tests]));
  const rows = data?.objects ?? [];
  const review = rows.filter((r) => r.review).length;
  const nameOf = (r: TestQualityEntry) => r.caseKey ?? r.template;
  const casesOf = (r: TestQualityEntry) => { const next = new URLSearchParams({ template: r.template, days: String(filter.days), ...(tests ? { tests } : {}) }); return `/analytics/tests?${next.toString()}`; };
  const field = (name: string) => ({ key: name, label: label('field', name), help: t(`fieldHelp.${name}`) });
  const columns: LocalColumn<TestQualityEntry>[] = [
    { ...field(template ? 'caseKey' : 'template'), help: t(template ? 'hint.testCase' : 'hint.testTemplate'), pinned: true, sortBy: nameOf, render: (r) => (r.caseKey === null ? <Link className="wrap-anywhere" to={casesOf(r)} {...hint(t('hint.testTemplate'), r.template)}><bdi>{r.template}</bdi></Link> : <span className="wrap-anywhere" dir="ltr">{r.caseKey}</span>) },
    { ...field('dimension'), help: t('hint.testDimension'), sortBy: (r) => label('dimension', r.dimension), render: (r) => <span {...hint(valueHelp('dimension', r.dimension), label('dimension', r.dimension))}>{label('dimension', r.dimension)}</span> },
    { ...field('subDimension'), hidden: true, sortBy: (r) => r.subDimension, render: (r) => r.subDimension },
    { ...field('solveRate'), numeric: true, sortBy: (r) => r.solveRate, render: (r) => formatPercent(r.solveRate) },
    { ...field('meanScore'), numeric: true, sortBy: (r) => r.meanScore, render: (r) => formatPercent(r.meanScore) },
    { ...field('discrimination'), numeric: true, sortBy: (r) => r.discrimination, render: (r) => (r.discrimination === null ? <span className="muted" {...hint(t('hint.noDiscrimination'), label('field', 'discrimination'))}>-</span> : formatNumber(r.discrimination)) },
    { ...field('models'), numeric: true, sortBy: (r) => r.models, render: (r) => formatNumber(r.models) },
    ...(template ? [] : [{ ...field('cases'), help: t('hint.testCases'), numeric: true, sortBy: (r: TestQualityEntry) => r.cases, render: (r: TestQualityEntry) => formatNumber(r.cases) }]),
    { ...field('flags'), sortBy: (r) => r.flags.length, render: (r) => (r.flags.length === 0 && !r.review ? <span className="muted">-</span> : <span className="tags">{r.review && <Badge tone="warn" text={label('field', 'review')} help={t('fieldHelp.review')} />}{r.flags.map((f) => <Tag key={f} help={valueHelp('testFlag', f)}>{label('testFlag', f)}</Tag>)}</span>) },
    { key: 'open', label: t('testQuality.details'), help: t('hint.testDetails'), pinned: true, render: (r) => <button type="button" className="btn btn-small" aria-label={t('testQuality.detailsOf', { name: nameOf(r) })} {...hint(t('hint.testDetails'), nameOf(r))} onClick={() => setOpen(r)}>{t('testQuality.details')}</button> },
  ];
  const chart = (list: ReturnType<typeof spreadOut>, format: (v: number) => string): ColumnDatum[] => list.map((b) => ({ key: String(b.from), label: t('testQuality.step', { from: format(b.from), to: format(b.to) }), axis: format(b.from), values: [b.count] }));
  const known = rows.flatMap((r) => (r.discrimination === null ? [] : [r.discrimination]));
  const part = [{ name: t(template ? 'testQuality.cases' : 'testQuality.templates'), color: 'var(--series-1)' }];
  return (
    <>
      <PageHeader page="testQuality" title={template || undefined} about={template ? t('hint.testOfTemplate') : undefined} crumbs={template ? [{ label: t('nav.testQuality'), to: `/analytics/tests?days=${filter.days}` }] : undefined} summary={template ? <p>{t('testQuality.ofTemplate')}</p> : undefined} />
      <AnalyticsFilters filter={filter} selects={[
        ...sets.selects,
        ...(template ? [] : [{ name: 'dimension', label: label('field', 'dimension'), hint: t('hint.testFilterDimension'), choices: dimensions.map((d) => ({ value: d.id, label: label('dimension', d.id) })) }]),
        { name: 'flag', label: label('field', 'flags'), hint: t('hint.testFilterFlag'), choices: [...(template ? [] : [{ value: 'review', label: label('field', 'review') }]), ...FLAGS.map((f) => ({ value: f, label: label('testFlag', f) }))] },
      ]} />
      {sets.elsewhere > 0 && <Notice>{t('testSets.elsewhere', { count: sets.elsewhere })}</Notice>}
      <Notice>{t('testQuality.rule')}</Notice>
      {error && !data ? <ErrorState error={error} onRetry={reload} /> : !data ? <Loading /> : rows.length === 0 ? <Empty title={t('testQuality.none')} icon="book">{t(flag || dimension ? 'testQuality.noneFiltered' : 'testQuality.noneHelp')}</Empty> : (
        <>
          {data.total > rows.length && <Notice tone="warning">{t('common.moreNotShown', { count: data.total - rows.length })}</Notice>}
          {review > 0 && <Notice tone="warning">{t('testQuality.review', { value: formatNumber(review) })}</Notice>}
          <ColumnChart title={t('testQuality.bySolveRate')} help={t('hint.bySolveRate')} note={t('testQuality.bySolveRateNote')} xName={label('field', 'solveRate')} parts={part} format={(v) => formatNumber(v)} data={chart(spreadOut(rows.map((r) => r.solveRate), 0, 1), (v) => formatPercent(v, 0))} />
          {known.length > 0 && <ColumnChart title={t('testQuality.byDiscrimination')} help={t('hint.byDiscrimination')} note={t('testQuality.byDiscriminationNote')} xName={label('field', 'discrimination')} parts={part} format={(v) => formatNumber(v)} data={chart(spreadOut(known, -1, 1), (v) => formatNumber(Math.round(v * 10) / 10, 1))} />}
          <section className="table-card" aria-label={t('testQuality.table')}>
            <div className="table-title"><h2 {...hint(t('hint.testTable'), t('testQuality.table'))}>{t('testQuality.table')}</h2></div>
            <LocalTable id={template ? 'testCases' : 'testQuality'} label={t('testQuality.table')} rows={rows} rowId={(r) => `${r.template}\n${r.caseKey ?? ''}`} columns={columns} />
          </section>
        </>
      )}
      {open && <RecordInspector kind="TestQualityEntry" record={open} title={nameOf(open)} onClose={() => setOpen(null)} />}
    </>
  );
}
