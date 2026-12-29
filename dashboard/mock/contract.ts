import fs from 'node:fs';
import path from 'node:path';

export interface Field { name: string; type: string; nullable: boolean; text: string }
export interface Route { method: string; path: string; role: string; request: string | null; query: string | null; status: number; response: string | null; errors: string[] }
interface ContractFile { enums: Record<string, string[]>; records: Record<string, { about: string; fields: Field[] }>; codes: Record<string, { values: string[] }>; lists: Record<string, { filters: string[]; sorts: string[]; order: string; search: boolean }>; routes: Route[] }

/** The server contract as data, written by scripts/contract.mjs. The mock takes shapes, filters and roles from it. */
export const contract = JSON.parse(fs.readFileSync(path.resolve(import.meta.dirname, 'contract.json'), 'utf8')) as ContractFile;

export type Row = Record<string, unknown> & { id: string };

function empty(f: Field, now: string): unknown {
  if (f.nullable) return null;
  if (f.type.endsWith('[]')) return [];
  if (f.type.startsWith('map')) return {};
  if (f.type === 'boolean') return false;
  if (f.type === 'integer' || f.type === 'number') return 0;
  if (f.type === 'time') return now;
  return contract.enums[f.type]?.[0] ?? (contract.records[f.type] ? record(f.type, {}, now) : '');
}

/** A record with every field of the contract. A field the contract does not know is a mistake in the mock. */
export function record(kind: string, values: Record<string, unknown>, now = '2026-07-01T00:00:00.000Z'): Row {
  const about = contract.records[kind];
  if (!about) throw new Error(`The contract has no record ${kind}`);
  const unknown = Object.keys(values).filter((k) => k !== 'id' && !about.fields.some((f) => f.name === k));
  if (unknown.length > 0) throw new Error(`${kind} has no field ${unknown.join(', ')}`);
  for (const f of about.fields) {
    const v = values[f.name];
    const list = contract.codes[/\b[Aa] code of `(\w+)`/.exec(f.text)?.[1] ?? ''];
    const allowed = list ? list.values : f.type === 'string' && /^(status|outcome|kind|severity|confidence|purpose|operation|sensitivity|tokensSource|streamingMode|retryDecision|lineEndings|probe|telemetryLevel|name)$/.test(f.name) && !/for example|such as/.test(f.text) ? [...f.text.matchAll(/`(\w+)`/g)].map((m) => m[1]) : [];
    if (allowed.length > 1 && typeof v === 'string' && !allowed.includes(v)) throw new Error(`${kind}.${f.name} cannot be ${v}. The contract lists ${allowed.join(', ')}.`);
  }
  // Every row keeps an id to find it by, also where the contract has none.
  return { id: values.id, ...Object.fromEntries(about.fields.map((f) => [f.name, values[f.name] ?? empty(f, now)])) } as Row;
}

/** The values a request may send: unknown fields are refused, like a server that validates strictly would. */
export function requestProblems(kind: string, body: Record<string, unknown>): string[] {
  const about = contract.records[kind];
  if (!about) return [];
  return Object.keys(body).filter((k) => !about.fields.some((f) => f.name === k));
}
