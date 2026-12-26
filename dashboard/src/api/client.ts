import { connectionBack, connectionLost } from './connection.ts';
import { ApiError, errorFrom, isAbort } from './errors.ts';
import { queryString, type Query } from './query.ts';

export interface RequestOptions {
  query?: Query;
  body?: unknown;
  /** Sent as is, for uploads. */
  raw?: Blob;
  headers?: Record<string, string>;
  signal?: AbortSignal;
  /** Sent at once, also while other requests wait for a new sign-in. For signing in itself. */
  direct?: boolean;
}

export interface RawRequest {
  method: string;
  path: string;
  headers?: Record<string, string>;
  body?: string;
  signal?: AbortSignal;
}

/** The only place in the dashboard that calls `fetch`. */
export class ApiClient {
  private token: string | null;
  private readonly locale: () => string;
  private readonly onUnauthorized: () => boolean | void;
  /** Requests that wait until the same person signed in again. Null while requests go out. */
  private waiting: (() => void)[] | null = null;

  /** `onUnauthorized` returns true when the session is kept for a new sign-in. The request then waits and is sent again. */
  constructor(token: string | null, locale: () => string, onUnauthorized: () => boolean | void) {
    this.token = token;
    this.locale = locale;
    this.onUnauthorized = onUnauthorized;
  }

  setToken(token: string | null): void {
    this.token = token;
  }

  getToken(): string | null {
    return this.token;
  }

  /** Let requests wait from now on. */
  hold(): void {
    this.waiting ??= [];
  }

  /** Send the requests that waited, with the new token. */
  resume(): void {
    const list = this.waiting ?? [];
    this.waiting = null;
    for (const go of list) go();
  }

  /** Forget the requests that waited. They never settle: the pages that sent them are gone, and nobody else may see an answer. */
  abandon(): void {
    this.waiting = null;
  }

  private turn(signal?: AbortSignal): Promise<void> {
    const list = this.waiting;
    if (!list) return Promise.resolve();
    return new Promise((resolve, reject) => {
      list.push(resolve);
      signal?.addEventListener('abort', () => reject(new DOMException('Stopped while waiting.', 'AbortError')), { once: true });
    });
  }

  private headers(extra: Record<string, string> = {}): Record<string, string> {
    const headers: Record<string, string> = { Accept: 'application/json', 'Accept-Language': this.locale(), ...extra };
    if (this.token) headers.Authorization = `Bearer ${this.token}`;
    return headers;
  }

  /** Send a request and return the raw response. Used by the explorers and downloads. */
  async raw(request: RawRequest): Promise<Response> {
    // Only same-origin paths. The session token must never go to another host.
    if (!request.path.startsWith('/') || request.path.startsWith('//')) throw new ApiError(0, 'invalidPath', request.path);
    try {
      return await fetch(request.path, { method: request.method, headers: this.headers(request.headers), body: request.body, signal: request.signal, redirect: 'error' });
    } catch (error) {
      if (isAbort(error)) throw error;
      throw new ApiError(0, 'unreachable', error instanceof Error ? error.message : '');
    }
  }

  private async send(method: string, path: string, options: RequestOptions): Promise<Response> {
    const extra: Record<string, string> = { ...options.headers };
    if (options.raw) extra['Content-Type'] = options.raw.type || 'application/octet-stream';
    else if (options.body !== undefined) extra['Content-Type'] = 'application/json';
    if (!options.direct) await this.turn(options.signal);
    const used = this.token;
    let response: Response;
    try {
      response = await fetch(`${path}${queryString(options.query)}`, {
        method,
        headers: this.headers(extra),
        body: options.raw ?? (options.body === undefined ? undefined : JSON.stringify(options.body)),
        signal: options.signal,
      });
    } catch (error) {
      if (isAbort(error)) throw error;
      connectionLost();
      throw new ApiError(0, 'unreachable', error instanceof Error ? error.message : '');
    }
    if (response.ok) connectionBack();
    else {
      const body: unknown = await response.json().catch(() => null);
      const failure = errorFrom(response.status, body, response.headers.get('x-request-id'));
      // A proxy answers with these while the server behind it is away. With this code the server is there, and an endpoint of a model is not.
      if ([502, 503, 504].includes(response.status) && failure.code !== 'endpointFailed') connectionLost(); else connectionBack();
      // The server did nothing for a refused token, so sending it again cannot repeat a change. A refusal of an earlier token says
      // nothing about the one of a new sign-in.
      if (response.status === 401 && used && !options.direct && (this.token !== used ? this.token !== null || this.waiting !== null : this.onUnauthorized() === true)) return this.send(method, path, options);
      throw failure;
    }
    return response;
  }

  async json<T>(method: string, path: string, options: RequestOptions = {}): Promise<T> {
    const response = await this.send(method, path, options);
    if (response.status === 204) return undefined as T;
    const text = await response.text();
    if (text === '') return undefined as T;
    try {
      return JSON.parse(text) as T;
    } catch {
      throw new ApiError(response.status, 'invalidResponse', '');
    }
  }

  async blob(path: string, options: RequestOptions = {}): Promise<Blob> {
    return (await this.send('GET', path, options)).blob();
  }

  get<T>(path: string, query?: Query, signal?: AbortSignal): Promise<T> {
    return this.json<T>('GET', path, { query, signal });
  }

  post<T>(path: string, body?: unknown, options: RequestOptions = {}): Promise<T> {
    return this.json<T>('POST', path, { ...options, body });
  }
}
