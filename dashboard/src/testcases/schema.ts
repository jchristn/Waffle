import type { Json } from './jsonValue.ts';
import { newKey, numberText, type Keyed } from './keys.ts';

export const SCHEMA_TYPES = ['string', 'integer', 'number', 'boolean', 'array', 'object'] as const;
export type SchemaType = (typeof SCHEMA_TYPES)[number];

/** An allowed value. `raw` is the stored value until somebody types another one. */
export interface Choice extends Keyed { text: string; raw?: Json }
export interface SchemaField extends Keyed { name: string; required: boolean; schema: SchemaNode }

/** The rules for a piece of data, as a form shows them. Numbers are kept as typed. */
export interface SchemaNode extends Keyed {
  /** The kinds that are allowed. None means any. */
  types: SchemaType[];
  /** The value may also be `null`. */
  empty: boolean;
  /** `type` was written as a list. It stays one. */
  listed: boolean;
  description: string;
  fields: SchemaField[];
  /** Whether `properties` was written, although it is empty. */
  hasFields: boolean;
  /** Required names without rules of their own. */
  alsoRequired: string[];
  hasRequired: boolean;
  /** Whether fields without a rule may appear: not said, never, always, or with this rule. */
  others: 'unsaid' | 'never' | 'always' | SchemaNode;
  items: SchemaNode | null;
  minItems: string; maxItems: string; minimum: string; maximum: string; minLength: string; maxLength: string;
  pattern: string;
  choices: Choice[] | null;
  fixed: Choice | null;
}

const KNOWN = new Set(['type', 'description', 'properties', 'required', 'enum', 'const', 'items', 'minItems', 'maxItems', 'additionalProperties', 'minimum', 'maximum', 'minLength', 'maxLength', 'pattern']);
const LIMITS = ['minItems', 'maxItems', 'minimum', 'maximum', 'minLength', 'maxLength'] as const;
export type SchemaLimit = (typeof LIMITS)[number];

export function newSchema(...types: SchemaType[]): SchemaNode {
  return { key: newKey(), types, empty: false, listed: false, description: '', fields: [], hasFields: types.includes('object'), alsoRequired: [], hasRequired: false, others: types.includes('object') ? 'never' : 'unsaid', items: null, minItems: '', maxItems: '', minimum: '', maximum: '', minLength: '', maxLength: '', pattern: '', choices: null, fixed: null };
}
export const newField = (): SchemaField => ({ key: newKey(), name: '', required: true, schema: newSchema('string') });

const isObject = (v: unknown): v is Record<string, Json> => v !== null && typeof v === 'object' && !Array.isArray(v);
const textOf = (v: Json): string => (typeof v === 'string' ? v : typeof v === 'number' ? numberText(v) : JSON.stringify(v));
export const choiceOf = (raw: Json): Choice => ({ key: newKey(), text: textOf(raw), raw });

/** Null for rules that the form has no field for. They are then kept as they are. */
function read(source: unknown): SchemaNode | null {
  if (!isObject(source) || Object.keys(source).some((k) => !KNOWN.has(k))) return null;
  const node = { ...newSchema(), others: 'unsaid' as SchemaNode['others'] };
  if (source.type !== undefined) {
    const list = Array.isArray(source.type) ? source.type : [source.type];
    if (list.length === 0 || new Set(list).size !== list.length || list.some((x) => x !== 'null' && !SCHEMA_TYPES.includes(x as SchemaType))) return null;
    node.types = list.filter((x) => x !== 'null') as SchemaType[];
    node.empty = list.includes('null');
    node.listed = Array.isArray(source.type);
    // Only `null`, or `null` before another kind, would be written differently.
    if (node.empty && (node.types.length === 0 || list.at(-1) !== 'null')) return null;
  }
  for (const name of ['description', 'pattern'] as const) if (source[name] !== undefined) { if (typeof source[name] !== 'string' || source[name] === '') return null; node[name] = source[name]; }
  for (const name of LIMITS) if (source[name] !== undefined) { if (typeof source[name] !== 'number') return null; node[name] = numberText(source[name]); }
  const required = source.required ?? [];
  if (!Array.isArray(required) || required.some((x) => typeof x !== 'string') || new Set(required).size !== required.length) return null;
  const names = required as string[];
  node.hasRequired = source.required !== undefined;
  if (source.properties !== undefined) {
    if (!isObject(source.properties)) return null;
    node.hasFields = true;
    for (const [name, value] of Object.entries(source.properties)) {
      const schema = read(value);
      if (!schema) return null;
      node.fields.push({ key: newKey(), name, required: names.includes(name), schema });
    }
  }
  node.alsoRequired = names.filter((n) => !node.fields.some((f) => f.name === n));
  if (source.items !== undefined) { node.items = read(source.items); if (!node.items) return null; }
  if (source.additionalProperties !== undefined) {
    const more = source.additionalProperties, rule = typeof more === 'boolean' ? null : read(more);
    if (typeof more !== 'boolean' && !rule) return null;
    node.others = rule ?? (more === true ? 'always' : 'never');
  }
  if (source.enum !== undefined) { if (!Array.isArray(source.enum)) return null; node.choices = source.enum.map(choiceOf); }
  if (source.const !== undefined) node.fixed = choiceOf(source.const);
  return node;
}

/** The value behind the text of a choice, in the kind that the rules ask for. */
function choiceValue(choice: Choice, node: SchemaNode): Json {
  if (choice.raw !== undefined) return choice.raw;
  const text = choice.text.trim();
  if (node.types.length > 0 && !node.types.includes('string')) {
    if ((node.types.includes('integer') || node.types.includes('number')) && text !== '' && Number.isFinite(Number(text))) return Number(text);
    if (node.types.includes('boolean') && (text === 'true' || text === 'false')) return text === 'true';
  }
  return choice.text;
}

function write(node: SchemaNode): Json {
  const result: Record<string, Json> = {};
  const types: string[] = [...node.types, ...(node.empty ? ['null'] : [])];
  if (types.length > 0) result.type = types.length === 1 && !node.listed ? types[0]! : types;
  if (node.description !== '') result.description = node.description;
  if (node.fields.length > 0 || node.hasFields) result.properties = Object.fromEntries(node.fields.filter((f) => f.name !== '').map((f) => [f.name, write(f.schema)]));
  const required = [...node.fields.filter((f) => f.required && f.name !== '').map((f) => f.name), ...node.alsoRequired];
  if (required.length > 0 || node.hasRequired) result.required = required;
  if (node.others !== 'unsaid') result.additionalProperties = typeof node.others === 'object' ? write(node.others) : node.others === 'always';
  if (node.items) result.items = write(node.items);
  for (const name of LIMITS) if (node[name].trim() !== '' && Number.isFinite(Number(node[name]))) result[name] = Number(node[name]);
  if (node.pattern !== '') result.pattern = node.pattern;
  if (node.choices) result.enum = node.choices.map((c) => choiceValue(c, node));
  if (node.fixed) result.const = choiceValue(node.fixed, node);
  return result;
}

/** A stored schema with the form for it. Without a form it is kept as it is. */
export interface SchemaDraft { source: string; node: SchemaNode | null; changed: boolean }

export function readSchema(source: string | null | undefined): SchemaDraft {
  let node: SchemaNode | null = null;
  try { node = read(JSON.parse(source ?? '')); } catch { /* Damaged, or with a changing value where a number belongs. */ }
  return { source: source ?? '', node, changed: false };
}
export const startSchema = (): SchemaDraft => ({ source: '', node: { ...newSchema('object'), fields: [newField()] }, changed: true });
export const writeSchema = (draft: SchemaDraft): string => (draft.changed && draft.node ? JSON.stringify(write(draft.node)) : draft.source);

/** Limits that say something for a kind of value. */
export function limitsFor(types: readonly SchemaType[]): readonly SchemaLimit[] {
  const has = (x: SchemaType) => types.includes(x);
  return [...(has('string') ? (['minLength', 'maxLength'] as const) : []), ...(has('integer') || has('number') ? (['minimum', 'maximum'] as const) : []), ...(has('array') ? (['minItems', 'maxItems'] as const) : [])];
}

/** The rules without what no longer applies, after another kind was chosen. */
export function withTypes(node: SchemaNode, types: SchemaType[]): SchemaNode {
  const limits = limitsFor(types), object = types.includes('object');
  return {
    ...node, types, choices: types.some((x) => x !== 'object' && x !== 'array') ? node.choices : null, fixed: null, pattern: types.includes('string') ? node.pattern : '',
    ...Object.fromEntries(LIMITS.map((l) => [l, limits.includes(l) ? node[l] : ''])),
    items: types.includes('array') ? node.items ?? newSchema('string') : null,
    fields: object ? (node.fields.length > 0 ? node.fields : [newField()]) : [], hasFields: object, alsoRequired: object ? node.alsoRequired : [], hasRequired: object && node.hasRequired, others: object ? (node.others === 'unsaid' ? 'never' : node.others) : 'unsaid',
  };
}

export interface SchemaProblem { path: string; code: 'required' | 'duplicate' | 'number' | 'order' | 'choices' }

/** What is not complete in the rules, with the place of its field. */
export function schemaProblems(node: SchemaNode, path = ''): SchemaProblem[] {
  const found: SchemaProblem[] = [];
  const at = (name: string) => (path === '' ? name : `${path}.${name}`);
  const names = node.fields.map((f) => f.name.trim());
  node.fields.forEach((f, i) => {
    if (names[i] === '') found.push({ path: at(`fields[${i}].name`), code: 'required' });
    else if (names.indexOf(names[i]!) < i) found.push({ path: at(`fields[${i}].name`), code: 'duplicate' });
    found.push(...schemaProblems(f.schema, at(`fields[${i}]`)));
  });
  for (const l of LIMITS) {
    const text = node[l].trim(), whole = l !== 'minimum' && l !== 'maximum';
    if (text !== '' && !(whole ? /^\d{1,9}$/ : /^-?(\d+(\.\d+)?|\.\d+)$/).test(text)) found.push({ path: at(l), code: 'number' });
  }
  for (const [low, high] of [['minItems', 'maxItems'], ['minimum', 'maximum'], ['minLength', 'maxLength']] as const) if (node[low].trim() !== '' && node[high].trim() !== '' && Number(node[low]) > Number(node[high])) found.push({ path: at(high), code: 'order' });
  if (node.choices && (node.choices.length === 0 || node.choices.some((c) => c.raw === undefined && c.text.trim() === ''))) found.push({ path: at('choices'), code: 'choices' });
  if (node.items) found.push(...schemaProblems(node.items, at('items')));
  if (typeof node.others === 'object') found.push(...schemaProblems(node.others, at('others')));
  return found;
}
