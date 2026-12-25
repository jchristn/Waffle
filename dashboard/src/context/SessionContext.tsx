import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { ApiClient } from '../api/client.ts';
import { EventStream, eventsUrl, type LinkState, type ServerEvent } from '../api/events.ts';
import { ApiError, toApiError } from '../api/errors.ts';
import type { IdentityResponse, LoginRequest, Role } from '../api/types.ts';
import { WaffleApi } from '../api/waffle.ts';
import { activeLocale } from '../i18n/index.ts';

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
  /** Whether the session ended by itself. The login page says so. */
  expired: boolean;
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
  const [tenantId, setTenant] = useState('');
  const [link, setLink] = useState<LinkState>('connecting');
  const [epoch, setEpoch] = useState(0);
  const handlers = useRef(new Set<EventHandler>());

  const forget = useCallback((becauseExpired: boolean) => {
    try { localStorage.removeItem(TOKEN_KEY); } catch { /* Nothing was stored. */ }
    setIdentity(null);
    setTenant('');
    setExpired(becauseExpired);
  }, []);
  const forgetRef = useRef(forget);
  const [api] = useState(() => {
    const http = new ApiClient(savedToken(), activeLocale, () => { http.setToken(null); forgetRef.current(true); });
    return new WaffleApi(http);
  });

  useEffect(() => {
    if (!api.http.getToken()) { setRestoring(false); return undefined; }
    const control = new AbortController();
    setRestoring(true);
    setRestoreError(null);
    api.me(control.signal).then(setIdentity).catch((e: unknown) => {
      if (control.signal.aborted) return;
      const error = toApiError(e);
      // Only a refusal ends the session. A server that is down keeps it for the next try.
      if (error.status !== 401) setRestoreError(error);
    }).finally(() => { if (!control.signal.aborted) setRestoring(false); });
    return () => control.abort();
  }, [api, attempt]);

  const signIn = useCallback(async (request: LoginRequest) => {
    api.http.setToken(null);
    const result = await api.login(request);
    api.http.setToken(result.token);
    try {
      const me = await api.me();
      try { localStorage.setItem(TOKEN_KEY, result.token); } catch { /* The session lasts for this page. */ }
      setExpired(false);
      setRestoreError(null);
      setIdentity(me);
    } catch (e) {
      api.http.setToken(null);
      throw e;
    }
  }, [api]);

  const signOut = useCallback(async () => {
    try { await api.logout(); } catch { /* The token is dropped either way. */ }
    api.http.setToken(null);
    forget(false);
  }, [api, forget]);

  const sessionKey = identity ? (identity.sessionId ?? identity.credentialId ?? identity.user.id) : null;
  useEffect(() => {
    const token = api.http.getToken();
    if (!sessionKey || !token) return undefined;
    const stream = new EventStream(eventsUrl(window.location), token, {
      onEvents: (events) => handlers.current.forEach((h) => h(events)),
      onResync: () => setEpoch((n) => n + 1),
      onState: setLink,
      onRejected: () => { api.http.setToken(null); forget(true); },
    });
    stream.start();
    return () => stream.stop();
  }, [api, sessionKey, forget]);

  const setTenantId = useCallback((id: string) => { api.tenantId = id; setTenant(id); }, [api]);
  useEffect(() => { if (!identity) api.tenantId = ''; }, [api, identity]);
  const onEvents = useCallback((handler: EventHandler) => { handlers.current.add(handler); return () => { handlers.current.delete(handler); }; }, []);
  const can = useCallback((role: Role) => identity !== null && RANK[identity.role] >= RANK[role], [identity]);

  const value = useMemo<SessionValue>(() => ({
    api, identity, restoring, restoreError, retryRestore: () => setAttempt((n) => n + 1), signIn, signOut, expired, can, tenantId, setTenantId, link, onEvents, epoch,
  }), [api, identity, restoring, restoreError, signIn, signOut, expired, can, tenantId, setTenantId, link, onEvents, epoch]);
  return <SessionContext.Provider value={value}>{children}</SessionContext.Provider>;
}

export function useSession(): SessionValue {
  const value = useContext(SessionContext);
  if (!value) throw new Error('useSession needs a SessionProvider.');
  return value;
}
