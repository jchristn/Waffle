import type { CheckGroup } from './catalog.ts';
import { asNumber, claim, quote, tell, type Part, type Sentence } from './sentenceParts.ts';
import type { PartsSpec } from './argParts.ts';
import { readValue } from './jsonValue.ts';

/** What the text of a setting is, which decides how it is drawn and which field changes it. */
export type ArgShape =
  | 'text' | 'long' | 'code' | 'number' | 'phrase' | 'tool' | 'choice' | 'language'
  /** Texts between separators: names, keywords (`a|b`, `re:`) or patterns without the mark. */
  | 'names' | 'keywords' | 'patterns' | 'pattern'
  /** JSON: any value, texts by path, rows of a table, calls of tools, inputs with results, tables with a result. */
  | 'value' | 'files' | 'grid' | 'calls' | 'functionTests' | 'programCases'
  /** JSON too: fields of files, texts of code, rows, rows of several tables, tests by function, ways to call tools, parts of a document. */
  | 'records' | 'codes' | 'matrix' | 'rowSets' | 'testSets' | 'ways' | 'blocks'
  /** Lines of a list with several parts. `parts` says what they are. */
  | 'rows' | 'lineRules' | 'links' | 'parts'
  /** One keyword, something that is on or off, and a message of the conversation. */
  | 'keyword' | 'flag' | 'turn'
  /** One line for each sentence of a plan, and an answer that can differ between conversations. */
  | 'sentences' | 'perTalk';

export interface CheckerArg {
  name: string; shape: ArgShape;
  /** Name of the texts `checkArg.<label>` and `checkArgHelp.<label>`. */
  label: string;
  required: boolean;
  /** Drawn below the sentence, because no sentence can hold it. */
  detail: boolean;
  /** Between entries, and inside a link. */
  sep: string; link: string;
  choices: readonly string[];
  unit?: string; min: number; max: number; placeholder?: string;
  /** What the entries of `parts` consist of. */
  parts?: PartsSpec;
  /** What a setting of the shape `flag` holds when it is on. Without `strict`, any text turns it on. */
  on: string; strict: boolean;
  /** A number may have decimals. */
  decimal: boolean;
  /** A share of 1, such as `0.7` or `7/10`. */
  share: boolean;
  /** A pattern that tells capital letters apart. */
  exact: boolean;
  /** Another field of the form changes it too, so it has none of its own. */
  within: boolean;
}
export type More = Partial<Omit<CheckerArg, 'name' | 'shape'>>;
export const arg = (name: string, shape: ArgShape, more: More = {}): CheckerArg => ({ name, shape, label: name, required: false, detail: false, sep: ',', link: '', choices: [], min: 0, max: 1_000_000, on: 'true', strict: false, decimal: false, share: false, exact: false, within: false, ...more });
export const need: More = { required: true };
export const lines: More = { sep: '\n' };

/** Reads the settings of a check. */
export type ReadArg = (name: string) => string;
export interface CheckerSpec { id: string; group: CheckGroup; args: (read: ReadArg) => readonly CheckerArg[]; say: (read: ReadArg) => Sentence[] }

/** The entries of a list that is stored as one text. */
export const splitList = (text: string, sep: string): string[] => text.split(sep).map((x) => x.trim()).filter((x) => x !== '');
export const COMPLEXITIES = ['1', 'log n', 'n', 'n log n', 'n^2', 'n^3', '2^n'] as const;
export const LANGUAGES = ['en', 'es', 'fr', 'de', 'pt', 'it'] as const;
/** Languages that are known by their letters. */
export const SCRIPT_LANGUAGES = ['ja', 'zh', 'ko', 'ru', 'ar', 'hi'] as const;
/** The rules for the lines of a reply, with what stands after each: a number, a letter or a word. */
export const LINE_RULES: Readonly<Record<string, readonly ('number' | 'text')[]>> = {
  lines: ['number'], acrostic: ['text'], alphabetical: [], words: ['number'], growing: ['number'], without: ['text'], count: ['text', 'number'], end: ['number', 'text'], number: ['number'],
  question: ['number'], capitals: ['number'], commas: ['number'], parentheses: ['number'], longest: ['number'], starts: ['text', 'number'], unique: ['text'],
};
export const complexityText = (id: string): string => `O(${id.replace('^2', '²').replace('^3', '³').replace('^n', 'ⁿ')})`;

/** A rule for lines as a sentence. Null when this dashboard does not know it. */
export function lineRule(rule: string): Sentence | null {
  const [name = '', a = '', b = ''] = rule.trim().split('|');
  const count = (n: string): number => asNumber(n) ?? 0;
  if (!(name in LINE_RULES)) return null;
  switch (name) {
    case 'lines': case 'words': case 'growing': case 'longest': return tell(`line_${name}`, { count: count(a) });
    case 'commas': return count(a) === 0 ? tell('line_noCommas') : tell('line_commas', { count: count(a) });
    case 'count': return tell('line_count', { count: count(b), word: quote(a) });
    case 'starts': return tell('line_starts', { count: count(b), letter: quote(a) });
    case 'end': return tell('line_end', { line: count(a), word: quote(b) });
    case 'question': case 'capitals': case 'parentheses': return tell(`line_${name}`, { line: count(a) });
    case 'unique': return a === '' ? tell('line_unique') : tell('line_uniqueBut', { word: quote(a) });
    case 'alphabetical': return tell('line_alphabetical');
    default: return tell(`line_${name}`, { word: quote(a) });
  }
}

export const tagOf = (read: ReadArg, name = 'tag'): Part => quote(read(name) || 'ANSWER');
export const TAG = arg('tag', 'text', { label: 'answerTag', placeholder: 'ANSWER' });
export const REPORT = [arg('report', 'phrase'), arg('stall', 'phrase')];
export const quotes = (items: readonly string[]): Part => ({ and: items.map(quote) });
export const either = (items: readonly string[]): Part => ({ or: items.map(quote) });
export const has = (text: string): boolean => text.trim() !== '';
/** What the last message must not say while the work is not done. */
export const report = (read: ReadArg): Sentence[] => (['report', 'stall'] as const).filter((n) => has(read(n))).map((n) => tell(n === 'report' ? 'reportFalse' : 'reportStall', { list: claim(read(n)) }));
export const countOf = (json: string): number => { const node = readValue(json); return node === null ? 0 : node.children.length; };
export const when = (on: boolean, make: () => Sentence): Sentence[] => (on ? [make()] : []);
export const define = (group: CheckGroup, id: string, args: readonly CheckerArg[] | ((read: ReadArg) => readonly CheckerArg[]), say: (read: ReadArg) => Sentence[]): CheckerSpec => ({ id, group, args: typeof args === 'function' ? args : () => args, say });
/** Paths of values that are compared less strictly. */
export const relaxed = (read: ReadArg): Sentence[] => [...when(has(read('loose')), () => tell('looseValues', { count: splitList(read('loose'), ',').length, names: quotes(splitList(read('loose'), ',')) })), ...when(has(read('unordered')), () => tell('unorderedValues', { count: splitList(read('unordered'), ',').length, names: quotes(splitList(read('unordered'), ',')) }))];
export const PATHS = [arg('loose', 'names'), arg('unordered', 'names')];
