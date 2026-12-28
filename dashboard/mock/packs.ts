import { createHash } from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { record } from './contract.ts';
import type { Store } from './data.ts';

type Json = Record<string, unknown>;
export interface PackIssue { field: string; code: string; parameters?: Record<string, string> }
interface Edit { path: string; content?: string | null; encoding?: string | null; from?: string | null; delete?: boolean }
interface Stored { pack: Json; tasks: Json[]; files: Map<string, Buffer>; version: number; comments: Set<string>; approved: boolean }
/** What a request does to a pack, before anything is stored. */
export interface Change { pack?: Json | null; order?: string[] | null; edits?: Edit[] | null }

const MANIFEST = 'waffle-pack.json';
const ROOT = path.resolve(import.meta.dirname, '../../packs');
const bare = (kind: string, values: Json): Json => { const { id, ...rest } = record(kind, values); return 'id' in values ? { id, ...rest } : rest; };
const command = (c: Json): Json => bare('PackCommandLine', c);
const commands = (list: unknown): Json[] | null => (list ? (list as Json[]).map(command) : null);
const define = (p: Json): Json => {
  const checks = p.checks as Json | null | undefined;
  return bare('PackDefinition', { id: p.id ?? null, name: p.name, domain: p.domain, description: p.description, environment: p.environment, verdicts: p.verdicts, fixture: p.fixture ? bare('PackStartFolder', p.fixture as Json) : null, toolchain: p.toolchain ? (p.toolchain as Json[]).map((x) => bare('PackProgram', x)) : null, checks: checks ? bare('PackCheckCommands', { build: commands(checks.build), test: commands(checks.test) }) : null });
};
function defineCheck(c: Json): Json {
  const { outputSchema, ...rest } = c;
  return bare('PackTaskCheck', { ...rest, ...(outputSchema ? { outputSchemaJson: JSON.stringify(outputSchema) } : {}), commands: commands(c.commands), mutants: c.mutants ? (c.mutants as Json[]).map((x) => bare('PackMistake', x)) : null, files: c.files ? (c.files as Json[]).map((x) => bare('PackFilePair', x)) : null, seeded: c.seeded ? (c.seeded as Json[]).map((x) => bare('PackFinding', x)) : null });
}
const defineTask = (t: Json): Json => bare('PackTaskDefinition', { ...t, id: t.id ?? null, grader: t.grader ? defineCheck(t.grader as Json) : null, reference: t.reference ? bare('PackSolution', t.reference as Json) : null });

const CART = 'def total(items):\n    result = 0\n    for i in range(1, len(items)):\n        result += items[i].price\n    return result\n';
const TESTS = 'from shop.cart import total\n\n\ndef test_total_of_two():\n    assert total([Item(2), Item(3)]) == 5\n';
const SHOP: { pack: Json; tasks: Json[]; files: Record<string, string | Buffer> } = {
  pack: {
    id: 'shop', name: 'Shop service', domain: 'code', description: 'A small web shop with a cart, orders and discounts.', environment: { PYTHONDONTWRITEBYTECODE: '1' }, fixture: { path: 'fixture' },
    toolchain: [{ name: 'python3', executable: 'python3', arguments: ['--version'], hint: 'Python 3.9 or later' }, { name: 'node', executable: 'node', arguments: ['--version'] }], checks: { test: [{ executable: 'python3', arguments: ['-m', 'pytest', 'tests'] }] }, verdicts: ['PASS', 'NEEDS_REVISION'],
  },
  tasks: [
    { id: 'fix-total', title: 'Correct the total of a cart', prompt: 'The total of a cart is wrong: the first item is missing. Find the reason in shop/cart.py, correct it and run the tests.', system: 'You work in a small Python repository.', labels: { role: 'implementer' }, difficulty: 'easy', toolchain: ['python3'], timeoutSeconds: 600, setup: 'tasks/fix-total/setup', grader: { type: 'command', overlay: 'tasks/fix-total/grading', commands: [{ executable: 'python3', arguments: ['-m', 'pytest', 'tests', '-k', 'total and not slow'], timeoutSeconds: 120 }] }, reference: { overlay: 'tasks/fix-total/reference' } },
    { id: 'add-discount', title: 'Write tests for the discount', prompt: 'Write tests for shop/discount.py. Cover also what goes wrong.', grader: { type: 'mutation', commands: [{ executable: 'python3', arguments: ['-m', 'pytest', 'tests'] }], mutants: [{ id: 'wrong-sign', file: 'shop/discount.py', find: 'price - part', replace: 'price + part' }, { id: 'no-limit', file: 'shop/discount.py', find: 'min(percent, 100)', replace: 'percent' }] }, reference: { overlay: 'tasks/add-discount/reference' } },
    { id: 'rename-field', title: 'Rename a field in the settings', prompt: 'Rename the setting currency to money in settings.ini. Change nothing else, also not the line endings.', grader: { type: 'byteComparison', files: [{ path: 'settings.ini', expected: 'tasks/rename-field/expected/settings.ini' }] }, reference: { overlay: 'tasks/rename-field/expected' } },
    { id: 'review-diff', title: 'Review a change of the cart', prompt: 'Review the change below. List each problem under Findings and end with VERDICT: PASS or VERDICT: NEEDS_REVISION.', attachments: ['tasks/review-diff/change.diff'], grader: { type: 'seededSet', seeded: [{ id: 'negative', description: 'A quantity below zero is accepted.', keywords: ['negative', 'below zero'] }, { id: 'rounding', description: 'The price is rounded too early.', keywords: ['round'] }], minMatched: 1, maxFalsePositives: 2, expectedVerdicts: ['NEEDS_REVISION'], findingSections: ['Findings'] }, reference: { output: 'tasks/review-diff/answer.md' } },
    { id: 'plan-import', title: 'Plan the import of orders', prompt: 'Turn the request below into a plan of two or more steps.', attachments: ['tasks/plan-import/request.md'], toolchain: [], grader: { type: 'rubric', rubric: 'tasks/plan-import/rubric.md', outputSchema: { type: 'object', properties: { summary: { type: 'string', minLength: 1 }, steps: { type: 'array', minItems: 2, items: { type: 'string' } } }, required: ['summary', 'steps'] } }, reference: { output: 'tasks/plan-import/answer.json' } },
    { id: 'describe-shop', title: 'Describe the shop', prompt: 'Describe in five sentences what this repository does.', grader: { type: 'rubric', rubric: 'tasks/describe-shop/rubric.md' } },
  ],
  files: {
    'fixture/shop/cart.py': CART.replace('range(1, ', 'range('), 'fixture/shop/discount.py': 'def reduce(price, percent):\n    part = price * min(percent, 100) / 100\n    return price - part\n', 'fixture/tests/test_cart.py': TESTS, 'fixture/settings.ini': '[shop]\r\ncurrency = EUR\r\n', 'fixture/logo.png': Buffer.from([0x89, 0x50, 0x4e, 0x47, 0, 1, 2, 3]), 'fixture/README.md': '# Shop\n\nA small web shop.\n',
    'tasks/fix-total/setup/shop/cart.py': CART, 'tasks/fix-total/grading/tests/test_total.py': 'def test_first_item_counts():\n    assert total([Item(2)]) == 2\n', 'tasks/fix-total/reference/shop/cart.py': CART.replace('range(1, ', 'range('),
    'tasks/add-discount/reference/tests/test_discount.py': 'def test_reduces():\n    assert reduce(10, 50) == 5\n\n\ndef test_limit():\n    assert reduce(10, 200) == 0\n', 'tasks/rename-field/expected/settings.ini': '[shop]\r\nmoney = EUR\r\n',
    'tasks/review-diff/change.diff': '-    quantity = max(0, quantity)\n+    quantity = quantity\n', 'tasks/review-diff/answer.md': '## Findings\n\n- A negative quantity is accepted.\n- The code rounds too early.\n\nVERDICT: NEEDS_REVISION\n',
    'tasks/plan-import/request.md': 'We want to import orders from a file.\n', 'tasks/plan-import/rubric.md': 'The plan passes when every step can be checked on its own.\n', 'tasks/plan-import/answer.json': '{\n  "summary": "Import orders from a file.",\n  "steps": ["Read the file", "Store the orders"]\n}\n', 'tasks/describe-shop/rubric.md': 'The description names the cart, orders and discounts.\n',
  },
};

const isText = (b: Buffer): boolean => !b.includes(0) && Buffer.from(b.toString('utf8'), 'utf8').equals(b);
const under = (files: ReadonlyMap<string, Buffer>, folder: unknown): string[] => (typeof folder === 'string' ? [...files.keys()].filter((f) => f.startsWith(`${folder}/`)) : []);
const unsafe = (p: string): boolean => p === '' || /[\\:*?"<>|]/.test(p) || p.split('/').some((x) => x === '' || x.endsWith('.') || x.endsWith(' ') || x === '.git');
const idOf = (p: string): string => `file_${createHash('sha256').update(p).digest('hex').slice(0, 12)}`;

/** Every file that a task uses, as the real server finds them. */
function usedBy(t: Json, files: ReadonlyMap<string, Buffer>): string[] {
  const g = (t.grader ?? {}) as Json, r = (t.reference ?? {}) as Json;
  return [...new Set([...under(files, t.setup), ...under(files, g.overlay), ...under(files, r.overlay), ...((t.attachments ?? []) as string[]), ...((g.files ?? []) as Json[]).map((f) => String(f.expected)), ...[g.rubric, r.output].filter((x): x is string => typeof x === 'string')])].filter((x) => files.has(x)).sort();
}
function apply(files: ReadonlyMap<string, Buffer>, edits: readonly Edit[], found: PackIssue[]): Map<string, Buffer> {
  const next = new Map(files);
  for (const e of edits) if (e.delete) next.delete(e.path);
  for (const e of edits) {
    if (e.delete) continue;
    if (unsafe(e.path) || e.path === MANIFEST) { found.push({ field: 'files', code: 'packPathUnsafe', parameters: { path: e.path, value: e.path } }); continue; }
    next.set(e.path, e.from ? files.get(e.from) ?? Buffer.alloc(0) : Buffer.from(e.content ?? '', e.encoding === 'base64' ? 'base64' : 'utf8'));
  }
  return next;
}

/** A few of the problems that the real server finds, with the same places and codes. */
function taskIssues(t: Json, pack: Json, files: ReadonlyMap<string, Buffer>, at = 'task'): PackIssue[] {
  const found: PackIssue[] = [], g = t.grader as Json | null, add = (field: string, code: string, parameters?: Record<string, string>) => found.push({ field: `${at}.${field}`, code, ...(parameters ? { parameters } : {}) });
  const programs = ((pack.toolchain ?? []) as Json[]).map((x) => x.name);
  for (const k of ['title', 'prompt']) if (!String(t[k] ?? '').trim()) add(k, 'packRequired');
  ((t.toolchain ?? []) as string[]).forEach((x, i) => { if (!programs.includes(x)) add(`toolchain[${i}]`, 'packToolUnknown', { value: x }); });
  if (!g) { add('grader', 'packRequired'); return found; }
  const start = new Map([...under(files, (pack.fixture as Json | null)?.path).map((f): [string, string] => [f.slice(String((pack.fixture as Json).path).length + 1), f]), ...under(files, t.setup).map((f): [string, string] => [f.slice(String(t.setup).length + 1), f])]);
  if (g.type === 'command' || g.type === 'mutation') if (!((g.commands ?? []) as Json[]).length) add('grader.commands', 'packListEmpty');
  if (g.type === 'mutation') {
    if (!((g.mutants ?? []) as Json[]).length) add('grader.mutants', 'packListEmpty');
    ((g.mutants ?? []) as Json[]).forEach((m, i) => { const file = start.get(String(m.file)); if (!file) add(`grader.mutants[${i}].file`, 'packChangedFileMissing', { value: String(m.file) }); else if (!files.get(file)!.toString('utf8').includes(String(m.find))) add(`grader.mutants[${i}].find`, 'packTextMissing', { file: String(m.file) }); });
  }
  if (g.type === 'byteComparison' && !((g.files ?? []) as Json[]).length) add('grader.files', 'packListEmpty');
  if (g.type === 'seededSet') {
    const seeded = (g.seeded ?? []) as Json[], verdicts = (g.expectedVerdicts ?? []) as string[];
    if (seeded.length + verdicts.length === 0) add('grader', 'packPassesAlways');
    if (Number(g.minMatched ?? 0) > seeded.length) add('grader.minMatched', 'packTooManyNeeded', { max: String(seeded.length) });
    seeded.forEach((s, i) => { if (!/^[a-z0-9-]+$/.test(String(s.id ?? ''))) add(`grader.seeded[${i}].id`, 'packIdInvalid'); });
    verdicts.forEach((v, i) => { if (!((pack.verdicts ?? []) as string[]).includes(v)) add(`grader.expectedVerdicts[${i}]`, 'packVerdictUnknown', { value: v }); });
  }
  if (g.type === 'rubric' && !files.has(String(g.rubric))) add('grader.rubric', 'packRequired');
  return found;
}
function packIssues(p: Json): PackIssue[] {
  const found: PackIssue[] = [];
  if (!/^[a-z0-9-]{1,64}$/.test(String(p.id ?? ''))) found.push({ field: 'pack.id', code: 'packIdInvalid' });
  Object.keys((p.environment ?? {}) as Json).forEach((k) => { if (!/^[A-Za-z_]\w*$/.test(k)) found.push({ field: `pack.environment.${k}`, code: 'packVariableInvalid', parameters: { value: k } }); });
  return found;
}
/** Compares an answer with the findings and verdicts, much like the real server. */
function compare(g: Json, answer: string): Json {
  const rows = answer.split('\n').filter((x) => /^\s*([-*]|\d+\.)\s/.test(x)), hit = (s: Json, x: string) => ((s.keywords ?? []) as string[]).some((k) => x.toLowerCase().includes(k.toLowerCase()));
  const seeded = (g.seeded ?? []) as Json[], matched = seeded.filter((s) => rows.some((x) => hit(s, x))), wrong = rows.filter((x) => !seeded.some((s) => hit(s, x))).map((x) => x.replace(/^\s*([-*]|\d+\.)\s+/, ''));
  const verdict = new RegExp(`^${String(g.verdictTag ?? 'VERDICT')}:\\s*(\\w+)`, 'm').exec(answer)?.[1] ?? null, wanted = (g.expectedVerdicts ?? []) as string[];
  const passed = matched.length >= Number(g.minMatched ?? seeded.length) && wrong.length <= Number(g.maxFalsePositives ?? 0) && (wanted.length === 0 || (verdict !== null && wanted.includes(verdict)));
  return bare('PackReplyResult', { passed, matched: matched.map((s) => s.id), missed: seeded.filter((s) => !matched.includes(s)).map((s) => s.id), wrongFindings: wrong, verdict, reason: passed ? 'ok' : 'not enough' });
}

/** The packs of the mock with their files. One comes from this repository, as with the real server. */
export class PackStore {
  private readonly store: Store;
  private readonly packs = new Map<string, Stored>();
  constructor(store: Store) {
    this.store = store;
    this.packs.set('pack_shop', { pack: define(SHOP.pack), tasks: SHOP.tasks.map(defineTask), files: new Map(Object.entries(SHOP.files).map(([k, v]) => [k, Buffer.from(v as string)])), version: 3, comments: new Set(['rename-field']), approved: true });
    this.touch('pack_shop', store.find('Pack', 'pack_shop')?.hash as string);
    const folder = path.join(ROOT, 'python'), document = JSON.parse(fs.readFileSync(path.join(folder, MANIFEST), 'utf8')) as Json, files = new Map<string, Buffer>();
    for (const f of fs.readdirSync(folder, { recursive: true, withFileTypes: true })) if (f.isFile() && f.name !== MANIFEST) { const full = path.join(f.parentPath, f.name); files.set(path.relative(folder, full).replaceAll('\\', '/'), fs.readFileSync(full)); }
    this.packs.set('pck_builtin_python', { pack: define(document), tasks: (document.tasks as Json[]).map(defineTask), files, version: Number(document.version), comments: new Set(), approved: false });
    store.add('Pack', { id: 'pck_builtin_python', tenantId: '', builtIn: true, name: document.name, description: document.description, valid: true, createdUtc: '2026-07-01T00:00:00.000Z', updatedUtc: '2026-07-01T00:00:00.000Z' });
    this.touch('pck_builtin_python');
  }
  private touch(id: string, hash?: string): void {
    const row = this.store.find('Pack', id)!, x = this.packs.get(id)!, all = createHash('sha256').update(JSON.stringify([x.pack, x.tasks, x.version]));
    for (const k of [...x.files.keys()].sort()) all.update(k).update(x.files.get(k)!);
    const problems = this.issues(x);
    Object.assign(row, { hash: hash ?? all.digest('hex'), version: String(x.version), language: x.pack.domain, fileCount: x.files.size + 1, sizeBytes: [...x.files.values()].reduce((n, b) => n + b.length, 900), taskCount: x.tasks.length, valid: problems.length === 0, errors: problems.map((p) => `${p.field}: ${p.code}`) });
    this.store.tables.set('PackFile', this.store.all('PackFile').filter((f) => f.packId !== id));
    for (const f of this.infos(x)) this.store.add('PackFile', { id: f.id, packId: id, tenantId: row.tenantId, path: f.path, sizeBytes: f.sizeBytes, hash: f.hash, createdUtc: row.createdUtc });
  }
  private issues(x: Stored): PackIssue[] {
    return [...packIssues(x.pack), ...(x.tasks.length === 0 ? [{ field: 'tasks', code: 'packListEmpty' }] : []), ...x.tasks.flatMap((t) => taskIssues(t, x.pack, x.files, `tasks.${String(t.id)}`))];
  }
  private infos(x: Stored): Json[] {
    const all: [string, Buffer][] = [[MANIFEST, Buffer.alloc(900, 32)], ...x.files];
    return all.sort(([a], [b]) => (a < b ? -1 : 1)).map(([k, b]) => { const text = isText(b), t = b.toString('latin1'), crlf = (t.match(/\r\n/g) ?? []).length, lf = (t.match(/\n/g) ?? []).length - crlf; return bare('PackFileInfo', { id: idOf(k), path: k, sizeBytes: b.length, hash: createHash('sha256').update(b).digest('hex'), text, byteOrderMark: b[0] === 0xef && b[1] === 0xbb, lineEnding: crlf + lf === 0 ? 'noLines' : crlf === 0 ? 'lf' : lf === 0 ? 'crlf' : 'mixedLines' }); });
  }
  has(id: string): boolean { return this.packs.has(id); }
  bytes(id: string, fileId: string): Buffer | null {
    const x = this.packs.get(id)!;
    if (fileId === idOf(MANIFEST)) return Buffer.from(JSON.stringify({ ...x.pack, tasks: x.tasks }, null, 2));
    return [...x.files].find(([k]) => idOf(k) === fileId)?.[1] ?? null;
  }
  detail(id: string, sentence: (p: PackIssue) => Json): Json {
    const row = this.store.find('Pack', id)!, x = this.packs.get(id)!, builtIn = row.builtIn === true, starts = [...((x.pack.toolchain ?? []) as Json[]), ...Object.values((x.pack.checks ?? {}) as Json).flatMap((c) => (c ?? []) as Json[]), ...x.tasks.flatMap((t) => ((t.grader as Json | null)?.commands ?? []) as Json[])];
    return bare('PackDetail', {
      id, name: row.name, description: row.description, packHash: row.hash, version: x.version, builtIn, valid: row.valid, editable: !builtIn, editBlock: builtIn ? 'packBuiltIn' : null, hasComments: false, pack: x.pack, tasks: x.tasks.map((t) => this.task(id, String(t.id), sentence)), files: this.infos(x),
      commands: [...new Set(starts.map((c) => [c.executable, ...((c.arguments ?? []) as string[])].map((p) => (/\s/.test(String(p)) ? `"${String(p)}"` : p)).join(' ')))], approvals: x.approved ? [bare('PackApproval', { runnerId: 'rnr_office', runnerName: 'office-mac', packName: 'shop' })] : [], problems: this.issues(x).map(sentence),
    });
  }
  task(id: string, taskId: string, sentence: (p: PackIssue) => Json): Json | null {
    const row = this.store.find('Pack', id)!, x = this.packs.get(id)!, index = x.tasks.findIndex((t) => t.id === taskId), t = x.tasks[index], builtIn = row.builtIn === true;
    if (!t) return null;
    const files = usedBy(t, x.files), others = new Set(x.tasks.filter((o) => o !== t).flatMap((o) => usedBy(o, x.files)));
    return bare('PackTaskDetail', { packId: id, packHash: row.hash, packVersion: x.version, id: taskId, index, task: t, editable: !builtIn, editBlock: builtIn ? 'packBuiltIn' : null, hasComments: x.comments.has(taskId), files, ownFiles: files.filter((f) => !others.has(f)), problems: taskIssues(t, x.pack, x.files, `tasks.${taskId}`).map(sentence) });
  }
  check(body: Json, sentence: (p: PackIssue) => Json): Json {
    const x = body.packId ? this.packs.get(String(body.packId))! : { pack: define({ id: 'draft' }), tasks: [], files: new Map<string, Buffer>() }, found: PackIssue[] = [], files = apply(x.files, (body.files ?? []) as Edit[], found), pack = (body.pack ?? x.pack) as Json, t = body.task as Json | null;
    if (body.pack) found.push(...packIssues(pack));
    if (t) found.push(...taskIssues(t, pack, files));
    const warnings: PackIssue[] = [], g = t?.grader as Json | null | undefined;
    if (t && !t.reference) warnings.push({ field: 'task.reference', code: 'packNoReference' });
    ((g?.commands ?? []) as Json[]).forEach((c, i) => ((c.arguments ?? []) as string[]).forEach((a, n) => { if (/^(&&|\|\|?|>)$/.test(a)) warnings.push({ field: `task.grader.commands[${i}].arguments[${n}]`, code: 'packShellText', parameters: { value: a } }); }));
    return { valid: found.length === 0, problems: found.map(sentence), warnings: warnings.map(sentence), reply: typeof body.reply === 'string' && g?.type === 'seededSet' ? compare(g, body.reply) : null };
  }
  /** Stores a change, or gives back why it cannot be stored. */
  change(id: string, c: Change): PackIssue[] {
    const x = this.packs.get(id)!, found: PackIssue[] = [], files = apply(x.files, c.edits ?? [], found), pack = c.pack ? define(c.pack) : x.pack;
    if (c.pack) found.push(...packIssues(pack));
    if (found.length > 0) return found;
    const tasks = c.order ? c.order.map((k) => x.tasks.find((t) => t.id === k)!) : x.tasks;
    if (JSON.stringify([pack, tasks.map((t) => t.id)]) !== JSON.stringify([x.pack, x.tasks.map((t) => t.id)]) || (c.edits ?? []).length > 0) this.put(id, { pack, tasks, files });
    return [];
  }
  saveTask(id: string, taskId: string | null, task: Json, edits: Edit[]): { id: string; found: PackIssue[] } {
    const x = this.packs.get(id)!, found: PackIssue[] = [], files = apply(x.files, edits, found), slug = String(task.title ?? '').toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '') || 'task';
    let wanted = taskId ?? String(task.id ?? slug);
    for (let n = 2; taskId === null && x.tasks.some((t) => t.id === wanted); n += 1) wanted = `${slug}-${n}`;
    const next = defineTask({ ...task, id: wanted });
    found.push(...taskIssues(next, x.pack, files));
    if (found.length === 0) this.put(id, { files, tasks: taskId === null ? [...x.tasks, next] : x.tasks.map((t) => (t.id === taskId ? next : t)) });
    return { id: wanted, found };
  }
  copyTask(id: string, taskId: string, title: string | null): string {
    const x = this.packs.get(id)!, t = x.tasks.find((o) => o.id === taskId)!;
    let made = `${taskId}-2`;
    for (let n = 3; x.tasks.some((o) => o.id === made); n += 1) made = `${taskId}-${n}`;
    const files = new Map(x.files), move = (v: unknown): unknown => (typeof v === 'string' ? v.replace(`tasks/${taskId}/`, `tasks/${made}/`) : Array.isArray(v) ? v.map(move) : v !== null && typeof v === 'object' ? Object.fromEntries(Object.entries(v).map(([k, o]) => [k, move(o)])) : v);
    for (const f of usedBy(t, x.files)) files.set(String(move(f)), x.files.get(f)!);
    this.put(id, { files, tasks: [...x.tasks, defineTask({ ...(move(t) as Json), id: made, title: title ?? t.title })] });
    return made;
  }
  removeTask(id: string, taskId: string, deleteFiles: boolean): void {
    const x = this.packs.get(id)!, own = deleteFiles ? (this.task(id, taskId, (p) => ({ ...p }))!.ownFiles as string[]) : [];
    this.put(id, { files: new Map([...x.files].filter(([k]) => !own.includes(k))), tasks: x.tasks.filter((t) => t.id !== taskId) });
  }
  private put(id: string, next: Partial<Stored>): void {
    const x = this.packs.get(id)!;
    this.packs.set(id, { ...x, ...next, version: x.version + 1, approved: false });
    this.touch(id);
  }
  /** Makes the content of a new row: an empty pack, or the same files as another one. */
  fill(id: string, from: string | null): void {
    const row = this.store.find('Pack', id)!, source = from ? this.packs.get(from)! : null, slug = String(row.name).toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '') || 'pack';
    this.packs.set(id, source ? { ...source } : { pack: define({ id: slug, name: row.name, fixture: { path: 'fixture' } }), tasks: [], files: new Map([['fixture/README.md', Buffer.from(`# ${String(row.name)}\n`)]]), version: 1, comments: new Set(), approved: false });
    this.touch(id, from ? String(this.store.find('Pack', from)!.hash) : undefined);
  }
}
