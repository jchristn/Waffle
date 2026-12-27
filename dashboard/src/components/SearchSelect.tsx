import { useEffect, useId, useRef, useState, type KeyboardEvent, type ReactNode } from 'react';
import Icon from './Icon.tsx';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';

export interface SearchOption {
  key: string;
  /** Heading above the entry. Entries of one group stand together. */
  group?: string;
  /** What a search looks through. */
  text: string;
  show: ReactNode;
}

const PAGE = 8;

/** A dropdown over the whole width that opens a list with a search. For more entries than a plain select can show. */
export default function SearchSelect({ label, help, placeholder, options, value, onPick }: { label: string; /** What the choice is for. */ help?: string; placeholder: string; options: readonly SearchOption[]; /** Key of the chosen entry. */ value: string; onPick: (key: string) => void }) {
  const { t } = useText();
  const id = useId();
  const box = useRef<HTMLDivElement>(null);
  const button = useRef<HTMLButtonElement>(null);
  const list = useRef<HTMLDivElement>(null);
  const [open, setOpen] = useState(false);
  const [search, setSearch] = useState('');
  const [at, setAt] = useState(0);
  const words = search.toLowerCase().split(/\s+/).filter((w) => w !== '');
  const found = options.filter((o) => words.every((w) => `${o.text} ${o.group ?? ''}`.toLowerCase().includes(w)));
  const active = Math.min(at, found.length - 1);
  const groups = [...new Set(found.map((o) => o.group ?? ''))];
  const chosen = options.find((o) => o.key === value);

  useEffect(() => {
    if (!open) return undefined;
    const outside = (e: Event) => { if (e.target instanceof Node && !box.current?.contains(e.target)) setOpen(false); };
    document.addEventListener('pointerdown', outside);
    return () => document.removeEventListener('pointerdown', outside);
  }, [open]);
  useEffect(() => { if (open) list.current?.querySelector('[aria-selected="true"]')?.scrollIntoView?.({ block: 'nearest' }); }, [open, active, search]);

  const show = () => { setSearch(''); setAt(Math.max(0, options.findIndex((o) => o.key === value))); setOpen(true); };
  const close = () => { setOpen(false); button.current?.focus(); };
  const pick = (key: string) => { onPick(key); close(); };
  const onKey = (e: KeyboardEvent) => {
    const to = { ArrowDown: active + 1, ArrowUp: active - 1, PageDown: active + PAGE, PageUp: active - PAGE }[e.key];
    if (to !== undefined) { e.preventDefault(); setAt(Math.max(0, Math.min(found.length - 1, to))); }
    else if (e.key === 'Enter') { e.preventDefault(); const o = found[active]; if (o) pick(o.key); }
    else if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); close(); }
    else if (e.key === 'Tab') setOpen(false);
  };
  const about = hint([help, t('hint.searchSelect')].filter(Boolean).join('\n'), label);
  return (
    <div ref={box} className="search-select">
      <span id={`${id}-label`} className="search-select-label" {...about}>{label}</span>
      <button ref={button} type="button" className="search-select-button" {...about} aria-haspopup="listbox" aria-expanded={open} aria-labelledby={`${id}-label ${id}-value`} onClick={() => (open ? setOpen(false) : show())}>
        <span id={`${id}-value`} className="search-select-value">{chosen ? chosen.show : <span className="muted">{placeholder}</span>}</span><Icon name="down" size={14} />
      </button>
      {open && (
        <div className="search-select-list">
          <input
            type="text" role="combobox" {...hint(t('hint.searchList'), t('table.search'))} autoFocus autoComplete="off" spellCheck={false} maxLength={200} aria-label={t('table.search')} placeholder={t('table.search')} aria-expanded="true" aria-controls={`${id}-list`} aria-autocomplete="list"
            aria-activedescendant={active >= 0 ? `${id}-${active}` : undefined} value={search} onChange={(e) => { setSearch(e.target.value); setAt(0); }} onKeyDown={onKey}
          />
          <div ref={list} id={`${id}-list`} role="listbox" aria-label={label} tabIndex={-1}>
            {groups.map((g, n) => (
              <div key={g} role="group" aria-labelledby={g === '' ? undefined : `${id}-group-${n}`}>
                {g !== '' && <div id={`${id}-group-${n}`} className="search-select-group">{g}</div>}
                {found.map((o, i) => ((o.group ?? '') !== g ? null : (
                  // The input keeps the focus, and its keys reach every entry.
                  <div key={o.key} id={`${id}-${i}`} role="option" aria-selected={i === active} className="search-select-option" onMouseDown={(e) => e.preventDefault()} onClick={() => pick(o.key)}>{o.show}</div>
                )))}
              </div>
            ))}
          </div>
          {found.length === 0 && <p className="muted small" role="status">{t('table.noMatches')}</p>}
        </div>
      )}
    </div>
  );
}
