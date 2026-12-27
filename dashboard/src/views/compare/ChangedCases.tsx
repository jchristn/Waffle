import { useEffect, useRef } from 'react';
import { Link } from 'react-router-dom';
import Icon from '../../components/Icon.tsx';
import LocalTable from '../../components/LocalTable.tsx';
import { formatNumber, formatPercent } from '../../i18n/formatters.ts';
import { fieldHelp, hint } from '../../i18n/hints.ts';
import { dimensionText, useText } from '../../i18n/useText.ts';
import { ratioHint } from '../run/exact.ts';
import { pointsText, type ChangedCase } from './report.ts';

/** The page with both replies to a case. */
export const caseAddress = (comparisonId: string, caseId: string): string => `/compare/${comparisonId}/case?key=${encodeURIComponent(caseId)}`;

/**
 * The cases with different scores in both runs, the largest changes first. `only` limits them to a dimension or a
 * sub-dimension. `asked` changes when somebody chose a number in the table above, and moves the reader here.
 */
export default function ChangedCases({ comparisonId, cases, only, asked, onClear }: { comparisonId: string; cases: readonly ChangedCase[]; only: string; asked: number; onClear: () => void }) {
  const { t, label } = useText();
  const head = useRef<HTMLHeadingElement>(null);
  useEffect(() => { if (asked > 0) { head.current?.focus({ preventScroll: true }); head.current?.scrollIntoView?.({ block: 'start' }); } }, [asked]);
  const rows = cases.filter((c) => only === '' || c.dimension === only || c.subDimension === only).sort((a, b) => Math.abs(b.candidate - b.baseline) - Math.abs(a.candidate - a.baseline) || a.caseId.localeCompare(b.caseId));
  const worse = rows.filter((c) => c.candidate < c.baseline).length;
  return (
    <section className="table-card" aria-labelledby="changed-cases">
      <div className="table-title">
        <h2 id="changed-cases" ref={head} tabIndex={-1} {...hint(t('hint.changedCases'), t('compare.changedCases'))}>{t('compare.changedCases')}</h2>
        <div className="row">
          {rows.length > 0 && <span className="muted small" data-hint={t('hint.changedSummary')}>{t('compare.changedSummary', { worse: formatNumber(worse), better: formatNumber(rows.length - worse) })}</span>}
          {only !== '' && <button type="button" className="btn btn-small" data-hint={t('hint.clearChanged')} onClick={onClear}><Icon name="close" size={13} /><span className="sr-only">{t('table.clearFilters')}: </span><bdi>{only.includes('.') ? only : dimensionText(only)}</bdi></button>}
        </div>
      </div>
      <p className="table-note muted small">{t('compare.changedHelp')}</p>
      <LocalTable
        key={only} id="changedCases" label={t('compare.changedCases')} rows={rows} rowId={(c) => c.caseId} pageSize={100} empty={t('compare.changedNone')}
        columns={[
          { key: 'case', label: label('field', 'caseKey'), help: fieldHelp('caseKey'), pinned: true, render: (c) => <Link to={caseAddress(comparisonId, c.caseId)} {...hint(t('hint.compareReplies'), c.caseId)}><code className="ltr wrap-anywhere">{c.caseId}</code></Link> },
          { key: 'subDimension', label: label('field', 'subDimension'), help: fieldHelp('subDimension'), render: (c) => <span className="ltr">{c.subDimension}</span> },
          { key: 'kind', label: label('field', 'kind'), help: t('hint.caseKind'), hint: (c) => label('kindHelp', c.kind), render: (c) => label('kind', c.kind) },
          { key: 'baseline', label: t('compare.baseline'), help: t('hint.baselineCase'), hint: (c) => ratioHint(c.baseline, t('hint.baselineCase')), numeric: true, render: (c) => formatPercent(c.baseline) },
          { key: 'candidate', label: t('compare.candidate'), help: t('hint.candidateCase'), hint: (c) => ratioHint(c.candidate, t('hint.candidateCase')), numeric: true, render: (c) => formatPercent(c.candidate) },
          { key: 'difference', label: t('compare.difference'), help: t('hint.caseDifference'), numeric: true, render: (c) => <span className="ltr">{pointsText(c.candidate - c.baseline)}</span> },
        ]}
      />
    </section>
  );
}
