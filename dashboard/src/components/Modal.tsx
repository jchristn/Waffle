import { useEffect, useId, useRef, type ReactNode } from 'react';
import { createPortal } from 'react-dom';
import Icon from './Icon.tsx';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

const FOCUSABLE = 'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';

export interface ModalProps {
  title: string;
  subtitle?: ReactNode;
  /** What the dialog is for, shown on its title. */
  about?: string;
  size?: 'small' | 'medium' | 'large' | 'wizard' | 'full';
  footer?: ReactNode;
  children: ReactNode;
  onClose: () => void;
  role?: 'dialog' | 'alertdialog';
  /** Leave out the close button and ignore Escape and backdrop clicks. For one-time secrets. */
  blocking?: boolean;
  /** Extra class of the backdrop. */
  className?: string;
}

// Open dialogs, topmost last. Only the topmost one answers to the keyboard.
const stack: symbol[] = [];

/** True while a dialog is open. Automatic refresh waits, so it cannot disturb reading or typing. */
export function modalIsOpen(): boolean {
  return stack.length > 0;
}

/** Dialog that traps focus, closes on Escape and backdrop click, and gives focus back when it closes. */
export default function Modal({ title, subtitle, about, size = 'medium', footer, children, onClose, role = 'dialog', blocking = false, className = '' }: ModalProps) {
  const { t } = useText();
  const titleId = useId();
  const panel = useRef<HTMLDivElement>(null);
  const close = useRef(onClose);
  useEffect(() => { close.current = onClose; });

  useEffect(() => {
    const me = Symbol('modal');
    stack.push(me);
    const opener = document.activeElement;
    const onKey = (e: KeyboardEvent) => {
      if (stack.at(-1) !== me) return;
      if (e.key === 'Escape' && !blocking) {
        e.preventDefault();
        close.current();
      } else if (e.key === 'Tab' && panel.current) {
        const nodes = [...panel.current.querySelectorAll<HTMLElement>(FOCUSABLE)].filter((n) => n.offsetParent !== null);
        const first = nodes[0];
        const last = nodes.at(-1);
        if (!first || !last) { e.preventDefault(); return; }
        const inside = panel.current.contains(document.activeElement);
        if (e.shiftKey && (document.activeElement === first || !inside)) { e.preventDefault(); last.focus(); }
        else if (!e.shiftKey && (document.activeElement === last || !inside)) { e.preventDefault(); first.focus(); }
      }
    };
    document.addEventListener('keydown', onKey);
    if (!panel.current?.contains(document.activeElement)) {
      const field = panel.current?.querySelector<HTMLElement>('[data-autofocus], .modal-body form input, .modal-body form select, .modal-body form textarea');
      (field ?? panel.current)?.focus();
    }
    return () => {
      document.removeEventListener('keydown', onKey);
      stack.splice(stack.indexOf(me), 1);
      if (opener instanceof HTMLElement && opener.isConnected) opener.focus();
    };
  }, [blocking]);

  return createPortal(
    <div className={`backdrop ${className}`.trim()} onMouseDown={(e) => { if (e.target === e.currentTarget && !blocking) onClose(); }}>
      <div ref={panel} className={`modal modal-${size}`} role={role} aria-modal="true" aria-labelledby={titleId} tabIndex={-1}>
        <header className="modal-head">
          <div>
            <h2 id={titleId} {...hint(about ?? (typeof subtitle === 'string' && subtitle !== title ? subtitle : t(blocking ? 'hint.dialogBlocking' : 'hint.dialog')), title)}>{title}</h2>
            {subtitle && <div className="muted small">{subtitle}</div>}
          </div>
          {!blocking && <button type="button" className="icon-btn" onClick={onClose} aria-label={t('common.close')} data-hint={t('hint.close')}><Icon name="close" /></button>}
        </header>
        <div className="modal-body">{children}</div>
        {footer && <footer className="modal-foot">{footer}</footer>}
      </div>
    </div>,
    document.body,
  );
}
