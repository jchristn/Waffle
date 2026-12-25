import type { ApiClient } from './client.ts';
import { ApiError } from './errors.ts';

export interface McpTool { name: string; description: string; inputSchema: Record<string, unknown> }
interface Reply { id?: unknown; result?: unknown; error?: { code?: number; message?: string } }

const PROTOCOL = '2025-06-18';

/** The JSON-RPC reply to `id`, from a JSON body or an event stream. */
export function readReply(contentType: string, text: string, id: number): Reply | null {
  const parts = contentType.includes('text/event-stream')
    ? text.split(/\r?\n\r?\n/).map((block) => block.split(/\r?\n/).filter((l) => l.startsWith('data:')).map((l) => l.slice(5).trimStart()).join('\n')).filter((d) => d !== '')
    : [text];
  for (const part of parts) {
    try {
      const parsed: unknown = JSON.parse(part);
      for (const one of Array.isArray(parsed) ? (parsed as Reply[]) : [parsed as Reply]) if (one !== null && typeof one === 'object' && one.id === id) return one;
    } catch { /* Not a message for this call. */ }
  }
  return null;
}

/** A small Model Context Protocol client over Streamable HTTP, through the same `fetch` client as everything else. */
export class McpClient {
  private session: string | null = null;
  private next = 1;
  private readonly http: ApiClient;

  constructor(http: ApiClient) { this.http = http; }

  private async call(method: string, params: Record<string, unknown>, signal?: AbortSignal, notify = false): Promise<unknown> {
    const id = this.next++;
    const headers: Record<string, string> = { 'Content-Type': 'application/json', Accept: 'application/json, text/event-stream', 'MCP-Protocol-Version': PROTOCOL };
    if (this.session) headers['Mcp-Session-Id'] = this.session;
    const response = await this.http.raw({ method: 'POST', path: '/mcp', headers, body: JSON.stringify({ jsonrpc: '2.0', ...(notify ? {} : { id }), method, params }), signal });
    this.session = response.headers.get('mcp-session-id') ?? this.session;
    const text = await response.text();
    if (!response.ok) throw new ApiError(response.status, response.status === 401 ? 'notAuthenticated' : response.status === 404 || response.status === 405 ? 'mcpUnavailable' : 'mcpFailed', text.slice(0, 300), { detail: '' });
    if (notify) return null;
    const reply = readReply(response.headers.get('content-type') ?? '', text, id);
    if (!reply) throw new ApiError(response.status, 'invalidResponse', '');
    if (reply.error) throw new ApiError(response.status, 'mcpFailed', reply.error.message ?? '', { detail: reply.error.message ?? '' });
    return reply.result;
  }

  async connect(signal?: AbortSignal): Promise<{ name: string; version: string }> {
    this.session = null;
    const result = (await this.call('initialize', { protocolVersion: PROTOCOL, capabilities: {}, clientInfo: { name: 'waffle-dashboard', version: '1' } }, signal)) as { serverInfo?: { name?: string; version?: string } } | null;
    await this.call('notifications/initialized', {}, signal, true);
    return { name: result?.serverInfo?.name ?? '', version: result?.serverInfo?.version ?? '' };
  }

  async tools(signal?: AbortSignal): Promise<McpTool[]> {
    const all: McpTool[] = [];
    let cursor: string | undefined;
    for (let page = 0; page < 50; page += 1) {
      const result = (await this.call('tools/list', cursor ? { cursor } : {}, signal)) as { tools?: Partial<McpTool>[]; nextCursor?: string } | null;
      for (const x of result?.tools ?? []) if (typeof x.name === 'string') all.push({ name: x.name, description: x.description ?? '', inputSchema: x.inputSchema ?? {} });
      cursor = result?.nextCursor;
      if (!cursor) break;
    }
    return all;
  }

  run(name: string, args: unknown, signal?: AbortSignal): Promise<unknown> { return this.call('tools/call', { name, arguments: args }, signal); }
}
