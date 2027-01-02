import { useCallback, useEffect, useLayoutEffect, useRef, useState, type CSSProperties, type KeyboardEvent, type RefObject } from 'react';

export interface Menu {
  open: boolean;
  trigger: RefObject<HTMLButtonElement | null>;
  menu: RefObject<HTMLDivElement | null>;
  style: CSSProperties;
  toggle: () => void;
  close: (focusTrigger?: boolean) => void;
  onKeyDown: (e: KeyboardEvent) => void;
}

const EDGE = 8;

/** A menu that stays hidden until its button is pressed. It is drawn above everything, so a scrolling table cannot clip it. Arrow keys move, Escape closes. Without a width the menu is as wide as its entries. */
export function useMenu(width: number | null, entries: number): Menu {
  const [place, setPlace] = useState<{ top: number; left: number } | null>(null);
  const trigger = useRef<HTMLButtonElement>(null);
  const menu = useRef<HTMLDivElement>(null);
  const open = place !== null;

  const show = useCallback(() => {
    const box = trigger.current?.getBoundingClientRect();
    if (!box) return;
    // Its size is known once it is drawn, and then it is placed again before anybody sees it.
    const drawn = menu.current?.getBoundingClientRect();
    const wide = width ?? drawn?.width ?? 0;
    const height = width === null && drawn ? drawn.height : Math.min(entries * 34 + 10, window.innerHeight * 0.7);
    const rtl = document.documentElement.dir === 'rtl';
    const left = Math.max(EDGE, Math.min(rtl ? box.left : box.right - wide, window.innerWidth - wide - EDGE));
    const below = box.bottom + 4;
    setPlace({ left, top: below + height > window.innerHeight - EDGE ? Math.max(EDGE, box.top - height - 4) : below });
  }, [entries, width]);

  const close = useCallback((focusTrigger = true) => {
    setPlace(null);
    if (focusTrigger) trigger.current?.focus();
  }, []);

  useLayoutEffect(() => { if (open && width === null) show(); }, [open, width, show]);

  useLayoutEffect(() => {
    if (open) (menu.current?.querySelector<HTMLElement>('button:not([disabled]):not([aria-disabled="true"])') ?? menu.current?.querySelector<HTMLElement>('button:not([disabled])'))?.focus();
  }, [open]);

  useEffect(() => {
    if (!open) return undefined;
    const outside = (e: Event) => {
      if (e.target instanceof Node && (menu.current?.contains(e.target) || trigger.current?.contains(e.target))) return;
      setPlace(null);
    };
    const leave = () => setPlace(null);
    // Hiding a column can move the page under an open menu, so the menu goes with its button until that is out of view.
    const follow = (e: Event) => {
      if (e.target instanceof Node && menu.current?.contains(e.target)) return;
      const box = trigger.current?.getBoundingClientRect();
      if (!box || box.bottom < 0 || box.top > window.innerHeight) setPlace(null); else show();
    };
    document.addEventListener('pointerdown', outside);
    window.addEventListener('scroll', follow, true);
    window.addEventListener('resize', leave);
    return () => {
      document.removeEventListener('pointerdown', outside);
      window.removeEventListener('scroll', follow, true);
      window.removeEventListener('resize', leave);
    };
  }, [open, show]);

  const onKeyDown = (e: KeyboardEvent) => {
    const items = [...(menu.current?.querySelectorAll<HTMLElement>('button:not([disabled])') ?? [])];
    const at = items.indexOf(document.activeElement as HTMLElement);
    const to = { ArrowDown: (at + 1) % items.length, ArrowUp: (at - 1 + items.length) % items.length, Home: 0, End: items.length - 1 }[e.key];
    if (e.key === 'Escape' || e.key === 'Tab') { e.preventDefault(); e.stopPropagation(); close(); }
    else if (to !== undefined) { e.preventDefault(); items[to]?.focus(); }
  };

  return { open, trigger, menu, style: { top: place?.top, left: place?.left, width: width ?? undefined }, toggle: () => (open ? setPlace(null) : show()), close, onKeyDown };
}
