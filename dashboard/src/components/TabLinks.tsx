import { useEffect, useRef } from 'react';
import { Link } from 'react-router-dom';
import { hint } from '../i18n/hints.ts';

/** Tabs that are links. On narrow screens the row scrolls, so the open tab is moved into view. */
export default function TabLinks({ name, active, tabs }: { name: string; active: string; tabs: readonly { key: string; to: string; label: string; /** What the tab shows. */ hint: string }[] }) {
  const box = useRef<HTMLElement>(null);
  useEffect(() => {
    const nav = box.current;
    const link = nav?.querySelector<HTMLElement>('[aria-current="page"]');
    // Scrolls only the row. scrollIntoView would also move the page.
    if (nav && link) { const a = nav.getBoundingClientRect(), b = link.getBoundingClientRect(); nav.scrollLeft += b.left + b.width / 2 - a.left - a.width / 2; }
  }, [active]);
  return <nav ref={box} className="tabs" aria-label={name}>{tabs.map((x) => <Link key={x.key} to={x.to} {...hint(x.hint, x.label)} aria-current={x.key === active ? 'page' : undefined}>{x.label}</Link>)}</nav>;
}
