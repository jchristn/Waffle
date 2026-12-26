import { useCallback, useEffect, type RefObject } from 'react';

/** The space at the end of a cell that may be hidden without hiding its text. */
const PADDING = 10;

/**
 * Hides a number that stands partly under the fixed column of a table, because a part of a number reads as another number.
 * The fixed column grows over the whole cell (`--cover` in components.css) until the table is scrolled.
 * Returns the function to call when the table was scrolled.
 */
export function useCover(scroller: RefObject<HTMLDivElement | null>, enabled: boolean): () => void {
  const measure = useCallback(() => {
    const box = scroller.current;
    if (!box) return;
    const fixed = enabled ? box.querySelector<HTMLElement>('thead .cell-actions') : null;
    let cover = 0, more = false;
    if (fixed) {
      const rtl = getComputedStyle(box).direction === 'rtl';
      const edge = fixed.getBoundingClientRect();
      for (const head of Array.from(box.querySelectorAll<HTMLElement>('thead th:not(.cell-actions)'))) {
        const cell = head.getBoundingClientRect();
        const hidden = rtl ? edge.right - cell.left : cell.right - edge.left;
        const shown = cell.width - hidden;
        if (hidden > 1) more = true;
        if (head.classList.contains('end') && hidden > PADDING && shown > 0) cover = Math.max(cover, Math.ceil(shown));
      }
    }
    box.style.setProperty('--cover', `${cover}px`);
    box.style.setProperty('--cover-line', more ? '1px' : '0px');
  }, [scroller, enabled]);

  // Every drawing can change the widths of the columns.
  useEffect(measure);
  useEffect(() => {
    window.addEventListener('resize', measure);
    const table = scroller.current?.querySelector('table');
    const observer = typeof ResizeObserver === 'undefined' || !table ? null : new ResizeObserver(measure);
    if (table) observer?.observe(table);
    if (scroller.current) observer?.observe(scroller.current);
    // Only for the keyboard: a table that moves between press and release of a mouse button would lose the click.
    // What gets the focus must not stay under the fixed column. Its own menu never moves the table, because a scroll closes a menu.
    const box = scroller.current;
    const reveal = (e: FocusEvent) => {
      const fixed = enabled ? box?.querySelector('thead .cell-actions') : null;
      if (!box || !fixed || !(e.target instanceof Element) || e.target.closest('.cell-actions') || !e.target.matches(':focus-visible')) return;
      const target = e.target.getBoundingClientRect(), edge = fixed.getBoundingClientRect();
      if (getComputedStyle(box).direction === 'rtl') box.scrollLeft -= Math.max(0, edge.right + PADDING - target.left);
      else box.scrollLeft += Math.max(0, target.right + PADDING - edge.left);
    };
    box?.addEventListener('focusin', reveal);
    return () => { window.removeEventListener('resize', measure); box?.removeEventListener('focusin', reveal); observer?.disconnect(); };
  });
  return measure;
}
