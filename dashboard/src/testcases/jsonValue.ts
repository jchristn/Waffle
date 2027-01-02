import { newKey, numberText, type Keyed } from './keys.ts';

export type Json = string | number | boolean | null | Json[] | { [name: string]: Json };
export type ValueKind = 'text' | 'number' | 'yesNo' | 'nothing' | 'list' | 'group';
export const VALUE_KINDS: readonly ValueKind[] = ['text', 'number', 'yesNo', 'list', 'group', 'nothing'];

/** A value of any kind as rows of a form: a text, a number, yes or no, a list, or a group of named values. */
export interface ValueNode extends Keyed {
  /** Name inside a group. */
  name: string;
  kind: ValueKind;
  /** The text, the number as typed (or a changing value), or `true` and `false`. */
  text: string;
  children: ValueNode[];
}

/** Names that stand for a text which holds data itself, in the checker of structured data. */
const HOLDS: Readonly<Record<string, 'holdsJson' | 'holdsCsv'>> = { $json: 'holdsJson', $csv: 'holdsCsv' };
/** The data inside of such a text, and the name of the sentence about it. */
export function heldIn(node: ValueNode): { says: 'holdsJson' | 'holdsCsv'; inner: ValueNode } | null {
  const inner = node.kind === 'group' && node.children.length === 1 ? node.children[0]! : null, says = inner && Object.hasOwn(HOLDS, inner.name) ? HOLDS[inner.name] : undefined;
  return inner && says ? { says, inner } : null;
}

/** Stands for a changing value outside of quotes while the text is read. */
const LOOSE = '\u0001';

export function newNode(kind: ValueKind = 'text', name = ''): ValueNode {
  return { key: newKey(), name, kind, text: kind === 'yesNo' ? 'true' : '', children: [] };
}

export function toNode(value: Json, name = ''): ValueNode {
  const node = { key: newKey(), name, children: [] as ValueNode[] };
  if (value === null) return { ...node, kind: 'nothing', text: '' };
  if (typeof value === 'string') return value.startsWith(LOOSE) ? { ...node, kind: 'number', text: `{{${value.slice(1)}}}` } : { ...node, kind: 'text', text: value };
  if (typeof value === 'number') return { ...node, kind: 'number', text: numberText(value) };
  if (typeof value === 'boolean') return { ...node, kind: 'yesNo', text: String(value) };
  if (Array.isArray(value)) return { ...node, kind: 'list', text: '', children: value.map((x) => toNode(x)) };
  return { ...node, kind: 'group', text: '', children: Object.entries(value).map(([k, v]) => toNode(v, k)) };
}

/** Marks `{{name}}` that stands where a number would, so that the rest can be read as JSON. */
function quoteLoose(text: string): string {
  let result = '', quoted = false;
  for (let i = 0; i < text.length; i += 1) {
    const c = text[i]!;
    if (quoted) {
      result += c;
      if (c === '\\') { i += 1; result += text[i] ?? ''; } else if (c === '"') quoted = false;
      continue;
    }
    const mark = c === '{' ? /^\{\{\s*([A-Za-z0-9_]+)\s*\}\}/.exec(text.slice(i)) : null;
    if (mark) { result += JSON.stringify(LOOSE + mark[1]!); i += mark[0].length - 1; continue; }
    if (c === '"') quoted = true;
    result += c;
  }
  return result;
}

/** Reads a stored JSON text. Null when it is damaged. */
export function readValue(text: string): ValueNode | null {
  try { return toNode(JSON.parse(quoteLoose(text)) as Json); } catch { return null; }
}

const isNumber = (text: string): boolean => /^-?(\d+(\.\d+)?|\.\d+)$/.test(text.trim());
const isLoose = (text: string): boolean => /^\{\{\s*[A-Za-z0-9_]+\s*\}\}$/.test(text.trim());
/** Whether the text of a number can be stored. */
export const isNumberText = (text: string): boolean => isNumber(text) || isLoose(text);

/** The stored text of a value. A number that is not valid is written as a text, so that nothing is lost. */
export function writeValue(node: ValueNode): string {
  switch (node.kind) {
    case 'nothing': return 'null';
    case 'yesNo': return node.text === 'true' ? 'true' : 'false';
    case 'number': return isLoose(node.text) ? node.text.trim() : isNumber(node.text) ? JSON.stringify(Number(node.text)) : JSON.stringify(node.text);
    case 'list': return `[${node.children.map(writeValue).join(',')}]`;
    case 'group': return `{${node.children.map((c) => `${JSON.stringify(c.name)}:${writeValue(c)}`).join(',')}}`;
    default: return JSON.stringify(node.text);
  }
}

/** The kind of value that an argument of a tool wants, by its JSON type. */
export function kindForType(type: string): ValueKind {
  return type === 'integer' || type === 'number' ? 'number' : type === 'boolean' ? 'yesNo' : type === 'array' ? 'list' : type === 'object' ? 'group' : 'text';
}

/** A cell of a table. Null stands for a cell without a value, which is not the same as an empty text. */
export type GridCell = string | null;
/** Reads rows of texts, such as the wanted lines of a CSV table. Null when the text is something else. */
export function readGrid(text: string): GridCell[][] | null {
  try {
    const value = JSON.parse(text) as unknown;
    return Array.isArray(value) && value.every((r) => Array.isArray(r) && r.every((x) => typeof x === 'string' || x === null)) ? (value as GridCell[][]) : null;
  } catch { return null; }
}
export const writeGrid = (rows: readonly (readonly GridCell[])[]): string => JSON.stringify(rows);

/** Reads a text that holds a group or a list, such as the result of a tool. Null for any other text, which a person can read as it is. */
export function readData(text: string): ValueNode | null {
  if (!/^\s*[[{]/.test(text) || /^\s*\{\{/.test(text)) return null;
  const node = readValue(text);
  return node && (node.kind === 'group' || node.kind === 'list') ? node : null;
}
/** The text of changed data, laid out as the text before it was. */
export function writeLike(node: ValueNode, before: string): string {
  const text = writeValue(node);
  if (!before.includes('\n')) return text;
  // A changing value in the place of a number is no JSON, so it is kept on one line.
  try { return `${JSON.stringify(JSON.parse(text), null, 2)}${before.endsWith('\n') ? '\n' : ''}`; } catch { return text; }
}

/** A value without values inside. An empty list is no such value, because it would look like an empty text. */
const plain = (node: ValueNode): boolean => node.kind !== 'group' && node.kind !== 'list';
/** Names of the columns when a list can be a table: groups with mostly the same names. Null otherwise. */
export function columnsOf(node: ValueNode): string[] | null {
  if (node.kind !== 'list' || node.children.length === 0 || node.children.some((c) => c.kind !== 'group' || c.children.length === 0)) return null;
  const names = [...new Set(node.children.flatMap((c) => c.children.map((x) => x.name)))], cells = node.children.reduce((n, c) => n + c.children.length, 0);
  const deep = node.children.some((c) => c.children.some((x) => x.kind === 'group' && x.children.length > 3));
  return names.length <= 7 && !deep && cells >= names.length * node.children.length * 0.6 ? names : null;
}
/** Whether a list holds rows of plain values with one length. */
export const isMatrix = (node: ValueNode): boolean => node.kind === 'list' && node.children.length > 0 && node.children.every((c) => c.kind === 'list' && c.children.length > 0 && c.children.length === node.children[0]!.children.length && c.children.every(plain));
/** Whether a list holds only short plain values, which fit on a line. */
export const isShortList = (node: ValueNode): boolean => node.kind === 'list' && node.children.length > 0 && node.children.every((c) => plain(c) && c.text.length <= 40 && !c.text.includes('\n'));
