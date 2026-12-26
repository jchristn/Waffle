import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { ApiClient } from '../api/client.ts';
import { EventStream, eventsUrl, type LinkState, type ServerEvent } from '../api/events.ts';
import { ApiError, toApiError } from '../api/errors.ts';
import type { IdentityResponse, LoginRequest, Role } from '../api/types.ts';
import { WaffleApi } from '../api/waffle.ts';
import { dropUnsaved, hasUnsaved } from '../hooks/useUnsaved.ts';
import { activeLocale } from '../i18n/index.ts';
import { useText } from '../i18n/useText.ts';
import { useFeedback } from './FeedbackContext.tsx';

const TOKEN_KEY = 'waffle.token';
const RANK: Record<Role, number> = { viewer: 0, tenantAdministrator: 1, systemAdministrator: 2 };

type EventHandler = (events: readonly ServerEvent[]) => void;

interface SessionValue {
  api: WaffleApi;
  identity: IdentityResponse | null;
  /** True while a saved session is checked, so private pages do not flash. */
  restoring: boolean;
  restoreError: ApiError | null;
  retryRestore: () => void;
  signIn: (request: LoginRequest) => Promise<void>;
  signOut: () => Promise<void>;
  /** Whether the session ended by itself. With an identity, its pages stay and wait for the same person to sign in again. */
  expired: boolean;
  /** Rises when another person signed in over the pages of the one before. Nothing of those may stay on screen. */
  person: number;
  can: (role: Role) => boolean;
  tenantId: string;
  setTenantId: (id: string) => void;
  link: LinkState;
  onEvents: (handler: EventHandler) => () => void;
  /** Rises when events were lost. Pages that depend on it load again. */
  epoch: number;
}

const SessionContext = createContext<SessionValue | null>(null);

function savedToken(): string | null {
  try { return localStorage.getItem(TOKEN_KEY); } catch { return null; }
}

export function SessionProvider({ children }: { children: ReactNode }) {
  const [identity, setIdentity] = useState<IdentityResponse | null>(null);
  const [restoring, setRestoring] = useState(() => savedToken() !== null);
  const [restoreError, setRestoreError] = useState<ApiError | null>(null);
  const [attempt, setAttempt] = useState(0);
  const [expired, setExpired] = useState(false);
  const [person, setPerson] = useState(0);
  const { confirm, clear } = useFeedback();
  const { t } = useText();
  const current = useRef<IdentityResponse | null>(null);
  const [tenantId, setTenant] = useState('');
  const [link, setLink] = useState<LinkState>('connecting');
  const [epoch, setEpoch] = useState(0);
  const handlers = useRef(new Set<EventHandler>());

  const know = useCallback((who: IdentityResponse | null) => { current.current = who; setIdentity(who); }, []);
  // The session ended by itself. Whoever was signed in may have typed something, so their pages stay until someone signs in.
  const ended = useRef((): boolean => {
    try { localStorage.removeItem(TOKEN_KEY); } catch { /* Nothing was stored. */ }
    setExpired(true);
    return current.current !== null;
  });
  const [api] = useState(() => {
    const http = new ApiClient(savedToken(), activeLocale, () => {
      http.setToken(null);
      const kept = ended.current();
      if (kept) http.hold();
      return kept;
    });
    return new WaffleApi(http);
  });

  useEffect(() => {
    if (!api.http.getToken()) { setRestoring(false); return undefined; }
    const control = new AbortController();
    setRestoring(true);
    setRestoreError(null);
    api.me(control.signal).then(know).catch((e: unknown) => {
      if (control.signal.aborted) return;
      const error = toApiError(e);
      // Only a refusal ends the session. A server that is down keeps it for the next try.
      if (error.status === 401) { api.http.setToken(null); ended.current(); } else setRestoreError(error);
    }).finally(() => { if (!control.signal.aborted) setRestoring(false); });
    return () => control.abort();
  }, [api, attempt, know]);

  const signIn = useCallback(async (request: LoginRequest) => {
    const before = current.current;
    api.http.setToken(null);
    const result = await api.login(request);
    api.http.setToken(result.token);
    try {
      const me = await api.me();
      try { localStorage.setItem(TOKEN_KEY, result.token); } catch { /* The session lasts for this page. */ }
      setExpired(false);
      setRestoreError(null);
      if (before && before.user.id === me.user.id) {
        api.http.resume();
        // Events were missed in between.
        setEpoch((n) => n + 1);
      } else {
        api.http.abandon();
        clear();
        dropUnsaved();
        if (before) { api.tenantId = ''; setTenant(''); setPerson((n) => n + 1); }
      }
      know(me);
    } catch (e) {
      api.http.setToken(null);
      throw e;
    }
  }, [api, clear, know]);

  const mayDiscard = useCallback(async () => {
    if (!hasUnsaved()) return true;
    const ok = await confirm({ title: t('resource.discardTitle'), message: t('resource.discardBody'), action: t('resource.discard'), danger: true });
    if (ok) dropUnsaved();
    return ok;
  }, [confirm, t]);
  const signOut = useCallback(async () => {
    // Without a session, the button that leads here already says that the input is lost.
    if (api.http.getToken()) {
      if (!(await mayDiscard())) return;
      try { await api.logout(); } catch { /* The token is dropped either way. */ }
    }
    api.http.setToken(null);
    api.http.abandon();
    dropUnsaved();
    try { localStorage.removeItem(TOKEN_KEY); } catch { /* Nothing was stored. */ }
    clear();
    setTenant('');
    setExpired(false);
    know(null);
  }, [api, clear, know, mayDiscard]);

  const sessionKey = identity ? (identity.sessionId ?? identity.credentialId ?? identity.user.id) : null;
  useEffect(() => {
    const token = api.http.getToken();
    if (!sessionKey || !token || expired) return undefined;
    const stream = new EventStream(eventsUrl(window.location), token, {
      onEvents: (events) => handlers.current.forEach((h) => h(events)),
      onResync: () => setEpoch((n) => n + 1),
      onState: setLink,
      onRejected: () => { api.http.setToken(null); if (ended.current()) api.http.hold(); },
    });
    stream.start();
    return () => stream.stop();
  }, [api, sessionKey, expired]);

  const setTenantId = useCallback((id: string) => void mayDiscard().then((ok) => { if (ok) { api.tenantId = id; setTenant(id); } }), [api, mayDiscard]);
  useEffect(() => { if (!identity) api.tenantId = ''; }, [api, identity]);
  const onEvents = useCallback((handler: EventHandler) => { handlers.current.add(handler); return () => { handlers.current.delete(handler); }; }, []);
  const can = useCallback((role: Role) => identity !== null && RANK[identity.role] >= RANK[role], [identity]);

  const value = useMemo<SessionValue>(() => ({
    api, identity, restoring, restoreError, retryRestore: () => setAttempt((n) => n + 1), signIn, signOut, expired, person, can, tenantId, setTenantId, link, onEvents, epoch,
  }), [api, identity, restoring, restoreError, signIn, signOut, expired, person, can, tenantId, setTenantId, link, onEvents, epoch]);
  return <SessionContext.Provider value={value}>{children}</SessionContext.Provider>;
}

export function useSession(): SessionValue {
  const value = useContext(SessionContext);
  if (!value) throw new Error('useSession needs a SessionProvider.');
  return value;
}
