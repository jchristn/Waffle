import { useMemo } from 'react';
import { hint } from '../../../i18n/hints.ts';
import { useText } from '../../../i18n/useText.ts';
import { LIMITS } from '../../../testcases/fields.ts';
import { readGrid, writeGrid } from '../../../testcases/jsonValue.ts';
import { AddButton, BareText, IconButton, ProblemText } from './inputs.tsx';

/** The rows of the table that a reply must give. The first row holds the names of the columns, unless the table is plain. */
export default function Grid({ path, value, onChange, label: title, about, plain = false }: { path: string; value: string; onChange: (text: string) => void; label: string; about: string; /** The first row is a row like the others. */ plain?: boolean }) {
  const { t } = useText();
  const grid = useMemo(() => { const read = readGrid(value); return read && read.length > 0 ? read : [['', ''], ['', '']]; }, [value]);
  const width = Math.max(1, ...grid.map((r) => r.length));
  const store = (next: string[][]) => onChange(writeGrid(next));
  const full = grid.map((r) => Array.from({ length: width }, (_, i) => r[i] ?? ''));
  const head = (y: number) => y === 0 && !plain;
  return (
    <div className="field" role="group" aria-label={title}>
      <span className="field-title" {...hint(about, title)}>{title}</span>
      <div className={plain ? 'table-scroll grid-edit' : 'table-scroll grid-edit grid-head'} data-path={path} tabIndex={-1}>
        <table>
          <tbody>
            {full.map((r, y) => (
              <tr key={y}>
                {r.map((c, x) => { const name = head(y) ? t('testEdit.columnName', { number: x + 1 }) : t('testEdit.cell', { row: plain ? y + 1 : y, column: !plain && full[0]![x] ? full[0]![x] : String(x + 1) }); return <td key={x} {...hint(t(head(y) ? 'testHint.columnName' : 'testHint.cell'), name)}><BareText path={`${path}#${y}.${x}`} value={c} label={name} about={t(head(y) ? 'testHint.columnName' : 'testHint.cell')} length={LIMITS.line} onChange={(text) => store(full.map((q, i) => (i === y ? q.map((v, k) => (k === x ? text : v)) : q)))} /></td>; })}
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
