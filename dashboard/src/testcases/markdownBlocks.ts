import { newNode, type ValueNode } from './jsonValue.ts';

/** The parts of a Markdown document that a check can ask for. Each is named after the field that holds it. */
export const BLOCK_KINDS = ['h', 'free', 'list', 'tasks', 'table', 'code'] as const;
export type BlockKind = (typeof BLOCK_KINDS)[number];

/** The kind of a stored part. Null for one that this dashboard does not know. */
export const blockKind = (node: ValueNode): BlockKind | null => (node.kind === 'group' ? BLOCK_KINDS.find((k) => node.children.some((c) => c.name === k)) ?? null : null);

const text = (value: string, name = ''): ValueNode => ({ ...newNode('text', name), text: value });
const list = (name: string, children: ValueNode[]): ValueNode => ({ ...newNode('list', name), children });
/** A new part of a document. */
export function newBlock(kind: BlockKind): ValueNode {
  const row = () => list('', [text(''), text('')]);
  const children = {
    h: () => [{ ...newNode('number', 'h'), text: '2' }, text('', 'text')], free: () => [{ ...newNode('number', 'free'), text: '1' }], list: () => [list('list', [text('')])],
    tasks: () => [list('tasks', [text('- ')])], table: () => [list('table', [row(), row()])], code: () => [text('', 'code'), text('', 'text')],
  }[kind]();
  return { ...newNode('group'), children };
}

/** A box of a list: `x done` or `- open`. Null for a text without a mark. */
export function readTask(value: string): { done: boolean; text: string } | null {
  const found = /^([x-]) (.*)$/s.exec(value);
  return found ? { done: found[1] === 'x', text: found[2]! } : null;
}
export const writeTask = (done: boolean, value: string): string => `${done ? 'x' : '-'} ${value}`;
