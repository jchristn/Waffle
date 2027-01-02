import { splitList } from './checkerKit.ts';

/** What one part of an entry is, which decides its field. */
export interface PartSpec {
  kind: 'text' | 'keyword' | 'number' | 'choice' | 'tool' | 'list';
  /** Name of the texts `checkPart.<label>` and `checkPartHelp.<label>`. */
  label: string;
  optional?: boolean;
  /** Values of a choice, with the texts `partChoice.<group>_<value>`. */
  choices?: readonly string[]; group?: string;
  min?: number; max?: number; decimal?: boolean; placeholder?: string;
  /** Between the entries of a list. */
  sep?: string;
  /** What the text must look like. */
  form?: Pick<RegExp, 'test'>; problem?: string;
}

/** How one line of a setting is taken apart and put together again. Writing what was read gives the same line. */
export interface PartsSpec {
  read: (text: string) => string[];
  write: (parts: readonly string[]) => string;
  columns: (parts: readonly string[]) => readonly PartSpec[];
  /** Signs that no part can have, because they stand between the parts. */
  cut: readonly string[];
  /** A new entry. */
  fresh: string;
  /** The parts of another first choice mean something else, so they go away with it. */
  resets?: boolean;
}

const has = (text: string | undefined): boolean => text !== undefined && text.trim() !== '';
/** `text` in two parts at the first place of `sign`. */
function halves(text: string, sign: string): string[] {
  const at = text.indexOf(sign);
  return at < 0 ? [text.trim(), ''] : [text.slice(0, at).trim(), text.slice(at + sign.length).trim()];
}

export const FIELD_KINDS = ['number', 'name', 'path', 'source', 'verdict'] as const;
/** A line that the reply must have: `TAG|kind|expected|options`. */
export const FIELD_PARTS: PartsSpec = {
  read: (text) => { const all = text.split('|').map((x) => x.trim()); return [...all, '', '', ''].slice(0, Math.max(3, all.length)); },
  write: (parts) => parts.join('|'),
  columns: (p) => [{ kind: 'text', label: 'fieldTag' }, { kind: 'choice', label: 'fieldKind', choices: FIELD_KINDS, group: 'field' }, { kind: 'text', label: 'fieldExpected' }, ...(p[1] === 'name' || has(p[3]) ? [{ kind: 'list', label: 'fieldOptions', sep: ';', optional: p[1] !== 'name' } as const] : [])],
  cut: ['|'], fresh: '|number|',
};

export const RULE_KINDS_OF_POOLS = ['min', 'max', 'times', 'more', 'multiple', 'sum', 'summax', 'different'] as const;
/** A rule about the sizes of several pools: `kind pool,pool number`. */
export const POOL_RULE: PartsSpec = {
  read: (text) => { const all = text.trim().split(/\s+/); return all.length === 3 ? all : [...text.split(' '), '', ''].slice(0, 3); },
  write: (p) => `${p[0] ?? ''} ${(p[1] ?? '').replace(/\s+/g, '')} ${p[0] === 'different' && !has(p[2]) ? '0' : (p[2] ?? '').trim()}`,
  columns: (p) => [{ kind: 'choice', label: 'poolRule', choices: RULE_KINDS_OF_POOLS, group: 'pool' }, { kind: 'list', label: 'poolNames', sep: ',' }, ...(p[0] === 'different' ? [] : [{ kind: 'number', label: 'poolNumber', min: 0, max: 1_000_000 } as const])],
  cut: [' '], fresh: 'min  1',
};

export const VALUE_FORMS = ['name', 'number', 'span', 'date'] as const;
export const SPAN_UNITS = ['seconds', 'minutes', 'hours', 'days'] as const;
/** A value that a reply can write in several ways: `name:a|b`, `number:1200`, `span:45:minutes` or `date:03-14`. */
export const VALUE_PARTS: PartsSpec = {
  read: (text) => { const [form = '', rest = ''] = halves(text, ':'); return form === 'span' ? [form, ...halves(rest, ':')] : [form, rest]; },
  write: (p) => (p[0] === 'span' ? `span:${p[1] ?? ''}${has(p[2]) ? `:${p[2]}` : ''}` : `${p[0] ?? ''}:${p[1] ?? ''}`),
  columns: (p) => [{ kind: 'choice', label: 'valueForm', choices: VALUE_FORMS, group: 'value' },
    ...(p[0] === 'number' ? [{ kind: 'number', label: 'valueNumber', decimal: true, min: -1e12, max: 1e12 } as const] : p[0] === 'span' ? [{ kind: 'number', label: 'valueSpan', decimal: true, min: 0, max: 1e12 } as const, { kind: 'choice', label: 'valueUnit', choices: SPAN_UNITS, group: 'unit', optional: true } as const]
      : p[0] === 'date' ? [{ kind: 'text', label: 'valueDate', placeholder: '03-14', form: /^(\d{4}-)?(0[1-9]|1[0-2])-\d{2}$/, problem: 'testProblem.date' } as const] : [{ kind: 'keyword', label: 'valueName' } as const])],
  cut: [], fresh: 'name:', resets: true,
};

/** An answer and the one that must follow from it: `Earlier => Later`. */
export const THEN_PARTS: PartsSpec = {
  read: (text) => halves(text, '=>'), write: (p) => `${p[0] ?? ''} => ${p[1] ?? ''}`.trim(),
  columns: () => [{ kind: 'text', label: 'thenFirst' }, { kind: 'text', label: 'thenSecond' }], cut: ['=>'], fresh: '=>',
};
/** A share of 1, as a number with a point or as a fraction. */
export const SHARE: Pick<RegExp, 'test'> = { test: (text) => { const found = /^\s*(\d*\.?\d+)\s*(?:\/\s*([1-9]\d*)\s*)?$/.exec(text); return found !== null && Number(found[1]) / Number(found[2] ?? 1) <= 1; } };
/** An answer with its chance: `Harbor=7/10`. */
export const CHANCE_PARTS: PartsSpec = {
  read: (text) => halves(text, '='), write: (p) => `${p[0] ?? ''}=${p[1] ?? ''}`,
  columns: () => [{ kind: 'text', label: 'chanceName' }, { kind: 'text', label: 'chanceShare', placeholder: '7/10', form: SHARE, problem: 'testProblem.share' }], cut: [',', '='], fresh: '=',
};

/** How many bullet points stand below another: `every:3:2` or `letter:a`. */
export const SUBS_PARTS: PartsSpec = {
  read: (text) => text.split(':').map((x) => x.trim()), write: (p) => (p[0] === '' ? '' : p.join(':')),
  columns: (p) => [{ kind: 'choice', label: 'subsKind', choices: ['every', 'letter'], group: 'subs', optional: true },
    ...(p[0] === 'every' ? [{ kind: 'number', label: 'subsStep', min: 1, max: 1000 } as const, { kind: 'number', label: 'subsCount', min: 0, max: 1000 } as const] : p[0] === 'letter' ? [{ kind: 'text', label: 'subsLetter', form: /^\p{Ll}$/u, problem: 'testProblem.smallLetter' } as const] : [])],
  cut: [':'], fresh: '', resets: true,
};

/** A call that is not allowed: the tool, and a text that it must not hand over. */
export const CALL_PARTS: PartsSpec = {
  read: (text) => halves(text, ' '), write: (p) => `${p[0] ?? ''}${has(p[1]) ? ` ${p[1]}` : ''}`,
  columns: () => [{ kind: 'tool', label: 'bannedTool' }, { kind: 'text', label: 'bannedText', optional: true }], cut: [], fresh: '',
};
/** Where facts must stand: `reply`, `file:path` or `calls:tool,tool`. */
export const PLACE_PARTS: PartsSpec = {
  read: (text) => (text.includes(':') ? halves(text, ':') : [text]), write: (p) => (p[0] === 'file' || p[0] === 'calls' ? `${p[0]}:${p[1] ?? ''}` : p[0] ?? ''),
  columns: (p) => [{ kind: 'choice', label: 'placeKind', choices: ['reply', 'file', 'calls'], group: 'place', optional: true }, ...(p[0] === 'file' ? [{ kind: 'text', label: 'placeFile' } as const] : p[0] === 'calls' ? [{ kind: 'list', label: 'placeTools', sep: ',' } as const] : [])],
  cut: [], fresh: '', resets: true,
};

/** The entries of a setting, each in its parts. */
export const entriesOf = (spec: PartsSpec, text: string, sep: string): string[][] => (sep === '' ? (text.trim() === '' ? [] : [text]) : splitList(text, sep)).map(spec.read);
