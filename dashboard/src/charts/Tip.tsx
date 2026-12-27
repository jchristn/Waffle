import { useCallback, useEffect, useState, type FocusEvent, type PointerEvent, type ReactNode } from 'react';
import { createPortal } from 'react-dom';

export interface TipRow { name?: string; value: string; color?: string }
export interface TipContent { title: string; rows: readonly TipRow[]; /** A sentence below the values. */ note?: string }

/** The inside of every readout: what the mark is, then one line for each value. */
export function TipBody({ title, rows, note }: TipContent) {
  return (
    <>
      <div className="tip-title wrap-anywhere">{title}</div>
      {rows.map((r, i) => (
        <div key={i} className="tip-row">{r.color ? <span className="key-box" style={{ background: r.color }} aria-hidden="true" /> : <span />}<span className="wrap-anywhere">{r.name}</span>{' '}<strong className="num">{r.value}</strong></div>
      ))}
      {note && <p className="tip-note wrap-anywhere">{note}</p>}
    </>
  );
}

/** The same in one sentence, for a program that reads the page aloud. */
export const tipText = ({ title, rows, note }: TipContent): string => `${title}: ${rows.map((r) => (r.name ? `${r.name} ${r.value}` : r.value)).join(', ')}${note ? `. ${note}` : ''}`;

export interface TipHandlers {
  /** Tells `Hints` that this mark explains itself. */
  'data-tip': '';
  onPointerEnter: (e: PointerEvent<Element>) => void;
  onPointerMove: (e: PointerEvent<Element>) => void;
  onPointerLeave: (e: PointerEvent<Element>) => void;
  onFocus: (e: FocusEvent<Element>) => void;
  onBlur: () => void;
}

const GAP = 14, NARROW = 600;

/** A place next to a point that stays inside the window: the side with more room, and the whole width on a phone. */
export function tipPlace(x: number, y: number, width: number, height: number): Record<string, number> {
  const across: Record<string, number> = width < NARROW ? { left: 8, right: 8 } : x > width / 2 ? { right: width - x + GAP } : { left: x + GAP };
  return { ...across, ...(y > height / 2 ? { bottom: height - y + GAP } : { top: y + GAP }) };
}

/**
 * Readout for marks that are elements of the page, such as the rows of a bar chart. Spread `on(content)` over the mark
 * and put `tip` anywhere in the chart. It follows the pointer, opens on keyboard focus and closes with Escape. It is
 * drawn above everything, so a table that scrolls cannot clip it.
 */
export function useTip(): { on: (content: TipContent) => TipHandlers; tip: ReactNode } {
  const [open, setOpen] = useState<{ content: TipContent; x: number; y: number; mark: Element } | null>(null);
  const mark = open?.mark;
  useEffect(() => {
    if (!mark) return undefined;
    const close = () => setOpen(null);
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape') close(); };
    const elsewhere = (e: Event) => { if (!(e.target instanceof Node) || !mark.contains(e.target)) close(); };
    window.addEventListener('scroll', close, true);
    document.addEventListener('keydown', key);
    document.addEventListener('pointerdown', elsewhere);
    // A click can lead to another page or take the row away without a pointer event.
    const gone = window.setInterval(() => { if (!mark.isConnected) close(); }, 300);
    return () => {
      window.removeEventListener('scroll', close, true);
      document.removeEventListener('keydown', key);
      document.removeEventListener('pointerdown', elsewhere);
      window.clearInterval(gone);
    };
  }, [mark]);
  const on = useCallback((content: TipContent): TipHandlers => {
    const follow = (e: PointerEvent<Element>) => setOpen({ content, x: e.clientX, y: e.clientY, mark: e.currentTarget });
    return {
      'data-tip': '',
      onPointerEnter: follow,
      onPointerMove: follow,
      // A finger leaves as soon as it is lifted. Its readout stays until the next touch elsewhere.
      onPointerLeave: (e) => { if (e.pointerType !== 'touch') setOpen(null); },
      onFocus: (e) => {
        if (!e.currentTarget.matches(':focus-visible')) return;
        const box = e.currentTarget.getBoundingClientRect();
        setOpen({ content, x: box.left + Math.min(box.width / 2, 240), y: box.top + box.height / 2, mark: e.currentTarget });
      },
      onBlur: () => setOpen(null),
    };
  }, []);
  // The mark carries the same words as its label or description, so the readout is not announced a second time.
  return { on, tip: open && createPortal(<div className="tip tip-floating" aria-hidden="true" data-testid="tip" style={tipPlace(open.x, open.y, window.innerWidth, window.innerHeight)}><TipBody {...open.content} /></div>, document.body) };
}
