import type { TestPattern } from '../api/types.ts';
import { cardsOf } from './catalog.ts';
import { entriesOf } from './argParts.ts';
import { checkerById, splitList, type CheckerArg } from './checkers.ts';
import type { DraftBranch, DraftCheck, DraftGrader, DraftItem, PairRow, TextRow } from './draft.ts';
import { readValue, type ValueNode } from './jsonValue.ts';
import type { SchemaDraft, SchemaNode } from './schema.ts';
import { isPattern } from './sentenceParts.ts';
import { piecesOf } from './values.ts';

/** What the server said about patterns, by their text. */
export type PatternBook = ReadonlyMap<string, TestPattern>;
export const bookOf = (list: readonly TestPattern[]): PatternBook => new Map(list.map((p) => [p.pattern, p]));

const LONGEST = 80;
/** Texts that show what a pattern takes: the one of the correct answer, or a few that fit. Empty when nobody knows any. */
export function examplesOf(book: PatternBook, pattern: string, most: number): string[] {
  const known = book.get(pattern);
  if (!known) return [];
  if (known.match !== null && (known.match.length <= LONGEST || known.examples.length === 0)) return [known.match];
  return known.examples.slice(0, Math.max(1, most));
}

function inSchema(node: SchemaNode | null | undefined): string[] {
  if (!node) return [];
  return [...(node.pattern ? [node.pattern] : []), ...node.fields.flatMap((f) => inSchema(f.schema)), ...inSchema(node.items), ...(typeof node.others === 'object' ? inSchema(node.others) : [])];
}
export const patternsInSchema = (schema: SchemaDraft | null): string[] => [...new Set(inSchema(schema?.node))];

/** The patterns among the arguments of wanted calls. */
const inCalls = (node: ValueNode | null): string[] => (node ? [...(node.kind === 'text' && isPattern(node.text) ? [node.text] : []), ...node.children.flatMap(inCalls)] : []);

/** The patterns of one setting. Those of parts stand in keywords. */
function inArg(a: CheckerArg, text: string): string[] {
  if (text === '') return [];
  if (a.shape === 'keywords') return splitList(text, a.sep);
  if (a.shape === 'keyword') return [text];
  if (a.shape === 'patterns') return splitList(text, a.sep).map((x) => `re:${x}`);
  if (a.shape === 'pattern') return a.exact ? [] : [`re:${text}`];
  if (a.shape === 'ways') return inCalls(readValue(text));
  const { parts } = a;
  return parts ? entriesOf(parts, text, a.sep).flatMap((entry) => parts.columns(entry).flatMap((c, i) => (c.kind === 'keyword' ? [entry[i] ?? ''] : []))) : [];
}

/** Every pattern of a check, as the server names it. */
export function patternsIn(check: DraftCheck | null): string[] {
  if (!check) return [];
  const f = check.fields, texts = (list: unknown) => ((list as TextRow[] | undefined) ?? []).map((x) => x.text), items = (list: unknown) => ((list as DraftItem[] | undefined) ?? []).flatMap((x) => [...texts(x.keywords), ...texts(x.placeKeywords)]);
  const args = (f.args as PairRow[] | undefined) ?? [], read = (name: string) => args.find((x) => x.name === name)?.text ?? '', spec = f.rule === undefined && f.checker !== undefined ? checkerById(String(f.checker)) : undefined;
  const found = [...(typeof f.value === 'string' ? [f.value] : []), ...texts(f.values), ...texts(f.finalMessageMustMention), ...texts(f.finalMessageMustNotMention), ...items(f.items), ...items(f.distractors),
    ...(spec?.args(read) ?? []).flatMap((a) => inArg(a, read(a.name)))].filter(isPattern);
  const exact = (spec?.args(read) ?? []).filter((a) => a.shape === 'pattern' && a.exact).map((a) => read(a.name)).filter((x) => x !== '');
  return [...new Set([...(typeof f.pattern === 'string' && f.pattern !== '' ? [f.pattern] : []), ...exact, ...found])];
}
/** The patterns in the conditions of messages. */
export const patternsInBranches = (branches: readonly Pick<DraftBranch, 'said'>[]): string[] => branches.flatMap((b) => (b.said ?? []).map((x) => x.text)).filter(isPattern);
/** Every pattern of a test. */
export function patternsOf(graders: readonly DraftGrader[], schemas: readonly (SchemaDraft | null)[] = [], branches: readonly Pick<DraftBranch, 'said'>[] = []): string[] {
  return [...new Set([...patternsInBranches(branches), ...cardsOf(graders).flatMap((c) => [...patternsIn(c.check), ...patternsInSchema(c.grader.schema)]), ...schemas.flatMap(patternsInSchema)])];
}

/** The simple meanings that a pattern can have. Everything else is a pattern of its own. */
export const PATTERN_FORMS = ['contains', 'line', 'starts', 'ends', 'word', 'wordStart', 'own'] as const;
export type PatternForm = (typeof PATTERN_FORMS)[number];
export interface ReadPattern { form: PatternForm; /** Any of them. */ texts: string[] }

const SPECIAL = /[\\*+?|{}[\]()^$.#]/g;
/** A text that stands for itself. Changing values stay as they are. */
const escaped = (text: string): string => piecesOf(text).map((p) => (p.value ? `{{${p.text}}}` : p.text.replace(SPECIAL, '\\$&'))).join('');
/** The text behind an escaped one. Null when something in it has a meaning. */
function plain(source: string): string | null {
  let result = '';
  for (const piece of piecesOf(source)) {
    if (piece.value) { result += `{{${piece.text}}}`; continue; }
    for (let i = 0; i < piece.text.length; i += 1) {
      const c = piece.text[i]!;
      if (c === '\\') { const next = piece.text[i + 1]; if (next === undefined || /[A-Za-z0-9]/.test(next)) return null; result += next; i += 1; } else if (/[*+?|{}[\]()^$.]/.test(c)) return null; else result += c;
    }
  }
  return result === '' ? null : result;
}
/** Parts between bars that belong to no group and are not escaped. */
function choices(source: string): string[] {
  const parts = [''];
  for (let i = 0; i < source.length; i += 1) {
    if (source[i] === '\\') { parts[parts.length - 1] += source.slice(i, i + 2); i += 1; } else if (source[i] === '|') parts.push(''); else parts[parts.length - 1] += source[i]!;
  }
  return parts;
}
const FORMS: Readonly<Record<Exclude<PatternForm, 'own'>, readonly [string, string]>> = { line: ['^', '$'], starts: ['^', ''], ends: ['', '$'], word: ['\\b', '\\b'], wordStart: ['\\b', ''], contains: ['', ''] };

/** What a pattern means in words, if it was made from texts. Writing it again gives the same pattern. */
export function readPattern(source: string): ReadPattern {
  for (const [form, [before, after]] of Object.entries(FORMS) as [Exclude<PatternForm, 'own'>, readonly [string, string]][]) {
    if (!source.startsWith(before) || !source.endsWith(after) || source.length <= before.length + after.length) continue;
    const inner = source.slice(before.length, source.length - after.length), group = /^\(\?:(.*)\)$/s.exec(inner);
    const texts = choices(group ? group[1]! : inner).map(plain);
    if (texts.every((x) => x !== null) && writePattern({ form, texts: texts as string[] }) === source) return { form, texts: texts as string[] };
  }
  return { form: source === '' ? 'contains' : 'own', texts: [source] };
}
export function writePattern({ form, texts }: ReadPattern): string {
  if (form === 'own') return texts[0] ?? '';
  if (texts.every((x) => x === '')) return '';
  const [before, after] = FORMS[form], inner = texts.map(escaped).join('|');
  return `${before}${texts.length > 1 ? `(?:${inner})` : inner}${after}`;
}

/** What a keyword means. A plain one is a text, or several with bars between them. */
export const readKeyword = (value: string): ReadPattern => (isPattern(value) ? readPattern(value.slice(3)) : { form: 'contains', texts: value.split('|') });
/** Plain when the texts allow it, because then marks such as different dashes count as the same. */
export function writeKeyword(read: ReadPattern): string {
  if (read.form === 'contains' && !read.texts.some((x) => x.includes('|')) && !isPattern(read.texts[0] ?? '')) return read.texts.join('|');
  const source = writePattern(read);
  return source === '' ? '' : `re:${source}`;
}
