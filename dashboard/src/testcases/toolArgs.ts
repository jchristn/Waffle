import type { Draft } from './draft.ts';
import { STANDARD_TOOLS } from './fields.ts';
import { kindForType, type ValueKind } from './jsonValue.ts';

/** The arguments that a tool of the conversation expects. */
export function argumentsOf(d: Pick<Draft, 'tools'>, name: string): { name: string; kind: ValueKind }[] {
  const standard = STANDARD_TOOLS.find((x) => x.name === name);
  if (standard) return standard.args.map((a) => ({ name: a, kind: 'text' }));
  return (d.tools?.custom.find((x) => x.name === name)?.schema.node?.fields ?? []).filter((f) => f.name !== '').map((f) => ({ name: f.name, kind: kindForType(f.schema.types[0] ?? 'string') }));
}
