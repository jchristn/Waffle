import { useCallback, useEffect, useLayoutEffect, useRef, useState, type KeyboardEvent } from 'react';
import { createPortal } from 'react-dom';
import Icon, { type IconName } from './Icon.tsx';
import { useText } from '../i18n/useText.ts';

export interface Action {
  label: string;
  icon?: IconName;
  danger?: boolean;
  disabled?: boolean;
  /** Why the action is not possible. The item stays reachable by keyboard, so that the reason can be read. */
  reason?: string;
  onSelect: () => void;
}

const WIDTH = 210;

/** Row menu drawn above everything, so a scrolling table cannot clip it. Arrow keys move, Escape closes. */
export default function ActionMenu({ actions, name }: { actions: readonly Action[]; name: string }) {
  const { t } = useText();
  const [place, setPlace] = useState<{ top: number; left: number } | null>(null);
  const trigger = useRef<HTMLButtonElement>(null);
  const menu = useRef<HTMLDivElement>(null);
  const open = place !== null;

  const position = useCallback(() => {
    const box = trigger.current?.getBoundingClientRect();
    if (!box) return;
    const height = menu.current?.offsetHeight ?? actions.length * 34 + 10;
    const rtl = document.documentElement.dir === 'rtl';
    const left = Math.max(8, Math.min(rtl ? box.left : box.right - WIDTH, window.innerWidth - WIDTH - 8));
    const below = box.bottom + 4;
    setPlace({ left, top: below + height > window.innerHeight - 8 ? Math.max(8, box.top - height - 4) : below });
  }, [actions.length]);

  useLayoutEffect(() => {
    if (open) menu.current?.querySelector<HTMLElement>('button:not([disabled])')?.focus();
  }, [open]);

  useEffect(() => {
    if (!open) return undefined;
    const outside = (e: Event) => {
      if (e.target instanceof Node && (menu.current?.contains(e.target) || trigger.current?.contains(e.target))) return;
      setPlace(null);
    };
    const leave = () => setPlace(null);
    document.addEventListener('pointerdown', outside);
    window.addEventListener('scroll', outside, true);
    window.addEventListener('resize', leave);
    return () => {
      document.removeEventListener('pointerdown', outside);
      window.removeEventListener('scroll', outside, true);
      window.removeEventListener('resize', leave);
    };
  }, [open]);

  const onKey = (e: KeyboardEvent) => {
    const items = [...(menu.current?.querySelectorAll<HTMLElement>('button:not([disabled])') ?? [])];
    const at = items.indexOf(document.activeElement as HTMLElement);
    if (e.key === 'Escape' || e.key === 'Tab') { e.preventDefault(); e.stopPropagation(); setPlace(null); trigger.current?.focus(); }
    else if (e.key === 'ArrowDown') { e.preventDefault(); items[(at + 1) % items.length]?.focus(); }
    else if (e.key === 'ArrowUp') { e.preventDefault(); items[(at - 1 + items.length) % items.length]?.focus(); }
  };

  if (actions.length === 0) return null;
  const title = t('table.actionsFor', { name });
  return (
    <>
      <button ref={trigger} type="button" className="icon-btn icon-btn-sm" aria-haspopup="menu" aria-expanded={open} aria-label={title} title={title} onClick={() => (open ? setPlace(null) : position())}>
        <Icon name="more" />
      </button>
      {place && createPortal(
        <div ref={menu} className="menu" role="menu" tabIndex={-1} aria-label={title} style={{ top: place.top, left: place.left, width: WIDTH }} onKeyDown={onKey}>
          {actions.map((a) => (
            <button key={a.label} type="button" role="menuitem" disabled={a.disabled && !a.reason} aria-disabled={a.reason ? true : undefined} className={a.danger ? 'menu-item menu-danger' : 'menu-item'} onClick={() => { if (a.reason) return; setPlace(null); trigger.current?.focus(); a.onSelect(); }}>
              {a.icon && <Icon name={a.icon} size={14} />}<span>{a.label}{a.reason && <span className="menu-reason">{a.reason}</span>}</span>
            </button>
          ))}
        </div>,
        document.body,
      )}
    </>
  );
}
