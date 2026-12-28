import type { PackCommandLine, PackDefinition, PackFinding, PackProgram, PackTaskCheck, PackTaskDefinition } from '../api/types.ts';
import { pair, row, type PairRow, type TextRow } from '../testcases/draft.ts';
import { newKey, numberText, type Keyed } from '../testcases/keys.ts';
import { readSchema, writeSchema, type SchemaDraft } from '../testcases/schema.ts';
import { joinCommand, splitCommand } from './command.ts';
import { freeFolder, rename, under, type Book } from './files.ts';

export const CHECK_TYPES = ['command', 'mutation', 'byteComparison', 'seededSet', 'rubric'] as const;
export type CheckType = (typeof CHECK_TYPES)[number];

export interface DraftCommand extends Keyed { line: string; exitCode: string; timeout: string }
export interface DraftMistake extends Keyed { id: string; file: string; find: string; replace: string }
export interface DraftPairFile extends Keyed { path: string; expected: string }
export interface DraftFinding extends Keyed { id: string; description: string; keywords: TextRow[] }
export interface DraftProgram extends Keyed { name: string; line: string; hint: string }

/** How a task is checked. The fields of every kind are there, so that trying another kind loses nothing. */
export interface DraftPackCheck {
  type: string;
  overlay: string | null;
  commands: DraftCommand[]; mistakes: DraftMistake[]; files: DraftPairFile[]; findings: DraftFinding[];
  minMatched: string; maxFalsePositives: string; matchAnywhere: boolean | null;
  sections: TextRow[]; verdicts: TextRow[]; verdictTag: string; verdictReader: string;
  rubric: string | null; schema: SchemaDraft; schemaName: string;
}
/** A task as the form holds it. The content of its files is in the book. */
export interface TaskDraft {
  id: string; title: string; difficulty: string; labels: PairRow[]; system: string; prompt: string;
  attachments: TextRow[]; setup: string | null;
  /** Null means every program of the pack. */
  programs: string[] | null;
  timeout: string; check: DraftPackCheck;
  /** Folder of the good solution, and the file with the good answer. */
  solution: string | null; answer: string | null;
}
export interface PackDraft {
  id: string; name: string; domain: string; description: string; fixture: string | null; variables: PairRow[]; programs: DraftProgram[];
  build: DraftCommand[]; test: DraftCommand[]; verdicts: TextRow[];
}

const rows = (list: readonly string[] | null | undefined): TextRow[] => (list ?? []).map((x) => row(x));
const some = <T>(list: T[]): T[] | null => (list.length > 0 ? list : null);
const texts = (list: readonly TextRow[]): string[] | null => some(list.map((x) => x.text));
const pairs = (map: Readonly<Record<string, string>> | null | undefined): PairRow[] => Object.entries(map ?? {}).map(([k, v]) => pair(k, v));
const mapOf = (list: readonly PairRow[]): Record<string, string> | null => (list.length > 0 ? Object.fromEntries(list.map((x) => [x.name, x.text])) : null);
const textOr = (text: string | null): string | null => (text === null || text === '' ? null : text);
const numberOr = (text: string): number | null => (text.trim() !== '' && Number.isInteger(Number(text)) ? Number(text) : null);

export const newCommand = (): DraftCommand => ({ key: newKey(), line: '', exitCode: '', timeout: '' });
export const newMistake = (n: number): DraftMistake => ({ key: newKey(), id: `mistake-${n}`, file: '', find: '', replace: '' });
export const newFinding = (): DraftFinding => ({ key: newKey(), id: '', description: '', keywords: [row()] });
export const newProgram = (): DraftProgram => ({ key: newKey(), name: '', line: '', hint: '' });

const toCommand = (c: PackCommandLine): DraftCommand => ({ key: newKey(), line: joinCommand([c.executable ?? '', ...(c.arguments ?? [])]), exitCode: numberText(c.expectedExitCode), timeout: numberText(c.timeoutSeconds) });
function fromCommand(c: DraftCommand): PackCommandLine {
  const [executable = '', ...args] = splitCommand(c.line).parts;
  return { executable, arguments: some(args), expectedExitCode: numberOr(c.exitCode), timeoutSeconds: numberOr(c.timeout) };
}
const toFinding = (f: PackFinding): DraftFinding => ({ key: newKey(), id: f.id ?? '', description: f.description ?? '', keywords: rows(f.keywords) });

export function toCheck(c: PackTaskCheck | null): DraftPackCheck {
  return {
    type: c?.type ?? '', overlay: c?.overlay ?? null, commands: (c?.commands ?? []).map(toCommand),
    mistakes: (c?.mutants ?? []).map((m) => ({ key: newKey(), id: m.id ?? '', file: m.file ?? '', find: m.find ?? '', replace: m.replace ?? '' })),
    files: (c?.files ?? []).map((f) => ({ key: newKey(), path: f.path ?? '', expected: f.expected ?? '' })), findings: (c?.seeded ?? []).map(toFinding),
    minMatched: numberText(c?.minMatched), maxFalsePositives: numberText(c?.maxFalsePositives), matchAnywhere: c?.matchAnywhere ?? null,
    sections: rows(c?.findingSections), verdicts: rows(c?.expectedVerdicts), verdictTag: c?.verdictTag ?? '', verdictReader: c?.verdictReader ?? '',
    rubric: c?.rubric ?? null, schema: readSchema(c?.outputSchemaJson), schemaName: c?.outputSchemaName ?? '',
  };
}
/** The check with the fields of its kind only. */
export function fromCheck(c: DraftPackCheck): PackTaskCheck {
  const is = (...types: CheckType[]) => types.includes(c.type as CheckType);
  const set = is('seededSet');
  return {
    type: textOr(c.type), overlay: is('command', 'mutation') ? c.overlay : null, commands: is('command', 'mutation') ? some(c.commands.map(fromCommand)) : null,
    mutants: is('mutation') ? some(c.mistakes.map(({ id, file, find, replace }) => ({ id, file, find, replace }))) : null,
    files: is('byteComparison') ? some(c.files.map(({ path, expected }) => ({ path, expected }))) : null,
    seeded: set ? c.findings.map((f) => ({ id: f.id, description: textOr(f.description), keywords: texts(f.keywords) })) : null,
    minMatched: set ? numberOr(c.minMatched) : null, maxFalsePositives: set ? numberOr(c.maxFalsePositives) : null, matchAnywhere: set ? c.matchAnywhere : null,
    findingSections: set ? texts(c.sections) : null, expectedVerdicts: set ? texts(c.verdicts) : null, verdictTag: set ? textOr(c.verdictTag) : null, verdictReader: set ? textOr(c.verdictReader) : null,
    rubric: is('rubric') ? c.rubric : null, outputSchemaJson: is('rubric') ? textOr(writeSchema(c.schema)) : null, outputSchemaName: is('rubric') ? textOr(c.schemaName) : null,
  };
}

export function toTaskDraft(t: PackTaskDefinition | null): TaskDraft {
  return {
    id: t?.id ?? '', title: t?.title ?? '', difficulty: t?.difficulty ?? '', labels: pairs(t?.labels), system: t?.system ?? '', prompt: t?.prompt ?? '', attachments: rows(t?.attachments), setup: t?.setup ?? null,
    programs: t?.toolchain ?? null, timeout: numberText(t?.timeoutSeconds), check: toCheck(t?.grader ?? null), solution: t?.reference?.overlay ?? null, answer: t?.reference?.output ?? null,
  };
}
export function fromTaskDraft(d: TaskDraft): PackTaskDefinition {
  return {
    id: textOr(d.id), title: d.title, labels: mapOf(d.labels), difficulty: textOr(d.difficulty), system: textOr(d.system), prompt: d.prompt, attachments: texts(d.attachments), setup: d.setup, toolchain: d.programs,
    timeoutSeconds: numberOr(d.timeout), grader: fromCheck(d.check), reference: d.solution === null && d.answer === null ? null : { overlay: d.solution, output: d.answer },
  };
}

const toProgram = (p: PackProgram): DraftProgram => ({ key: newKey(), name: p.name ?? '', line: joinCommand([p.executable ?? '', ...(p.arguments ?? [])]), hint: p.hint ?? '' });
function fromProgram(p: DraftProgram): PackProgram {
  const [executable = '', ...args] = splitCommand(p.line).parts;
  return { name: p.name, executable, arguments: some(args), hint: textOr(p.hint) };
}
export function toPackDraft(p: PackDefinition): PackDraft {
  return {
    id: p.id ?? '', name: p.name ?? '', domain: p.domain ?? '', description: p.description ?? '', fixture: p.fixture?.path ?? null, variables: pairs(p.environment), programs: (p.toolchain ?? []).map(toProgram),
    build: (p.checks?.build ?? []).map(toCommand), test: (p.checks?.test ?? []).map(toCommand), verdicts: rows(p.verdicts),
  };
}
export function fromPackDraft(d: PackDraft): PackDefinition {
  return {
    id: textOr(d.id), name: textOr(d.name), domain: textOr(d.domain), description: textOr(d.description), environment: mapOf(d.variables), fixture: d.fixture === null ? null : { path: d.fixture }, toolchain: some(d.programs.map(fromProgram)),
    checks: d.build.length + d.test.length > 0 ? { build: some(d.build.map(fromCommand)), test: some(d.test.map(fromCommand)) } : null, verdicts: texts(d.verdicts),
  };
}

/** The id that a title gives, as the server makes it. */
export function slugOf(title: string, taken: readonly string[]): string {
  const slug = title.normalize('NFKD').replace(/[\p{Mn}'\u2019]/gu, '').toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-/, '').slice(0, 48).replace(/-$/, '') || 'task';
  for (let n = 1; ; n += 1) { const id = n === 1 ? slug : `${slug}-${n}`; if (!taken.includes(id)) return id; }
}

/** Folder for the files of a task that has no id yet. The brackets make sure that no pack has it. */
export const NEW_HOME = 'tasks/(new)';
export const homeOf = (id: string): string => (id === '' ? NEW_HOME : `tasks/${id}`);

/** Gives a new task its id, and its files a folder with that name. */
export function settle(draft: TaskDraft, book: Book, id: string): { draft: TaskDraft; book: Book } {
  const home = freeFolder(book, `tasks/${id}`), to = <T extends string | null>(path: T): T => (path?.startsWith(`${NEW_HOME}/`) ? `${home}${path.slice(NEW_HOME.length)}` as T : path);
  let next = book;
  for (const { file } of under(book, NEW_HOME)) next = rename(next, file.path, to(file.path));
  const c = draft.check;
  return { book: next, draft: { ...draft, id, setup: to(draft.setup), attachments: draft.attachments.map((a) => ({ ...a, text: to(a.text) })), solution: to(draft.solution), answer: to(draft.answer), check: { ...c, overlay: to(c.overlay), rubric: to(c.rubric), files: c.files.map((f) => ({ ...f, expected: to(f.expected) })) } } };
}
