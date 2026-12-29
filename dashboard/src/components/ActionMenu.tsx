import { createPortal } from 'react-dom';
import Icon, { type IconName } from './Icon.tsx';
import { useMenu } from '../hooks/useMenu.ts';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

export interface Action {
  label: string;
  /** What the action does. */
  hint: string;
  icon?: IconName;
  danger?: boolean;
  disabled?: boolean;
  /** Why the action is not possible. The item stays reachable by keyboard, so that the reason can be read. */
  reason?: string;
  /** Shown as a button of its own beside the menu of a row, for what people look for most. */
  quick?: boolean;
  onSelect: () => void;
}

const WIDTH = 210;

/** Row menu drawn above everything, so a scrolling table cannot clip it. Arrow keys move, Escape closes. */
export default function ActionMenu({ actions, name }: { actions: readonly Action[]; name: string }) {
  const { t } = useText();
  const { open, trigger, menu, style, toggle, close, onKeyDown } = useMenu(WIDTH, actions.length);
  if (actions.length === 0) return null;
  const title = t('table.actionsFor', { name });
  return (
    <>
      <button ref={trigger} type="button" className="icon-btn icon-btn-sm" aria-haspopup="menu" aria-expanded={open} aria-label={title} {...hint(t('hint.rowActions'), title)} onClick={toggle}>
        <Icon name="more" />
      </button>
      {open && createPortal(
        <div ref={menu} className="menu" role="menu" tabIndex={-1} aria-label={title} style={style} onKeyDown={onKeyDown}>
          {actions.map((a) => (
            <button key={a.label} type="button" role="menuitem" {...hint(a.hint, a.label)} disabled={a.disabled && !a.reason} aria-disabled={a.reason ? true : undefined} className={a.danger ? 'menu-item menu-danger' : 'menu-item'} onClick={() => { if (a.reason) return; close(); a.onSelect(); }}>
              {a.icon && <Icon name={a.icon} size={14} />}<span>{a.label}{a.reason && <span className="menu-reason">{a.reason}</span>}</span>
            </button>
          ))}
        </div>,
        document.body,
      )}
    </>
  );
}
