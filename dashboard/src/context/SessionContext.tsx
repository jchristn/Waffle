import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { ApiClient } from '../api/client.ts';
import { EventStream, eventsUrl, type LinkState, type ServerEvent } from '../api/events.ts';
import { connectionBack, connectionLost, onReconnect } from '../api/connection.ts';
import { ApiError, toApiError } from '../api/errors.ts';
import type { IdentityResponse, LoginRequest, Role, Tenant } from '../api/types.ts';
import { WaffleApi } from '../api/waffle.ts';
import { dropUnsaved, hasUnsaved } from '../hooks/useUnsaved.ts';
import { activeLocale } from '../i18n/index.ts';
import { useText } from '../i18n/useText.ts';
import { useFeedback } from './FeedbackContext.tsx';

const TOKEN_KEY = 'waffle.token';
/** The tenant is kept for each person, because others may use the same browser. */
const tenantKey = (userId: string): string => `waffle.tenant.${userId}`;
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
  /** Tenant chosen by a system administrator. Empty means all of them, or the own one for everybody else. */
  tenantId: string;
  setTenantId: (id: string) => void;
  /** Every tenant, by name, for a system administrator. Null for others and while the list cannot be read. */
  tenants: readonly Tenant[] | null;
  /** Read the tenants again after one was added, changed or deleted. */
  reloadTenants: () => void;
  link: LinkState;
  onEvents: (handler: EventHandler) => () => void;
  /** Rises when events were lost. Pages that depend on it load again. */
  epoch: number;
}

const SessionContext = createContext<SessionValue | null>(null);

function savedToken(): string | null {
  try { return localStorage.getItem(TOKEN_KEY); } catch { return null; }
}

function savedTenant(userId: string): string {
  try { return localStorage.getItem(tenantKey(userId)) ?? ''; } catch { return ''; }
}

function saveTenant(userId: string, id: string): void {
  try { if (id) localStorage.setItem(tenantKey(userId), id); else localStorage.removeItem(tenantKey(userId)); } catch { /* The choice lasts for this page. */ }
}

interface Scope { tenants: readonly Tenant[] | null; tenantId: string }

/** The tenants a person can choose from, and the one chosen last, while that person may still use it. */
async function readScope(api: WaffleApi, me: IdentityResponse, signal?: AbortSignal): Promise<Scope> {
  const wanted = savedTenant(me.user.id);
  if (me.role !== 'systemAdministrator') {
    if (wanted) saveTenant(me.user.id, '');
    return { tenants: null, tenantId: '' };
  }
  try {
    const page = await api.list('tenants', { maxResults: 1000, ordering: 'nameAscending' }, signal);
    let gone = wanted !== '' && !page.objects.some((x) => x.id === wanted);
    if (gone && !page.endOfResults) gone = await api.get('tenants', wanted, signal).then(() => false, (e: unknown) => [403, 404].includes(toApiError(e).status));
    if (gone) saveTenant(me.user.id, '');
    return { tenants: page.objects, tenantId: gone ? '' : wanted };
  } catch (e) {
    if (signal?.aborted) throw e;
    // The choice stays when the list cannot be read right now.
    return { tenants: null, tenantId: wanted };
  }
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
  const [scope, setScope] = useState<Scope>({ tenants: null, tenantId: '' });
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

  // The tenant is set before any page asks for data, so no page shows records of the wrong one.
  const enter = useCallback((me: IdentityResponse, found: Scope) => { api.tenantId = found.tenantId; setScope(found); know(me); }, [api, know]);

  useEffect(() => {
    if (!api.http.getToken()) { setRestoring(false); return undefined; }
    const control = new AbortController();
    setRestoring(true);
    setRestoreError(null);
    api.me(control.signal).then(async (me) => { const found = await readScope(api, me, control.signal); if (!control.signal.aborted) enter(me, found); }).catch((e: unknown) => {
      if (control.signal.aborted) return;
      const error = toApiError(e);
      // Only a refusal ends the session. A server that is down keeps it for the next try.
      if (error.status === 401) { api.http.setToken(null); ended.current(); } else setRestoreError(error);
    }).finally(() => { if (!control.signal.aborted) setRestoring(false); });
    return () => control.abort();
  }, [api, attempt, enter]);

  const signIn = useCallback(async (request: LoginRequest) => {
    const before = current.current;
    api.http.setToken(null);
    const result = await api.login(request);
    api.http.setToken(result.token);
    try {
      const me = await api.me();
      const same = before !== null && before.user.id === me.user.id;
      // Requests of the page wait while nobody is signed in, and what is asked for next must not wait with them.
      if (same) { api.http.resume(); /* Events were missed in between. */ setEpoch((n) => n + 1); } else api.http.abandon();
      const found: Scope = same && before.role === me.role ? { tenants: null, tenantId: '' } : await readScope(api, me);
      try { localStorage.setItem(TOKEN_KEY, result.token); } catch { /* The session lasts for this page. */ }
      setExpired(false);
      setRestoreError(null);
      // The same person goes on with the tenant that is on screen.
      if (same && before.role === me.role) { know(me); return; }
      clear();
      if (before && !same) { dropUnsaved(); setPerson((n) => n + 1); }
      enter(me, found);
    } catch (e) {
      api.http.setToken(null);
      throw e;
    }
  }, [api, clear, enter, know]);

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
    setScope({ tenants: null, tenantId: '' });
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
      onState: (state) => { setLink(state); if (state === 'offline') connectionLost(); else if (state === 'live') connectionBack(); },
      onRejected: () => { api.http.setToken(null); if (ended.current()) api.http.hold(); },
    });
    stream.start();
    return () => stream.stop();
  }, [api, sessionKey, expired]);

  const userId = identity?.user.id ?? '';
  const setTenantId = useCallback((id: string) => void mayDiscard().then((ok) => {
    if (!ok) return;
    api.tenantId = id;
    if (userId) saveTenant(userId, id);
    setScope((old) => ({ ...old, tenantId: id }));
  }), [api, userId, mayDiscard]);
  const reloadTenants = useCallback(() => {
    if (!identity) return;
    void readScope(api, identity).then((found) => {
      // A list that could not be read again leaves the known one in place.
      if (!found.tenants) return;
      api.tenantId = found.tenantId;
      setScope(found);
    }, () => undefined);
  }, [api, identity]);
  useEffect(() => { if (!identity) api.tenantId = ''; }, [api, identity]);
  // The list of tenants could not be read when the page started, so it is read once the server answers.
  const listMissing = identity?.role === 'systemAdministrator' && scope.tenants === null;
  useEffect(() => (listMissing ? onReconnect(reloadTenants) : undefined), [listMissing, reloadTenants]);
  // The browser notices a network that returns before the next try of the live link.
  useEffect(() => { window.addEventListener('online', connectionBack); return () => window.removeEventListener('online', connectionBack); }, []);
  const onEvents = useCallback((handler: EventHandler) => { handlers.current.add(handler); return () => { handlers.current.delete(handler); }; }, []);
  const can = useCallback((role: Role) => identity !== null && RANK[identity.role] >= RANK[role], [identity]);

  const value = useMemo<SessionValue>(() => ({
    api, identity, restoring, restoreError, retryRestore: () => setAttempt((n) => n + 1), signIn, signOut, expired, person, can, tenantId: scope.tenantId, setTenantId, tenants: scope.tenants, reloadTenants, link, onEvents, epoch,
  }), [api, identity, restoring, restoreError, signIn, signOut, expired, person, can, scope, setTenantId, reloadTenants, link, onEvents, epoch]);
  return <SessionContext.Provider value={value}>{children}</SessionContext.Provider>;
}

export function useSession(): SessionValue {
  const value = useContext(SessionContext);
  if (!value) throw new Error('useSession needs a SessionProvider.');
  return value;
}
