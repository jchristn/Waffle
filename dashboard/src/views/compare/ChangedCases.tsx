import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import Icon from '../../components/Icon.tsx';
import TableScroll from '../../components/TableScroll.tsx';
import { useNarrow } from '../../hooks/useNarrow.ts';
import { formatNumber, formatPercent } from '../../i18n/formatters.ts';
import { dimensionText, useText } from '../../i18n/useText.ts';
import { pointsText, type ChangedCase } from './report.ts';

const STEP = 100;

/** The page with both replies to a case. */
export const caseAddress = (comparisonId: string, caseId: string): string => `/compare/${comparisonId}/case?key=${encodeURIComponent(caseId)}`;

/**
 * The cases with different scores in both runs, the largest changes first. `only` limits them to a dimension or a
 * sub-dimension. `asked` changes when somebody chose a number in the table above, and moves the reader here.
 */
export default function ChangedCases({ comparisonId, cases, only, asked, onClear }: { comparisonId: string; cases: readonly ChangedCase[]; only: string; asked: number; onClear: () => void }) {
  const { t, label } = useText();
  const cards = useNarrow();
  const [most, setMost] = useState(STEP);
  const head = useRef<HTMLHeadingElement>(null);
  useEffect(() => { setMost(STEP); }, [only]);
  useEffect(() => { if (asked > 0) { head.current?.focus({ preventScroll: true }); head.current?.scrollIntoView?.({ block: 'start' }); } }, [asked]);
  const rows = cases.filter((c) => only === '' || c.dimension === only || c.subDimension === only).sort((a, b) => Math.abs(b.candidate - b.baseline) - Math.abs(a.candidate - a.baseline) || a.caseId.localeCompare(b.caseId));
  const worse = rows.filter((c) => c.candidate < c.baseline).length;
  return (
    <section className="table-card" aria-labelledby="changed-cases">
      <div className="table-title">
        <h2 id="changed-cases" ref={head} tabIndex={-1}>{t('compare.changedCases')}</h2>
        <div className="row">
          {rows.length > 0 && <span className="muted small">{t('compare.changedSummary', { worse: formatNumber(worse), better: formatNumber(rows.length - worse) })}</span>}
          {only !== '' && <button type="button" className="btn btn-small" onClick={onClear}><Icon name="close" size={13} /><span className="sr-only">{t('table.clearFilters')}: </span><bdi>{only.includes('.') ? only : dimensionText(only)}</bdi></button>}
        </div>
      </div>
      <p className="table-note muted small">{t('compare.changedHelp')}</p>
      {rows.length === 0 ? <p className="chart-none muted">{t('compare.changedNone')}</p> : (
        <TableScroll label={t('compare.changedCases')}>
          <table className={cards ? 'data cards' : 'data'} role={cards ? 'table' : undefined}>
            <thead><tr><th scope="col">{label('field', 'caseKey')}</th><th scope="col">{label('field', 'subDimension')}</th><th scope="col">{label('field', 'kind')}</th>{[t('compare.baseline'), t('compare.candidate'), t('compare.difference')].map((h) => <th key={h} scope="col" className="end">{h}</th>)}</tr></thead>
            <tbody role={cards ? 'rowgroup' : undefined}>
              {rows.slice(0, most).map((c) => {
                const cell = (name: string) => ({ role: cards ? 'cell' : undefined, 'data-label': cards ? name : undefined });
                return (
                  <tr key={c.caseId} role={cards ? 'row' : undefined}>
                    <td role={cards ? 'cell' : undefined} className="cell-main"><Link to={caseAddress(comparisonId, c.caseId)}><code className="ltr wrap-anywhere">{c.caseId}</code></Link></td>
                    <td {...cell(label('field', 'subDimension'))}><span className="ltr">{c.subDimension}</span></td>
                    <td {...cell(label('field', 'kind'))}>{label('kind', c.kind)}</td>
                    <td className="end num" {...cell(t('compare.baseline'))}>{formatPercent(c.baseline)}</td>
                    <td className="end num" {...cell(t('compare.candidate'))}>{formatPercent(c.candidate)}</td>
                    <td className="end num" {...cell(t('compare.difference'))}><span className="ltr">{pointsText(c.candidate - c.baseline)}</span></td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </TableScroll>
      )}
      {rows.length > most && <div className="table-bar"><button type="button" className="btn btn-small" onClick={() => setMost((n) => n + STEP)}>{t('compare.showMore', { count: rows.length - most, value: formatNumber(rows.length - most) })}</button></div>}
    </section>
  );
}
