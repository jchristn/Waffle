import { useCallback, useEffect, type RefObject } from 'react';

/** The space at the end of a cell that may be hidden without hiding its text. */
const PADDING = 10;
/** Wider columns hold sentences and names. Without them a large part of the table would be empty. */
const WIDEST_TEXT = 220;
/** Marks the cells of a column whose text would only be seen in part, see components.css. */
const CUT = 'data-cut';

/** The cells of a column, without the rows that only keep the space of rows that are not drawn. */
function cellsOf(table: HTMLTableElement, column: number): HTMLElement[] {
  return Array.from(table.tBodies).flatMap((b) => Array.from(b.rows)).filter((r) => r.getAttribute('aria-hidden') !== 'true').map((r) => r.cells[column]).filter((c) => c !== undefined);
}

/** Whether an edge goes through a text of the cell. Outside numeric columns only texts with a digit count: a part of a word does not read as another word. */
function isCut(cell: HTMLElement, edge: number, numeric: boolean): boolean {
  const texts = document.createTreeWalker(cell, NodeFilter.SHOW_TEXT), range = document.createRange();
  for (let node = texts.nextNode(); node; node = texts.nextNode()) {
    if (!(numeric ? /\S/u : /\p{Nd}/u).test(node.textContent ?? '') || node.parentElement?.closest('.sr-only')) continue;
    range.selectNodeContents(node);
    if (Array.from(range.getClientRects()).some((r) => r.left < edge - 0.5 && r.right > edge + 0.5)) return true;
  }
  return false;
}

/** The texts to hide at one edge: of the column that the edge goes through, when one of its values would be cut. */
function cutAt(table: HTMLTableElement, heads: readonly HTMLElement[], edge: number, numbers: boolean): HTMLElement[] {
  const column = heads.findIndex((h) => { const b = h.getBoundingClientRect(); return b.left < edge - 0.5 && b.right > edge + 0.5; });
  const head = heads[column];
  if (!head || head.classList.contains('cell-actions')) return [];
  const cells = cellsOf(table, column);
  const numeric = head.classList.contains('end') || cells.some((c) => c.classList.contains('num'));
  // The name of a row stays, because without it nobody knows what the other cells belong to.
  if (numeric ? !numbers : head.offsetWidth > WIDEST_TEXT || cells.some((c) => c.querySelector('.btn-link'))) return [];
  return cells.some((c) => isCut(c, edge, numeric)) ? cells : [];
}

/**
 * Hides numbers and times that would be seen only in part in a table that is scrolled sideways, because a part of a number
 * reads as another number: `80% - 82%` as `- 82%`. Beside the fixed column with the menus, that column grows over the whole
 * cell (`--cover` in components.css). At the edges of the box the texts of the column disappear. Screen readers still read them.
 * Returns the function to call when the table was scrolled.
 */
export function useCover(scroller: RefObject<HTMLDivElement | null>, enabled = true): () => void {
  const measure = useCallback(() => {
    const box = scroller.current;
    if (!box) return;
    const table = enabled ? box.querySelector('table') : null;
    const heads = Array.from(table?.tHead?.rows[0]?.cells ?? []);
    const fixed = heads.find((h) => h.classList.contains('cell-actions'));
    const rtl = getComputedStyle(box).direction === 'rtl';
    let cover = 0, more = false;
    if (fixed) {
      const edge = fixed.getBoundingClientRect();
      for (const head of heads.filter((h) => h !== fixed)) {
        const cell = head.getBoundingClientRect();
        const hidden = rtl ? edge.right - cell.left : cell.right - edge.left;
        const shown = cell.width - hidden;
        if (hidden > 1) more = true;
        if (head.classList.contains('end') && hidden > PADDING && shown > 0) cover = Math.max(cover, Math.ceil(shown));
      }
    }
    box.style.setProperty('--cover', `${cover}px`);
    box.style.setProperty('--cover-line', more ? '1px' : '0px');

    const cut = new Set<HTMLElement>();
    if (table) {
      const left = box.getBoundingClientRect().left + box.clientLeft, right = left + box.clientWidth, menu = fixed?.getBoundingClientRect();
      const end = menu ? (rtl ? menu.right : menu.left) : rtl ? left : right;
      for (const cell of cutAt(table, heads, rtl ? right : left, true)) cut.add(cell);
      for (const cell of cutAt(table, heads, end, !fixed)) cut.add(cell);
    }
    for (const cell of Array.from(box.querySelectorAll<HTMLElement>(`[${CUT}]`))) if (!cut.has(cell)) cell.removeAttribute(CUT);
    for (const cell of cut) cell.setAttribute(CUT, '');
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
