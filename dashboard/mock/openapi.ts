import { contract, type Field } from './contract.ts';

function schema(type: string): Record<string, unknown> {
  if (type.endsWith('[]')) return { type: 'array', items: schema(type.slice(0, -2)) };
  if (type.startsWith('map')) return { type: 'object' };
  if (type === 'integer' || type === 'number' || type === 'boolean' || type === 'string') return { type };
  if (type === 'time') return { type: 'string', format: 'date-time' };
  if (contract.enums[type]) return { type: 'string', enum: contract.enums[type] };
  return contract.records[type] ? { $ref: `#/components/schemas/${type}` } : {};
}
const properties = (fields: Field[]) => Object.fromEntries(fields.map((f) => [f.name, f.nullable ? { ...schema(f.type), default: null } : schema(f.type)]));

/** An OpenAPI 3.1 document made from the same contract the mock follows. */
export function openApi(): Record<string, unknown> {
  const paths: Record<string, Record<string, unknown>> = {};
  for (const r of contract.routes) {
    const names = r.query ? [...(contract.lists[r.query]?.filters ?? []), ...(contract.lists[r.query]?.search ? ['search'] : [])] : [];
    (paths[r.path] ??= {})[r.method.toLowerCase()] = {
      tags: [r.path.split('/')[3] ?? 'system'], summary: `${r.method} ${r.path.replace('/api/v1', '')}`,
      parameters: [
        ...[...r.path.matchAll(/\{(\w+)\}/g)].map((m) => ({ name: m[1], in: 'path', required: true, schema: { type: 'string' } })),
        ...(r.query ? [{ name: 'maxResults', in: 'query', schema: { type: 'integer', minimum: 1, maximum: 1000 }, description: 'Page size.' }, ...names.map((name) => ({ name, in: 'query', schema: { type: 'string' } }))] : []),
      ],
      ...(r.request ? { requestBody: { content: { [contract.records[r.request] ? 'application/json' : r.request]: { schema: contract.records[r.request] ? { $ref: `#/components/schemas/${r.request}` } : {} } } } } : {}),
      responses: { [r.status]: { description: 'Success' }, 401: { description: 'Not signed in' } },
    };
  }
  return { openapi: '3.1.0', info: { title: 'Waffle', version: '0.2.0' }, paths, components: { schemas: Object.fromEntries(Object.entries(contract.records).map(([k, v]) => [k, { type: 'object', properties: properties(v.fields) }])) } };
}
