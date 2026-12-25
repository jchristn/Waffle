import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';

/** One number with its name. With `to` it leads to the records behind it. */
export default function Tile({ label, value, note, to }: { label: string; value: ReactNode; note?: ReactNode; to?: string }) {
  const body = <><span className="tile-label">{label}</span><span className="tile-value num">{value}</span>{note && <span className="tile-note">{note}</span>}</>;
  return to ? <Link className="tile" to={to}>{body}</Link> : <div className="tile">{body}</div>;
}
