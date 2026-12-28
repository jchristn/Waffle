import fs from 'node:fs';
import path from 'node:path';
import { beforeAll, describe, expect, it } from 'vitest';
import type { PackDefinition, PackFileInfo, PackTaskDefinition } from '../../src/api/types.ts';
import { startI18n } from '../../src/i18n/index.ts';
import { joinCommand, splitCommand } from '../../src/packs/command.ts';
import { fromPackDraft, fromTaskDraft, homeOf, NEW_HOME, newFinding, settle, slugOf, toPackDraft, toTaskDraft } from '../../src/packs/draft.ts';
import { bookOf, duplicate, editsOf, freeFolder, freePath, pathWrong, remove, rename, under, upload, write } from '../../src/packs/files.ts';
import { packProblems, taskProblems } from '../../src/packs/problems.ts';
import { packProblemText } from '../../src/views/packs/packProblem.ts';

const root = path.resolve(import.meta.dirname, '..', '..', '..', 'packs');
type Json = Record<string, unknown>;
const packs = fs.readdirSync(root).filter((x) => fs.existsSync(path.join(root, x, 'waffle-pack.json'))).map((x) => ({ name: x, document: JSON.parse(fs.readFileSync(path.join(root, x, 'waffle-pack.json'), 'utf8')) as Json }));
const tasks = packs.flatMap((p) => (p.document.tasks as Json[]).map((x): [string, Json] => [`${p.name}/${String(x.id)}`, x]));

/** Leaves out what says nothing, as the server does. */
function plain(value: unknown): unknown {
  if (Array.isArray(value)) return value.map(plain);
  if (value === null || typeof value !== 'object') return value;
  return Object.fromEntries(Object.entries(value).filter(([, v]) => v !== null && v !== undefined).sort(([a], [b]) => (a < b ? -1 : 1)).map(([k, v]) => [k, plain(v)]));
}
/** A task of a document as the server sends it: the form of the answer is a text there. */
function sent(task: Json): PackTaskDefinition {
  const grader = { ...(task.grader as Json) };
  if (grader.outputSchema) { grader.outputSchemaJson = JSON.stringify(grader.outputSchema); delete grader.outputSchema; }
  return { ...task, grader } as unknown as PackTaskDefinition;
}
const readable = (t: PackTaskDefinition) => { const c = t.grader; return plain({ ...t, grader: c?.outputSchemaJson ? { ...c, outputSchemaJson: plain(JSON.parse(c.outputSchemaJson)) } : c }); };
const file = (name: string, more: Partial<PackFileInfo> = {}): PackFileInfo => ({ id: name, path: name, sizeBytes: 3, hash: name, text: true, byteOrderMark: false, lineEnding: 'lf', ...more });

beforeAll(() => startI18n('en'));

describe('the form of a pack', () => {
  it('finds the packs of this repository', () => { expect(packs.length).toBeGreaterThan(8); expect(tasks.length).toBeGreaterThan(80); });
  it.each(tasks)('gives back %s as it was', (_, task) => {
    const read = sent(task), draft = toTaskDraft(read);
    expect(readable(fromTaskDraft(draft))).toEqual(readable(read));
    expect(taskProblems(draft)).toEqual([]);
  });
  it.each(packs.map((p): [string, Json] => [p.name, p.document]))('gives back what %s says about itself', (_, document) => {
    const { schemaVersion: _schema, version: _version, tasks: _tasks, $schema: _link, ...rest } = document, draft = toPackDraft(rest as unknown as PackDefinition);
    expect(plain(fromPackDraft(draft))).toEqual(plain(rest));
    expect(packProblems(draft)).toEqual([]);
  });
  it('keeps the fields of another kind of check, and sends only those of the chosen one', () => {
    const draft = toTaskDraft(sent({ id: 'a', title: 'A', prompt: 'Do it.', grader: { type: 'command', overlay: 'x', commands: [{ executable: 'npm', arguments: ['test'] }] } }));
    draft.check.type = 'seededSet';
    draft.check.findings = [{ ...newFinding(), id: 'one', keywords: [{ key: 'k1', text: 'gone' }] }];
    expect(plain(fromTaskDraft(draft).grader)).toEqual({ type: 'seededSet', seeded: [{ id: 'one', keywords: ['gone'] }] });
    draft.check.type = 'command';
    expect(plain(fromTaskDraft(draft).grader)).toEqual({ type: 'command', overlay: 'x', commands: [{ executable: 'npm', arguments: ['test'] }] });
  });
  it('gives a task without programs an empty list, and one with all of them none', () => {
    expect(fromTaskDraft(toTaskDraft({ toolchain: [] } as unknown as PackTaskDefinition)).toolchain).toEqual([]);
    expect(fromTaskDraft(toTaskDraft({} as unknown as PackTaskDefinition)).toolchain).toBeNull();
  });
  it('names what is missing before the server does', () => {
    expect(taskProblems(toTaskDraft(null)).map((p) => p.path)).toEqual(['task.title', 'task.prompt', 'task.grader.type']);
    const draft = toTaskDraft(sent({ title: 'A', prompt: 'B', timeoutSeconds: 1, labels: { a: '1' }, grader: { type: 'command', commands: [] } }));
    expect(taskProblems(draft)).toEqual([{ path: 'task.grader.commands', key: 'testProblem.oneEntry' }]);
    draft.check.commands = [{ key: 'k1', line: 'npm "test', exitCode: '1.5', timeout: '0' }, { key: 'k2', line: ' ', exitCode: '', timeout: '' }];
    draft.labels.push({ ...draft.labels[0]!, key: 'k99' });
    draft.timeout = '86401';
    expect(taskProblems(draft).map((p) => `${p.path} ${p.key}`)).toEqual(['task.timeoutSeconds validation.range', 'task.labels[1].name testProblem.twice', 'task.grader.commands[0] testProblem.quoteOpen', 'task.grader.commands[0].expectedExitCode validation.integer', 'task.grader.commands[0].timeoutSeconds validation.range', 'task.grader.commands[1] validation.required']);
  });
  it('makes short names from titles as the server does', () => {
    expect(slugOf('Fix the total, please!', [])).toBe('fix-the-total-please');
    expect(slugOf('Caf\u00e9 cr\u00e8me', ['cafe-creme'])).toBe('cafe-creme-2');
    expect(slugOf('\u4fee\u590d', [])).toBe('task');
    expect(slugOf(`${'long '.repeat(20)}`, []).length).toBeLessThanOrEqual(48);
  });
  it('gives the files of a new task a folder with its name', () => {
    const draft = toTaskDraft(null), book = write(write(bookOf([file('tasks/fix/setup/a.py')]), `${NEW_HOME}/setup/b.py`, 'b'), `${NEW_HOME}/answer.md`, 'yes');
    draft.setup = `${NEW_HOME}/setup`; draft.answer = `${NEW_HOME}/answer.md`; draft.check.overlay = draft.setup;
    const done = settle(draft, book, 'fix');
    expect([...done.book.keys()]).toEqual(['tasks/fix/setup/a.py', 'tasks/fix-2/setup/b.py', 'tasks/fix-2/answer.md']);
    expect([done.draft.id, done.draft.setup, done.draft.answer, done.draft.check.overlay]).toEqual(['fix', 'tasks/fix-2/setup', 'tasks/fix-2/answer.md', 'tasks/fix-2/setup']);
    expect(homeOf('')).toBe(NEW_HOME);
  });
});

describe('a command in one line', () => {
  it.each<[string, string[]]>([['npm test', ['npm', 'test']], ['  a   b ', ['a', 'b']], ['python3 -c "print(1, 2)"', ['python3', '-c', 'print(1, 2)']], ['a "" b', ['a', '', 'b']], ['a "say \\"hi\\"" c:\\x\\y', ['a', 'say "hi"', 'c:\\x\\y']], ["a 'b c'", ['a', "'b", "c'"]], ['--name="a b"', ['--name=a b']]])('reads %s', (line, parts) => expect(splitCommand(line)).toEqual({ parts, open: false }));
  it('says when a quote stays open', () => expect(splitCommand('a "b').open).toBe(true));
  it.each([[['x', '']], [['x', 'a"b\\"c']], [['x', 'ends with \\']], [['x', 'a\nb\tc']], [['x', '\\\\server\\share', '\\', '"']], [['x', "it's $HOME && rm *"]]])('writes %j so that it reads the same', (parts) => expect(splitCommand(joinCommand(parts)).parts).toEqual(parts));
});

describe('the files of a pack', () => {
  const base = [file('waffle-pack.json'), file('a.txt'), file('b/c.txt', { lineEnding: 'crlf', byteOrderMark: true }), file('b/d.bin', { text: false })], book = bookOf(base);
  it('leaves the document to the forms', () => expect([...book.keys()]).toEqual(['a.txt', 'b/c.txt', 'b/d.bin']));
  it('sends nothing without a change, also after typing the old text again', () => {
    expect(editsOf(book, base)).toEqual([]);
    expect(editsOf(write(write(book, 'a.txt', 'new'), 'a.txt', 'old', 'old'), base)).toEqual([]);
    expect(editsOf(write(write(book, 'b/c.txt', 'x'), 'b/c.txt', 'a\nb', 'a\r\nb'), base)).toEqual([]);
  });
  it('keeps the line endings and the first mark of a file', () => expect(editsOf(write(book, 'b/c.txt', 'a\nb'), base)).toMatchObject([{ path: 'b/c.txt', content: '\uFEFFa\r\nb', delete: false }]));
  it('moves, copies, deletes and uploads', () => {
    expect(editsOf(rename(book, 'b/d.bin', 'e.bin'), base)).toMatchObject([{ path: 'b/d.bin', delete: true }, { path: 'e.bin', from: 'b/d.bin' }]);
    expect(editsOf(duplicate(book, 'a.txt', 'z.txt'), base)).toMatchObject([{ path: 'z.txt', from: 'a.txt' }]);
    expect(editsOf(remove(book, ['a.txt']), base)).toMatchObject([{ path: 'a.txt', delete: true }]);
    expect(editsOf(upload(book, 'n.bin', new Uint8Array([0, 255])), base)).toMatchObject([{ path: 'n.bin', content: 'AP8=', encoding: 'base64' }]);
    expect(upload(book, 'n.bin', new Uint8Array([0, 255])).get('n.bin')!.text).toBe(false);
    expect(upload(book, 'n.txt', new TextEncoder().encode('h\u00e9')).get('n.txt')!.text).toBe(true);
  });
  it('does not delete a file twice after somebody else did', () => expect(editsOf(remove(book, ['a.txt']), base, base.filter((f) => f.path !== 'a.txt'))).toEqual([]));
  it('finds free names and the files of a folder', () => {
    expect(freePath(book, 'A.txt')).toBe('A-2.txt');
    expect(freePath(book, 'b/c.txt')).toBe('b/c-2.txt');
    expect(freeFolder(book, 'b')).toBe('b-2');
    expect(under(book, 'b').map((x) => x.name)).toEqual(['c.txt', 'd.bin']);
    expect(under(book, null)).toEqual([]);
  });
  it.each(['', '../a', 'a/../b', './a', '/a', 'a//b', 'a/', 'C:/a', 'a\\b', '.git/config', 'a/.git/x', 'a.', 'a ', 'a\u0000b', 'a:b', 'x'.repeat(513)])('refuses the path %j', (x) => expect(pathWrong(x)).toBe(true));
  it.each(['a', 'a/b.txt', '.gitignore', 'a b/c-d_e.f', '\u00e9/\u4fee.md'])('takes the path %j', (x) => expect(pathWrong(x)).toBe(false));
});

describe('problems of a pack', () => {
  const text = (code: string, parameters: Record<string, string> = {}) => packProblemText({ field: 'x', code, message: 'raw', parameters }).replace(/[\u2068\u2069]/g, '');
  it('are sentences with their values', () => {
    expect(text('packTextMissing', { file: 'a.py' })).toBe('This text is not in the file a.py.');
    expect(text('packFileTooLarge', { limit: '8388608' })).toBe('A file may have at most 8,388,608 bytes.');
    expect(text('packFileMissing', { value: 'x.md', path: 'tasks/a' })).toBe('tasks/a: The pack has no file x.md.');
  });
});
