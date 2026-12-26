import { useCallback, useEffect, useRef, useState } from 'react';
import { isAbort, toApiError, type ApiError } from '../api/errors.ts';
import { onReconnect } from '../api/connection.ts';
import { modalIsOpen } from '../components/Modal.tsx';

export interface Remote<T> {
  data: T | null;
  error: ApiError | null;
  loading: boolean;
  /** When `data` arrived. */
  loadedAt: number | null;
  reload: () => void;
}

/** Time between tries while the server cannot be reached. */
const RETRY_MS = 5000;

/**
 * Load data and keep the last result on screen while it reloads. `load` must come from useCallback: a new function
 * means a new question, and an answer to an old question is dropped. `refreshMs` reloads on a timer, except while a
 * dialog is open or the page is hidden.
 */
export function useRemote<T>(load: ((signal: AbortSignal) => Promise<T>) | null, refreshMs = 0): Remote<T> {
  const [state, setState] = useState<{ data: T | null; error: ApiError | null; loadedAt: number | null }>({ data: null, error: null, loadedAt: null });
  const [loading, setLoading] = useState(load !== null);
  const [tick, setTick] = useState(0);
  const reload = useCallback(() => setTick((n) => n + 1), []);
  const question = useRef(load);

  useEffect(() => {
    if (!load) { setLoading(false); return undefined; }
    const control = new AbortController();
    const changed = question.current !== load;
    question.current = load;
    setLoading(true);
    load(control.signal).then(
      (data) => { if (!control.signal.aborted) { setState({ data, error: null, loadedAt: Date.now() }); setLoading(false); } },
      (error: unknown) => {
        if (control.signal.aborted || isAbort(error)) return;
        setState((old) => ({ ...old, data: changed ? null : old.data, error: toApiError(error) }));
        setLoading(false);
      },
    );
    return () => control.abort();
  }, [load, tick]);

  useEffect(() => {
    if (refreshMs <= 0) return undefined;
    const timer = setInterval(() => { if (!document.hidden && !modalIsOpen()) reload(); }, refreshMs);
    return () => clearInterval(timer);
  }, [refreshMs, reload]);

  // What failed while the connection was away loads by itself once it is back.
  const failed = state.error !== null && [0, 502, 503, 504].includes(state.error.status);
  useEffect(() => {
    if (!failed) return undefined;
    const end = onReconnect(reload);
    // Other calls may have found the server before this one failed, so nothing would tell that it is back.
    const timer = setInterval(() => { if (!document.hidden) reload(); }, RETRY_MS);
    return () => { end(); clearInterval(timer); };
  }, [failed, reload]);

  return { ...state, loading, reload };
}
