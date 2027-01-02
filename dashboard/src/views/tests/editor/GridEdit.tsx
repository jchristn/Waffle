import { useMemo } from 'react';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { readGrid, writeGrid, type GridCell } from '../../../testcases/jsonValue.ts';
import { AddButton, BareText, IconButton, ProblemText } from './inputs.tsx';

/** The rows of the table that a reply must give. The first row holds the names of the columns, unless the table is plain. */
export default function Grid({ path, value, onChange, label: title, about, plain = false, nothing = false }: { path: string; value: string; onChange: (text: string) => void; label: string; about: string; /** The first row is a row like the others. */ plain?: boolean; /** An empty cell can be one without a value. */ nothing?: boolean }) {
  const { t } = useText();
  const grid = useMemo(() => { const read = readGrid(value); return read && read.length > 0 ? read : [['', ''], ['', '']] as GridCell[][]; }, [value]);
  const width = Math.max(1, ...grid.map((r) => r.length));
  const marked = nothing || grid.some((r) => r.includes(null));
  const store = (next: GridCell[][]) => onChange(writeGrid(next));
  const full = grid.map((r) => Array.from({ length: width }, (_, i): GridCell => (i < r.length ? r[i]! : '')));
  const head = (y: number) => y === 0 && !plain;
  return (
    <div className="field" role="group" aria-label={title}>
      <span className="field-title" {...hint(about, title)}>{title}</span>
      <div className={plain ? 'table-scroll grid-edit' : 'table-scroll grid-edit grid-head'} data-path={path} tabIndex={-1}>
        <table>
          <tbody>
            {full.map((r, y) => (
              <tr key={y}>
                {r.map((c, x) => { const name = head(y) ? t('testEdit.columnName', { number: x + 1 }) : t('testEdit.cell', { row: plain ? y + 1 : y, column: !plain && full[0]![x] ? full[0]![x] : String(x + 1) }); const put = (text: GridCell) => store(full.map((q, i) => (i === y ? q.map((v, k) => (k === x ? text : v)) : q))); return <td key={x} {...hint(t(head(y) ? 'testHint.columnName' : 'testHint.cell'), name)}><BareText path={`${path}#${y}.${x}`} value={c ?? ''} placeholder={c === null ? t('dataKind.nothing') : undefined} label={name} about={t(head(y) ? 'testHint.columnName' : 'testHint.cell')} length={LIMITS.line} onChange={put} />{marked && !head(y) && (c === null || c === '') && <button type="button" className="btn btn-link small cell-kind" aria-label={`${name}: ${t(c === null ? 'testEdit.cellNothing' : 'testEdit.cellEmpty')}`} {...hint(t('testHint.cellNothing'), t(c === null ? 'testEdit.cellNothing' : 'testEdit.cellEmpty'))} onClick={() => put(c === null ? '' : null)}>{t(c === null ? 'testEdit.cellNothing' : 'testEdit.cellEmpty')}</button>}</td>; })}
                <td {...hint(t('testHint.removeRow'), t('testEdit.removeRow', { number: plain ? y + 1 : y }))}>{!head(y) && full.length > (plain ? 1 : 2) && <IconButton icon="close" danger label={t('testEdit.removeRow', { number: plain ? y + 1 : y })} about={t('testHint.removeRow')} onClick={() => store(full.filter((_, i) => i !== y))} />}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <div className="row">
        <AddButton label={t('testEdit.addRow')} about={t('testHint.addRow')} onClick={() => store([...full, Array.from({ length: width }, () => '')])} />
        <AddButton label={t('testEdit.addColumn')} about={t('testHint.addColumn')} onClick={() => store(full.map((r) => [...r, '']))} />
        {width > 1 && <button type="button" className="btn btn-small" {...hint(t('testHint.removeColumn'), t('testEdit.removeColumn'))} onClick={() => store(full.map((r) => r.slice(0, -1)))}>{t('testEdit.removeColumn')}</button>}
      </div>
      <ProblemText path={path} />
    </div>
  );
}
