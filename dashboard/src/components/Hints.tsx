import { useEffect, useLayoutEffect, useRef, useState } from 'react';
import { createPortal } from 'react-dom';

const ID = 'waffle-hint', WAIT_MS = 300, SOON_MS = 600, EDGE = 8, GAP = 7;

interface Shown { mark: HTMLElement; /** The element that has the focus or is under the pointer, which the text describes. */ owner: HTMLElement; title: string; text: string; /** Whether `x` is the right edge of the text, for a language from right to left. */ rtl: boolean; x: number; top: number; bottom: number }

/** The closest element around a point of the page that explains itself. A mark of a chart has a readout, and two texts would cover each other. */
const explained = (target: EventTarget | null): HTMLElement | null => (target instanceof Element && !target.closest('[data-tip]') ? target.closest<HTMLElement>('[data-hint]:not([data-hint=""])') : null);

/** Whether the explanation around a control is about the control, such as that of a label or of a heading that sorts. */
const speaksFor = (mark: HTMLElement, control: EventTarget | null): boolean => mark === control || mark.matches('label, th, td');

function describe(mark: HTMLElement, pointer: { x: number; y: number } | null, owner = mark): Shown {
  const box = (pointer ? mark : owner).getBoundingClientRect(), tall = box.height > 120, rtl = getComputedStyle(mark).direction === 'rtl';
  // Beside a large element the text follows the pointer; otherwise it stands below or above and covers nothing.
  return { mark, owner, rtl, title: mark.dataset.hintTitle ?? '', text: mark.dataset.hint ?? '', x: pointer && box.width > 160 ? pointer.x : rtl ? box.right : box.left, top: tall && pointer ? pointer.y - 8 : box.top, bottom: tall && pointer ? pointer.y + 12 : box.bottom };
}

/**
 * Explanations of everything that has `data-hint`: after a moment under the pointer, or at once on keyboard focus.
 * One for the whole page, so that it looks the same everywhere and no table or dialog can cut it off.
 */
export default function Hints() {
  const [shown, setShown] = useState<Shown | null>(null);
  const [place, setPlace] = useState<{ left: number; top: number } | null>(null);
  const box = useRef<HTMLDivElement>(null);
  const mark = shown?.mark ?? null, owner = shown?.owner ?? null;

  useEffect(() => {
    let timer = 0, over: HTMLElement | null = null, closedAt = 0, pressedAt = 0, open = false, focused: HTMLElement | null = null;
    const close = () => { window.clearTimeout(timer); if (open) closedAt = Date.now(); open = false; focused = null; setShown(null); };
    const show = (next: HTMLElement, pointer: { x: number; y: number } | null) => { if (next.isConnected) { open = true; setShown(describe(next, pointer)); } };
    const enter = (e: PointerEvent) => {
      const next = explained(e.target);
      if (next === over) return;
      over = next;
      const soon = open || Date.now() - closedAt < SOON_MS;
      close();
      if (!next) return;
      const at = { x: e.clientX, y: e.clientY };
      if (soon) show(next, at); else timer = window.setTimeout(() => show(next, at), WAIT_MS);
    };
    // A finger taps to act. What does nothing on its own explains itself on a tap.
    const press = (e: PointerEvent) => {
      pressedAt = Date.now();
      close();
      // What the click opens under the pointer waits its moment again.
      closedAt = 0;
      const next = explained(e.target);
      if (e.pointerType === 'touch' && next && !next.closest('a, button, input, select, textarea, summary, label')) show(next, { x: e.clientX, y: e.clientY });
    };
    const focus = (e: FocusEvent) => {
      const next = explained(e.target);
      // A click also gives focus, and then the text would cover what the person is about to use.
      if (!next || !(e.target instanceof HTMLElement) || !speaksFor(next, e.target) || !e.target.matches(':focus-visible') || Date.now() - pressedAt <= SOON_MS) return;
      close();
      open = true;
      focused = e.target;
      setShown(describe(next, null, e.target));
    };
    // The keyboard moves what it reaches into view, and the text goes along. A pointer is over something else after scrolling.
    const scroll = () => {
      const next = focused && explained(focused), edge = focused?.getBoundingClientRect();
      if (focused && next && edge && edge.bottom > 0 && edge.top < window.innerHeight) setShown(describe(next, null, focused)); else close();
    };
    const leave = () => { over = null; close(); };
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape' || e.target instanceof HTMLInputElement || e.target instanceof HTMLTextAreaElement) close(); };
    document.addEventListener('pointerover', enter);
    document.addEventListener('pointerdown', press, true);
    document.addEventListener('focusin', focus);
    document.addEventListener('focusout', close);
    document.addEventListener('keydown', key, true);
    document.documentElement.addEventListener('pointerleave', leave);
    window.addEventListener('scroll', scroll, true);
    return () => {
      window.clearTimeout(timer);
      document.removeEventListener('pointerover', enter);
      document.removeEventListener('pointerdown', press, true);
      document.removeEventListener('focusin', focus);
      document.removeEventListener('focusout', close);
      document.removeEventListener('keydown', key, true);
      document.documentElement.removeEventListener('pointerleave', leave);
      window.removeEventListener('scroll', scroll, true);
    };
  }, []);

  // Read aloud after the name of the control, next to a help text or problem that it may have already.
  useEffect(() => {
    if (!mark || !owner) return undefined;
    const ids = () => (owner.getAttribute('aria-describedby') ?? '').split(' ').filter((x) => x !== '' && x !== ID);
    owner.setAttribute('aria-describedby', [...ids(), ID].join(' '));
    // The element can go away without an event, such as a row that is loaded again.
    const gone = window.setInterval(() => { if (!mark.isConnected) setShown(null); }, 300);
    return () => {
      window.clearInterval(gone);
      const others = ids().join(' ');
      if (others) owner.setAttribute('aria-describedby', others); else owner.removeAttribute('aria-describedby');
    };
  }, [mark, owner]);

  useLayoutEffect(() => {
    if (!shown || !box.current) { setPlace(null); return; }
    const { width, height } = box.current.getBoundingClientRect(), page = document.documentElement;
    const left = Math.max(EDGE, Math.min(shown.rtl ? shown.x - width : shown.x, page.clientWidth - width - EDGE));
    const below = shown.bottom + GAP, above = shown.top - GAP - height;
    const top = below + height <= window.innerHeight - EDGE || above < EDGE ? below : above;
    setPlace({ left, top: Math.max(EDGE, Math.min(top, window.innerHeight - height - EDGE)) });
  }, [shown]);

  if (!shown) return null;
  return createPortal(
    <div ref={box} id={ID} role="tooltip" className="hint" data-testid="hint" style={place ?? { left: 0, top: 0, visibility: 'hidden' }}>
      {shown.title && <strong className="hint-title">{shown.title}</strong>}
      <span className="hint-text">{shown.text}</span>
    </div>,
    document.body,
  );
}
