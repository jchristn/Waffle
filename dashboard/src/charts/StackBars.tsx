import ChartFrame from './ChartFrame.tsx';
import { tipText, useTip, type TipRow } from './Tip.tsx';
import { formatPercent } from '../i18n/formatters.ts';
import { useText } from '../i18n/useText.ts';

export interface StackPart { name: string; color: string }
export interface StackRow { key: string; name: string; values: readonly number[]; details?: readonly TipRow[]; onPick?: () => void }

/** One horizontal bar per model, split into parts. With `share`, every bar has the full length and shows the split alone. */
export default function StackBars({ title, note, help, parts, rows, format, nameHead, share = false, endText }: {
  title: string; note?: string; help?: string; parts: readonly StackPart[]; rows: readonly StackRow[]; format: (v: number) => string; nameHead: string; share?: boolean;
  /** Text at the end of a bar. Without it: the sum. */
  endText?: (row: StackRow) => string;
}) {
  const { t } = useText();
  const { on, tip } = useTip();
  const sum = (r: StackRow) => r.values.reduce((a, b) => a + b, 0);
  const top = Math.max(...rows.map(sum), 0);
  return (
    <ChartFrame title={title} note={note} help={help} legend={parts} table={{ head: [nameHead, ...parts.map((p) => p.name)], rows: rows.map((r) => [r.name, ...r.values.map(format)]), values: rows.map((r) => [r.name, ...r.values]) }}>
      <ul className="bars">
        {rows.map((r) => {
          const all = sum(r), whole = share ? all : top;
          const content = { title: r.name, rows: [...r.values.map((v, i) => ({ name: parts[i]!.name, value: all > 0 ? `${format(v)} (${formatPercent(v / all)})` : format(v), color: parts[i]!.color })), { name: t('chart.total'), value: format(all) }, ...(r.details ?? [])] };
          const inner = (
            <>
              <span className="bar-name wrap-anywhere">{r.name}</span>
              <span className="bar-track stack-track">{whole > 0 && r.values.map((v, i) => v > 0 && <span key={i} style={{ width: `${(v / whole) * 100}%`, background: parts[i]!.color }} />)}</span>
              <span className="bar-value num">{endText ? endText(r) : format(all)}</span>
            </>
          );
          return <li key={r.key}>{r.onPick ? <button type="button" className="bar-row" aria-description={tipText(content)} {...on(content)} onClick={r.onPick}>{inner}</button> : <div className="bar-row" role="group" tabIndex={0} aria-label={tipText(content)} {...on(content)}>{inner}</div>}</li>;
        })}
      </ul>
      {tip}
    </ChartFrame>
  );
}
