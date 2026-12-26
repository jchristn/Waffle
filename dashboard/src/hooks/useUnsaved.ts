import { useCallback, useEffect, useRef } from 'react';

/** Forms on screen with input that is not saved, one mark for each. */
const open = new Set<symbol>();

/** Whether anything on screen would be lost. */
export function hasUnsaved(): boolean {
  return open.size > 0;
}

/** The person gave the input up. Its page may stay on screen for another moment, and must not ask again. */
export function dropUnsaved(): void {
  open.clear();
}

/**
 * Says that this component has input that is not saved. While it has, leaving the page, closing the tab, another tenant and
 * signing out ask first. The returned function lets the form go: call it with true just before the input is sent and its page
 * is left, and with false when sending failed.
 */
export function useUnsaved(dirty: boolean): (done: boolean) => void {
  const mark = useRef(Symbol('form'));
  const latest = useRef(dirty);
  useEffect(() => {
    const me = mark.current;
    latest.current = dirty;
    if (!dirty) return undefined;
    open.add(me);
    return () => { open.delete(me); };
  }, [dirty]);
  return useCallback((done: boolean) => { if (done) open.delete(mark.current); else if (latest.current) open.add(mark.current); }, []);
}
