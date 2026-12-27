import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { hint } from '../i18n/hints.ts';

/** One number with its name. With `to` it leads to the records behind it. */
export default function Tile({ label, hint: help, value, note, to }: { label: string; /** What the number is and how it comes about. For a shortened number, the exact one too. */ hint: string; value: ReactNode; note?: ReactNode; to?: string }) {
  const body = <><span className="tile-label">{label}</span><span className="tile-value num">{value}</span>{note && <span className="tile-note">{note}</span>}</>;
  return to ? <Link className="tile" to={to} {...hint(help, label)}>{body}</Link> : <div className="tile" {...hint(help, label)}>{body}</div>;
}
