import { useEffect, useId, useRef, useState, type KeyboardEvent, type ReactNode } from 'react';
import Icon from './Icon.tsx';
import { Notice } from './States.tsx';
import { isAbort, toApiError, type ApiError } from '../api/errors.ts';
import type { SubjectModelsRequest } from '../api/types.ts';
import { useSession } from '../context/SessionContext.tsx';
import { hint } from '../i18n/hints.ts';
import { useText } from '../i18n/useText.ts';
import { dockerAddress, privateHost } from '../utils/address.ts';
import { errorText } from '../utils/errorText.ts';

interface Answer {
  /** What was asked. An answer to another question is never shown. */
  question: string;
  ids: string[] | null;
  total: number;
  error: ApiError | null;
}

/**
 * The input of a model name with a button that asks the endpoint for its models and a list to choose from. Typing a name
 * stays possible at any time.
 */
export default function ModelPicker({ children, inputId, request, problem, tenantId, value, inContainer = () => false, onPick }: {
  children: ReactNode; inputId: string;
  /** How to reach the endpoint. */
  request: SubjectModelsRequest;
  /** Why the endpoint cannot be asked yet. */
  problem: string | null;
  tenantId?: string | null; value: string;
  /** Whether the server runs in a container. */
  inContainer?: () => boolean; onPick: (model: string) => void;
}) {
  const { t } = useText();
  const { api } = useSession();
  const id = useId();
  const button = useRef<HTMLButtonElement>(null);
  const search = useRef<HTMLInputElement>(null);
  const list = useRef<HTMLUListElement>(null);
  const control = useRef<AbortController | null>(null);
  const [answer, setAnswer] = useState<Answer | null>(null);
  const [filter, setFilter] = useState('');
  const [at, setAt] = useState(0);

  const question = JSON.stringify([request, tenantId ?? '']);
  // Another address, style or key makes the list of the old one wrong, and its answer may still be on the way.
  useEffect(() => () => { control.current?.abort(); setAnswer(null); }, [question]);

  const current = answer?.question === question ? answer : null;
  const loading = current !== null && current.ids === null && current.error === null;
  const ids = current?.ids ?? null;
  const open = ids !== null && ids.length > 0;
  const words = filter.trim().toLowerCase().split(/\s+/);
  const found = (ids ?? []).filter((m) => words.every((w) => m.toLowerCase().includes(w)));
  const active = Math.min(at, found.length - 1);

  const ask = async () => {
    if (loading || problem) return;
    const mine = new AbortController();
    control.current?.abort();
    control.current = mine;
    setFilter('');
    setAnswer({ question, ids: null, total: 0, error: null });
    try {
      const page = await api.endpointModels(request, tenantId, mine.signal);
      if (mine.signal.aborted) return;
      const names = page.objects.map((m) => m.id);
      setAt(Math.max(0, names.indexOf(value.trim())));
      setAnswer({ question, ids: names, total: page.totalRecords, error: null });
    } catch (e) {
      if (!mine.signal.aborted && !isAbort(e)) setAnswer({ question, ids: null, total: 0, error: toApiError(e) });
    }
  };
  // The person who pressed the button goes on in the list. Someone who went on typing elsewhere is left alone.
  useEffect(() => {
    if (!open || document.activeElement !== button.current) return;
    search.current?.focus();
    search.current?.parentElement?.scrollIntoView?.({ block: 'nearest' });
  }, [open]);
  useEffect(() => { if (open) list.current?.querySelector('[aria-selected="true"]')?.scrollIntoView?.({ block: 'nearest' }); }, [open, active, filter]);

  const close = () => { setAnswer(null); button.current?.focus(); };
  const pick = (model: string) => {
    onPick(model);
    setAnswer(null);
    document.getElementById(inputId)?.focus();
  };
  const onKey = (e: KeyboardEvent) => {
    const to = { ArrowDown: active + 1, ArrowUp: active - 1, PageDown: active + 8, PageUp: active - 8 }[e.key];
    if (to !== undefined) { e.preventDefault(); setAt(Math.max(0, Math.min(found.length - 1, to))); }
    // Enter would send the form around the list, and Escape would close the dialog with it.
    else if (e.key === 'Enter') { e.preventDefault(); const model = found[active]; if (model !== undefined) pick(model); }
    else if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); close(); }
  };

  const docker = current?.error?.code === 'endpointFailed' && current.error.parameters.reason === 'unreachable' && !request.runnerOnly ? dockerAddress(request.endpoint) : null;
  const failed = current?.error?.code === 'endpointFailed' && ['unreachable', 'timedOut'].includes(String(current.error.parameters.reason)) && !request.runnerOnly;
  // A Docker network with the same addresses hides computers of the local network from the container.
  const hidden = failed && inContainer() ? privateHost(request.endpoint) : null;
  return (
    <div className="model-picker">
      <div className="with-button">
        {children}
        <button ref={button} type="button" className="btn" {...hint(problem ?? t('hint.listModels'), t('subject.models'))} disabled={problem !== null} aria-disabled={loading || undefined} aria-busy={loading || undefined} aria-expanded={open} aria-controls={open ? `${id}-list` : undefined} aria-describedby={problem ? `${id}-problem` : undefined} onClick={() => (open ? close() : void ask())}>
          {loading ? <span className="spinner" aria-hidden="true" /> : <Icon name="model" size={14} />}{t('subject.models')}
        </button>
      </div>
      {problem && <p id={`${id}-problem`} className="field-help">{problem}</p>}
      {open && (
        <div className="model-list">
          <input
            ref={search} {...hint(t('hint.searchList'), t('models.search'))} type="text" role="combobox" dir="ltr" autoComplete="off" spellCheck={false} aria-label={t('models.search')} placeholder={t('models.search')} aria-expanded="true" aria-controls={`${id}-list`} aria-autocomplete="list"
            aria-activedescendant={active >= 0 ? `${id}-${active}` : undefined} value={filter} onChange={(e) => { setFilter(e.target.value); setAt(0); }} onKeyDown={onKey}
          />
          <ul ref={list} id={`${id}-list`} role="listbox" aria-label={t('models.list')} tabIndex={-1}>
            {found.map((m, i) => (
              // The input keeps the focus, and its keys reach every entry.
              <li key={m} id={`${id}-${i}`} role="option" aria-selected={i === active} className="ltr" onMouseDown={(e) => e.preventDefault()} onClick={() => pick(m)}>{m}</li>
            ))}
          </ul>
        </div>
      )}
      <div role="status">
        {loading && <p className="field-help">{t('models.loading')}</p>}
        {open && <p className="field-help">{found.length === 0 ? t('models.noMatch') : t('models.found', { count: found.length })}{(current?.total ?? 0) > (ids?.length ?? 0) && ` ${t('models.limited')}`}</p>}
        {ids?.length === 0 && <Notice>{t('models.empty')}</Notice>}
        {current?.error && <Notice tone="danger">{errorText(current.error)}{docker && <> {t('models.dockerHint', { address: `\u2066${docker}\u2069` })}</>}{hidden && <> {t('models.networkHint', { address: `\u2066${hidden}\u2069` })}</>}</Notice>}
      </div>
    </div>
  );
}
