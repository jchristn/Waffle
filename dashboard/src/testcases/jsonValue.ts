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

/** Reads rows of texts, such as the wanted lines of a CSV table. Null when the text is something else. */
export function readGrid(text: string): string[][] | null {
  try {
    const value = JSON.parse(text) as unknown;
    return Array.isArray(value) && value.every((r) => Array.isArray(r) && r.every((x) => typeof x === 'string')) ? (value as string[][]) : null;
  } catch { return null; }
}
export const writeGrid = (rows: readonly (readonly string[])[]): string => JSON.stringify(rows);
