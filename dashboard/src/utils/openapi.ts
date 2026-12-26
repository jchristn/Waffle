export interface ApiParameter { name: string; in: 'path' | 'query' | 'header'; required: boolean; description: string; type: string; enumValues: string[]; example: string; minimum?: number; maximum?: number }
export interface ApiOperation { key: string; method: string; path: string; summary: string; description: string; tag: string; parameters: ApiParameter[]; bodyType: string | null; bodyExample: string; responses: { status: string; description: string }[] }

type Node = Record<string, unknown>;
const METHODS = ['get', 'post', 'put', 'patch', 'delete'];
const node = (v: unknown): Node => (v !== null && typeof v === 'object' && !Array.isArray(v) ? (v as Node) : {});
const text = (v: unknown): string => (typeof v === 'string' ? v : '');

/** Follow a local reference such as #/components/schemas/Run. */
function resolve(root: Node, value: unknown): Node {
  let current = node(value);
  for (let i = 0; i < 10 && typeof current.$ref === 'string'; i += 1) {
    if (!current.$ref.startsWith('#/')) return {};
    current = node(current.$ref.slice(2).split('/').reduce<unknown>((n, part) => node(n)[part.replaceAll('~1', '/').replaceAll('~0', '~')], root));
  }
  return current;
}

/** A small example for a schema, from its own example, default or type. */
export function sample(root: Node, schema: unknown, depth = 0): unknown {
  const s = resolve(root, schema);
  if (s.example !== undefined) return s.example;
  if (s.default !== undefined) return s.default;
  if (Array.isArray(s.enum)) return s.enum[0];
  if (depth > 4) return null;
  const all = Array.isArray(s.allOf) ? s.allOf : [];
  if (all.length > 0) return Object.assign({}, ...all.map((x) => sample(root, x, depth + 1)));
  const one = Array.isArray(s.oneOf) ? s.oneOf : Array.isArray(s.anyOf) ? s.anyOf : [];
  if (one.length > 0) return sample(root, one[0], depth + 1);
  const type = Array.isArray(s.type) ? s.type.find((x) => x !== 'null') : s.type;
  if (type === 'object' || s.properties) {
    if (!s.properties) return {};
    return Object.fromEntries(Object.entries(node(s.properties)).map(([k, v]) => [k, sample(root, v, depth + 1)]));
  }
  if (type === 'array') return [];
  if (type === 'integer' || type === 'number') return typeof s.minimum === 'number' ? s.minimum : 0;
  if (type === 'boolean') return false;
  return type === 'string' ? '' : null;
}

/** Operations of an OpenAPI document in path order. Parts it does not understand are left out. */
export function readOperations(document: unknown): ApiOperation[] {
  const root = node(document);
  const result: ApiOperation[] = [];
  for (const [path, item] of Object.entries(node(root.paths))) {
    const shared = node(item);
    for (const method of METHODS) {
      if (!shared[method]) continue;
      const op = node(shared[method]);
      const listed = [...(Array.isArray(shared.parameters) ? shared.parameters : []), ...(Array.isArray(op.parameters) ? op.parameters : [])] as unknown[];
      const parameters = listed.map((p) => resolve(root, p)).filter((p) => ['path', 'query', 'header'].includes(text(p.in)) && text(p.name) !== '').map((p): ApiParameter => {
        const schema = resolve(root, p.schema);
        const example = p.example ?? schema.example ?? schema.default;
        return { name: text(p.name), in: p.in as ApiParameter['in'], required: p.in === 'path' || p.required === true, description: text(p.description), type: text(Array.isArray(schema.type) ? schema.type.find((x) => x !== 'null') : schema.type) || 'string', enumValues: Array.isArray(schema.enum) ? schema.enum.map(String) : [], example: example === undefined || example === null ? '' : String(example), minimum: typeof schema.minimum === 'number' ? schema.minimum : undefined, maximum: typeof schema.maximum === 'number' ? schema.maximum : undefined };
      });
      const content = node(resolve(root, op.requestBody).content);
      const bodyType = Object.keys(content)[0] ?? null;
      const media = node(bodyType ? content[bodyType] : null);
      const example = media.example ?? (bodyType?.includes('json') ? sample(root, media.schema) : '');
      result.push({
        key: `${method.toUpperCase()} ${path}`, method: method.toUpperCase(), path, summary: text(op.summary), description: text(op.description), tag: text(Array.isArray(op.tags) ? op.tags[0] : ''),
        parameters, bodyType, bodyExample: typeof example === 'string' ? example : JSON.stringify(example, null, 2),
        responses: Object.entries(node(op.responses)).map(([status, r]) => ({ status, description: text(resolve(root, r).description) })),
      });
    }
  }
  return result;
}

/** Names of the groups in the order that the document lists them, then the ones it does not list. Operations without a group come last. */
export function groupNames(document: unknown, operations: readonly Pick<ApiOperation, 'tag'>[]): string[] {
  const root = node(document);
  const listed = (Array.isArray(root.tags) ? root.tags : []).map((x) => text(node(x).name));
  const used = new Set(operations.map((o) => o.tag));
  return [...new Set([...listed, ...used])].filter((name) => name !== '' && used.has(name)).concat(used.has('') ? [''] : []);
}

/** What the description says beyond the title, which some documents repeat. */
export function detailsOf({ summary, description }: Pick<ApiOperation, 'summary' | 'description'>): string {
  return (description.startsWith(summary) ? description.slice(summary.length) : description).trim();
}

/** The address of a call. Path values are encoded, and empty optional values are left out. */
export function buildPath(op: Pick<ApiOperation, 'path' | 'parameters'>, values: Readonly<Record<string, string>>): string {
  const path = op.path.replace(/\{([^}]+)\}/g, (_, name: string) => encodeURIComponent(values[`path.${name}`] ?? '') || `{${name}}`);
  const query = new URLSearchParams();
  for (const p of op.parameters) { const v = values[`query.${p.name}`] ?? ''; if (p.in === 'query' && v !== '') query.append(p.name, v); }
  const q = query.toString();
  return q === '' ? path : `${path}?${q}`;
}

export interface CallText { method: string; url: string; headers: Readonly<Record<string, string>>; body: string }
const quote = (s: string) => `'${s.replaceAll("'", "'\\''")}'`;

/** Ready-to-run code for a call. The token is a placeholder, so a pasted snippet leaks nothing. */
export function snippet(language: 'curl' | 'fetch' | 'csharp', call: CallText): string {
  const headers: Record<string, string> = { ...call.headers, Authorization: 'Bearer <token>' };
  const hasBody = call.body.trim() !== '';
  if (language === 'curl') return [`curl -X ${call.method} ${quote(call.url)}`, ...Object.entries(headers).map(([k, v]) => `  -H ${quote(`${k}: ${v}`)}`), ...(hasBody ? [`  --data-raw ${quote(call.body)}`] : [])].join(' \\\n');
  if (language === 'fetch') return `const response = await fetch(${JSON.stringify(call.url)}, {\n  method: ${JSON.stringify(call.method)},\n  headers: ${JSON.stringify(headers, null, 2).replaceAll('\n', '\n  ')},${hasBody ? `\n  body: ${JSON.stringify(call.body)},` : ''}\n});\nconsole.log(response.status, await response.text());`;
  const method = call.method.charAt(0) + call.method.slice(1).toLowerCase();
  const type = headers['Content-Type'] ?? 'application/json';
  return ['using HttpClient client = new HttpClient();', `using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.${method}, ${JSON.stringify(call.url)});`, ...Object.entries(headers).filter(([k]) => k !== 'Content-Type').map(([k, v]) => `request.Headers.TryAddWithoutValidation(${JSON.stringify(k)}, ${JSON.stringify(v)});`), ...(hasBody ? [`request.Content = new StringContent(${JSON.stringify(call.body)}, Encoding.UTF8, ${JSON.stringify(type)});`] : []), 'using HttpResponseMessage response = await client.SendAsync(request);', 'Console.WriteLine($"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");'].join('\n');
}
