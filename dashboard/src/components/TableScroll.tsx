import { useRef, type ReactNode } from 'react';
import { useCover } from '../hooks/useCover.ts';

/** Box of a table that can be wider than the page. It scrolls with the keyboard too, and never shows a part of a number. */
export default function TableScroll({ label, className = '', children }: { label: string; className?: string; children: ReactNode }) {
  const box = useRef<HTMLDivElement>(null);
  const cover = useCover(box);
  return <div ref={box} className={`table-scroll ${className}`.trim()} onScroll={cover} tabIndex={0} role="region" aria-label={label}>{children}</div>;
}
