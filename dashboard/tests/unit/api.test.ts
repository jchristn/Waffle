import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiClient } from '../../src/api/client.ts';
import { ApiError, errorFrom, isAbort, toApiError } from '../../src/api/errors.ts';
import { EventStream, eventsUrl, type ServerEvent } from '../../src/api/events.ts';
import { McpClient, readReply } from '../../src/api/mcp.ts';
import { setActiveLocale } from '../../src/i18n/index.ts';
import { pageQuery, queryString } from '../../src/api/query.ts';
import { errorText, fieldErrorText, reasonText } from '../../src/utils/errorText.ts';

const reply = (status: number, body: unknown, headers: Record<string, string> = {}) => new Response(status === 204 ? null : typeof body === 'string' ? body : JSON.stringify(body), { status, headers });
const fail = async (p: Promise<unknown>): Promise<ApiError> => { try { await p; } catch (e) { return e as ApiError; } throw new Error('It should have failed.'); };

afterEach(() => { vi.unstubAllGlobals(); vi.useRealTimers(); });

describe('query', () => {
  it('leaves out empty values but keeps zero and false', () => {
    expect(queryString({ a: '', b: null, c: undefined, d: 0, e: false, f: 'x y&z' })).toBe('?d=0&e=false&f=x+y%26z');
    expect(queryString({})).toBe('');
    expect(queryString(undefined)).toBe('');
  });
  it.each([[1, 25, 0, 25], [3, 25, 50, 25], [0, 0, 0, 1], [-5, 5000, 0, 1000], [NaN, NaN, 0, 25], [Infinity, 10, 0, 10], [2.9, 10.9, 10, 10]])('turns page %d of size %d into skip %d', (page, size, skip, maxResults) => expect(pageQuery(page, size)).toEqual({ skip, maxResults }));
});

describe('client', () => {
  const fetchMock = vi.fn<(url: string, init: RequestInit) => Promise<Response>>();
  const unauthorized = vi.fn();
  const make = (token: string | null = 'tok') => new ApiClient(token, () => 'ja', unauthorized);
  beforeEach(() => { fetchMock.mockReset(); unauthorized.mockReset(); vi.stubGlobal('fetch', fetchMock); });

  it('sends token, language and body', async () => {
    fetchMock.mockResolvedValue(reply(200, { a: 1 }));
    expect(await make().post('/x', { b: 2 }, { query: { q: 1 } })).toEqual({ a: 1 });
    const [url, init] = fetchMock.mock.calls[0]!;
    expect(url).toBe('/x?q=1');
    expect(init.body).toBe('{"b":2}');
    expect(init.headers).toMatchObject({ Authorization: 'Bearer tok', 'Accept-Language': 'ja', 'Content-Type': 'application/json' });
  });
  it('sends no token without a session', async () => {
    fetchMock.mockResolvedValue(reply(204, null));
    expect(await make(null).get('/x')).toBeUndefined();
    expect(fetchMock.mock.calls[0]![1].headers).not.toHaveProperty('Authorization');
  });
  it('ends the session on 401 only when there is one', async () => {
    fetchMock.mockImplementation(async () => reply(401, { code: 'notAuthenticated' }));
    expect((await fail(make().get('/x'))).status).toBe(401);
    expect(unauthorized).toHaveBeenCalledTimes(1);
    await fail(make(null).get('/x'));
    expect(unauthorized).toHaveBeenCalledTimes(1);
  });
  it('gives usable errors for a dead server, bad JSON and HTML', async () => {
    fetchMock.mockRejectedValueOnce(new TypeError('Failed to fetch'));
    expect(await fail(make().get('/x'))).toMatchObject({ status: 0, code: 'unreachable' });
    fetchMock.mockResolvedValueOnce(reply(200, '<html>'));
    expect(await fail(make().get('/x'))).toMatchObject({ code: 'invalidResponse' });
    fetchMock.mockResolvedValueOnce(reply(502, '<html>', { 'x-request-id': 'req_1' }));
    expect(await fail(make().get('/x'))).toMatchObject({ status: 502, code: 'internalError', requestId: 'req_1' });
  });
  it('passes a cancellation on unchanged', async () => {
    fetchMock.mockRejectedValue(new DOMException('stop', 'AbortError'));
    expect(isAbort(await fail(make().get('/x')))).toBe(true);
  });
  it.each(['https://evil.example/x', '//evil.example/x', 'x', ''])('never sends the token to %j', async (path) => {
    expect((await fail(make().raw({ method: 'GET', path }))).code).toBe('invalidPath');
    expect(fetchMock).not.toHaveBeenCalled();
  });
});

describe('errors', () => {
  it('reads the server shape and survives anything else', () => {
    const e = errorFrom(400, { code: 'validationFailed', message: 'm', parameters: { max: 5, odd: {} }, fields: [{ field: 'name', code: 'required', message: 'x' }, null], requestId: 'r' }, null);
    expect(e).toMatchObject({ code: 'validationFailed', parameters: { max: 5 }, requestId: 'r' });
    expect(e.fields).toHaveLength(2);
    for (const body of [null, 'x', [], 5]) expect(errorFrom(409, body, null).code).toBe('conflict');
    expect(toApiError('boom')).toMatchObject({ status: 0, code: 'unexpected', message: 'boom' });
    expect(toApiError(e)).toBe(e);
  });
  it('translates known codes and shows the message of new ones', () => {
    expect(errorText(new ApiError(403, 'accessDenied', 'raw'))).not.toBe('raw');
    expect(errorText(new ApiError(400, 'brandNewCode', 'The server says so.'))).toBe('The server says so.');
    expect(errorText(new ApiError(400, 'brandNewCode', ''))).not.toBe('');
    expect(fieldErrorText({ field: 'a', code: 'required', message: 'raw', parameters: {} })).toBe('Enter a value.');
    expect(fieldErrorText({ field: 'a', code: 'outOfRange', message: 'From 1 to 5.', parameters: {} })).toBe('From 1 to 5.');
  });
});

describe('reasons why nothing can run', () => {
  const line = ['runnerRequired', 'noRunner', 'serverExecutorOff', 'serverExecutorMissing', 'labels', 'unsupported', 'harnessNotAllowed', 'commandNotAllowed', 'packNotAllowed', 'judgesUnsupported', 'profileUnsupported', 'settingsUnsupported', 'offline', 'atCapacity'];
  it('are translated, each and in every language', async () => {
    const english = line.map(reasonText);
    expect(new Set(english).size).toBe(line.length);
    for (const text of english) expect(text).toMatch(/\.$/);
    await setActiveLocale('ja');
    line.map(reasonText).forEach((text, i) => expect(text, line[i]).not.toBe(english[i]));
  });
  it('are part of the message', () => {
    expect(errorText(new ApiError(409, 'noExecutor', '', { reason: 'labels' }))).toBe('Nothing can run this right now. No runner has the labels you asked for.');
    expect(errorText(new ApiError(409, 'noExecutor', ''))).toBe('Nothing can run this right now.');
    expect(errorText(new ApiError(409, 'noExecutor', '', { reason: 'harnessNotAllowed', remedy: 'waffle runner allow harness codex' }))).toMatch(/To allow it, run this on the computer of the runner: \u2066waffle runner allow harness codex\u2069$/);
    expect(reasonText('brandNew')).toBe('Brand New');
  });
});

class FakeSocket {
  static all: FakeSocket[] = [];
  onopen: (() => void) | null = null;
  onmessage: ((e: { data: unknown }) => void) | null = null;
  onclose: ((e: { code: number }) => void) | null = null;
  sent: Record<string, unknown>[] = [];
  closed: number | null = null;
  readonly url: string;
  constructor(url: string) { this.url = url; FakeSocket.all.push(this); }
  send(text: string): void { this.sent.push(JSON.parse(text) as Record<string, unknown>); }
  close(code: number): void { this.closed = code; }
  push(frame: unknown): void { this.onmessage?.({ data: typeof frame === 'string' ? frame : JSON.stringify(frame) }); }
}

describe('event stream', () => {
  const start = () => {
    vi.useFakeTimers();
    FakeSocket.all = [];
    vi.stubGlobal('WebSocket', FakeSocket);
    const seen: ServerEvent[][] = [];
    const h = { onEvents: vi.fn((e: ServerEvent[]) => { seen.push(e); }), onResync: vi.fn(), onState: vi.fn(), onRejected: vi.fn() };
    const stream = new EventStream('ws://x/api/v1/events', 'tok', h);
    stream.start();
    const socket = FakeSocket.all[0]!;
    socket.onopen?.();
    return { stream, socket, h, seen };
  };
  const event = (sequence: number) => ({ type: 'run.progress', sequence, runId: 'r', data: {} });

  it('uses the scheme of the page and keeps the token out of the address', () => {
    expect(eventsUrl({ protocol: 'https:', host: 'a:1' })).toBe('wss://a:1/api/v1/events');
    const { socket } = start();
    expect(socket.url).not.toContain('tok');
    expect(socket.sent[0]).toEqual({ type: 'authenticate', token: 'tok' });
  });
  it('gives events in batches, without repeats', () => {
    const { socket, h, seen } = start();
    socket.push({ type: 'welcome', sequence: 5, instanceId: 'i', heartbeatSeconds: 15 });
    for (const n of [5, 6, 7, 6]) socket.push(event(n));
    expect(h.onEvents).not.toHaveBeenCalled();
    vi.advanceTimersByTime(250);
    expect(seen.map((b) => b.map((e) => e.sequence))).toEqual([[6, 7]]);
  });
  it('ignores what it cannot read', () => {
    const { socket, h } = start();
    for (const bad of ['{', 'null', '5', '{"type":7}', { type: 'heartbeat' }]) socket.push(bad);
    vi.advanceTimersByTime(300);
    expect(h.onEvents).not.toHaveBeenCalled();
  });
  it('asks for what it missed after a drop, and waits longer each time', () => {
    const { socket, h } = start();
    socket.push({ type: 'welcome', sequence: 5, instanceId: 'i' });
    socket.push(event(9));
    socket.onclose?.({ code: 1006 });
    expect(h.onState).toHaveBeenLastCalledWith('offline');
    vi.advanceTimersByTime(1000);
    const second = FakeSocket.all[1]!;
    second.onclose?.({ code: 1006 });
    vi.advanceTimersByTime(1000);
    expect(FakeSocket.all).toHaveLength(2);
    vi.advanceTimersByTime(1000);
    const third = FakeSocket.all[2]!;
    third.push({ type: 'welcome', sequence: 20, instanceId: 'i' });
    expect(third.sent.at(-1)).toMatchObject({ type: 'subscribe', afterSequence: 9, instanceId: 'i' });
  });
  it('says so when events were lost', () => {
    const { socket, h } = start();
    socket.push({ type: 'welcome', sequence: 5, instanceId: 'i' });
    socket.push(event(6));
    socket.push({ type: 'resync', sequence: 50 });
    vi.advanceTimersByTime(300);
    expect(h.onResync).toHaveBeenCalledTimes(1);
    expect(h.onEvents).not.toHaveBeenCalled();
  });
  it('ends the session on 4401, and never tries again after 4401, 4403 or stop', () => {
    for (const [code, rejected] of [[4401, 1], [4403, 0]] as const) {
      const { socket, h } = start();
      socket.onclose?.({ code });
      vi.advanceTimersByTime(120000);
      expect(h.onRejected).toHaveBeenCalledTimes(rejected);
      expect(FakeSocket.all).toHaveLength(1);
    }
    const { stream, socket } = start();
    stream.stop();
    socket.onclose?.({ code: 1000 });
    vi.advanceTimersByTime(120000);
    expect(FakeSocket.all).toHaveLength(1);
  });
  it('closes a silent connection', () => {
    const { socket } = start();
    socket.push({ type: 'welcome', sequence: 0, instanceId: 'i', heartbeatSeconds: 2 });
    vi.advanceTimersByTime(4999);
    expect(socket.closed).toBeNull();
    vi.advanceTimersByTime(1);
    expect(socket.closed).toBe(4000);
  });
});

describe('MCP', () => {
  it('finds its reply in JSON, in a batch and in an event stream', () => {
    expect(readReply('application/json', '{"id":3,"result":1}', 3)?.result).toBe(1);
    expect(readReply('application/json', '[{"id":2},{"id":3,"result":1}]', 3)?.result).toBe(1);
    expect(readReply('text/event-stream', 'event: message\r\ndata: {"method":"x"}\r\n\r\ndata: {"id":3,\ndata: "result":1}\n\n', 3)?.result).toBe(1);
    expect(readReply('application/json', '{"id":4}', 3)).toBeNull();
    expect(readReply('application/json', 'oops', 3)).toBeNull();
  });
  const client = (answers: ((body: Record<string, unknown>) => Response)[]) => {
    const calls: { body: Record<string, unknown>; headers: Record<string, string> }[] = [];
    vi.stubGlobal('fetch', vi.fn(async (_: string, init: RequestInit) => {
      const body = JSON.parse(init.body as string) as Record<string, unknown>;
      calls.push({ body, headers: init.headers as Record<string, string> });
      return answers.shift()!(body);
    }));
    return { mcp: new McpClient(new ApiClient('tok', () => 'en', () => undefined)), calls };
  };
  const ok = (result: unknown, headers = {}) => (body: Record<string, unknown>) => reply(200, { id: body.id, result }, { 'content-type': 'application/json', ...headers });
  it('connects, keeps the session and reads every page of tools', async () => {
    const { mcp, calls } = client([ok({ serverInfo: { name: 'w', version: '1' } }, { 'mcp-session-id': 's' }), () => reply(202, ''), ok({ tools: [{ name: 'a' }, { description: 'no name' }], nextCursor: 'c' }), ok({ tools: [{ name: 'b' }] })]);
    expect(await mcp.connect()).toEqual({ name: 'w', version: '1' });
    expect((await mcp.tools()).map((x) => x.name)).toEqual(['a', 'b']);
    expect(calls[1]!.body).not.toHaveProperty('id');
    expect(calls.slice(1).every((c) => c.headers['Mcp-Session-Id'] === 's')).toBe(true);
    expect(calls[3]!.body.params).toEqual({ cursor: 'c' });
  });
  it('tells a server without MCP apart from a failed call', async () => {
    expect((await fail(client([() => reply(404, '')]).mcp.connect())).code).toBe('mcpUnavailable');
    expect((await fail(client([(b) => reply(200, { id: b.id, error: { message: 'no such tool' } })]).mcp.run('x', {}))).message).toBe('no such tool');
  });
});
