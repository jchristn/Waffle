import { useCallback, useState } from 'react';

/** Content width of an element, kept current. Charts draw in real pixels, so their text stays readable. */
export function useWidth(initial = 640): [(node: HTMLElement | null) => (() => void) | undefined, number] {
  const [width, setWidth] = useState(initial);
  const ref = useCallback((node: HTMLElement | null) => {
    if (!node) return undefined;
    const measure = () => { const w = Math.floor(node.clientWidth); if (w > 0) setWidth(w); };
    measure();
    if (typeof ResizeObserver === 'undefined') return undefined;
    const observer = new ResizeObserver(measure);
    observer.observe(node);
    return () => observer.disconnect();
  }, []);
  return [ref, width];
}
