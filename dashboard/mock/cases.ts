import { createHash } from 'node:crypto';
import { record } from './contract.ts';
import type { Row } from './contract.ts';
import type { Store } from './data.ts';
import { define, explain, patternsOf, tools, type Stored, type TestStore } from './tests.ts';

type Json = Record<string, unknown>;
/** What somebody changed around the cases of a test: written cases, cases that are left out, and settings. */
interface Overlay { enabled: boolean; casesOnly: boolean; description: string | null; options: Record<string, number[]>; cases: Json[]; without: string[]; createdUtc: string; updatedUtc: string; by: { id: string; name: string } | null }
interface Base { key: string; variant: number; definition: Json }
export interface CaseView { key: string; variant: number | null; origin: 'generated' | 'own' | 'changed'; enabled: boolean; definition: Json; original: Json | null }
/** Something the server refuses, with the place of the mistake. */
export class CaseIssue extends Error {
  readonly status: number;
  readonly field: string;
  readonly reason: string;
  constructor(status: number, field: string, reason: string) { super(reason); this.status = status; this.field = field; this.reason = reason; }
}

const hash = (value: unknown): string => `sha256:${createHash('sha256').update(JSON.stringify(value)).digest('hex').slice(0, 24)}`;
const copyOf = <T>(value: T): T => JSON.parse(JSON.stringify(value)) as T;
const fresh = (): Overlay => ({ enabled: true, casesOnly: false, description: null, options: {}, cases: [], without: [], createdUtc: '', updatedUtc: '', by: null });
const OPTIONS: Readonly<Record<string, Record<string, number[]>>> = { context: { depths: [10, 50, 90], lengths: [4000, 128000] }, reasoning: { levels: [1, 2, 3] }, instructions: { items: [4] } };
const start = (text: unknown): string => String(text ?? '').slice(0, 200);
const nullable = (kind: string, values: Json): Json => { const { id: _id, ...rest } = record(kind, values); return { ...rest, id: values.id ?? null }; };

/** A case in the form that is stored. Fields that were not given are null. */
export function caseOf(values: Json): Json {
  return nullable('TestCaseDefinition', { ...values, tools: values.tools ? tools(values.tools as Json) : null, enabled: values.enabled ?? true });
}
const conversations = (d: Json): Json[][] => ((d.sessions as Json[] | null)?.length ? (d.sessions as Json[]).map((s) => s.turns as Json[]) : (d.turns as Json[] | null)?.length ? [d.turns as Json[]] : [[{ user: d.prompt, reference: d.reference }]]);

/** The cases of all tests, those of Waffle included. */
export class CaseStore {
  private readonly changes = new Map<string, Overlay>();
  private readonly store: Store;
  private readonly tests: TestStore;
  constructor(store: Store, tests: TestStore) { this.store = store; this.tests = tests; for (const r of store.all('TemplateInfo')) this.refresh(String(r.suiteId), r.id); }

  private at(suiteId: string, id: string): Overlay { return this.changes.get(`${suiteId}/${id}`) ?? fresh(); }
  private builtIn(suiteId: string): boolean { return this.store.find('Suite', suiteId)?.builtIn === true; }
  private optionsOf(x: Stored): Record<string, number[]> { return x.generator === null ? {} : { ...OPTIONS[String(x.definition.dimension)], ...this.at(x.suiteId, String(x.definition.id)).options }; }

  /** The cases that the test makes itself. */
  private base(x: Stored, seed: number): Base[] {
    const id = String(x.definition.id), dimension = String(x.definition.dimension);
    if (x.generator === null) return this.tests.written(x.definition, seed).map((d, i) => ({ key: `v${i}`, variant: i, definition: d }));
    if (dimension !== 'context') return Array.from({ length: 8 }, (_, i) => ({ key: `v${i}`, variant: i, definition: this.tests.generated(id, dimension, seed + i) }));
    const { depths, lengths } = this.optionsOf(x) as { depths: number[]; lengths: number[] };
    return lengths.flatMap((l) => depths.map((d) => ({ key: `d${d}-l${l}/v0`, variant: 0, definition: this.tests.longText(seed, d, l) })));
  }

  /** Written cases first, then the generated ones, with changed ones in their places. */
  all(x: Stored, seed: number, own = this.at(x.suiteId, String(x.definition.id))): CaseView[] {
    const base = own.casesOnly ? [] : this.base(x, seed);
    const replaced = new Map(own.cases.filter((c) => c.replaces !== null).map((c) => [String(c.replaces), c]));
    const place = (k: string) => Number(/v(\d+)$/.exec(k)?.[1] ?? 0);
    return [
      ...own.cases.filter((c) => c.replaces === null).map((c): CaseView => ({ key: `c-${String(c.id)}`, variant: null, origin: 'own', enabled: c.enabled === true, definition: c, original: null })),
      ...[...replaced].filter(([k]) => !base.some((b) => b.key === k)).map(([k, c]): CaseView => ({ key: k, variant: place(k), origin: 'changed', enabled: c.enabled === true, definition: c, original: null })),
      ...base.map((b): CaseView => { const c = replaced.get(b.key); return c ? { key: b.key, variant: b.variant, origin: 'changed', enabled: c.enabled === true, definition: c, original: b.definition } : { key: b.key, variant: b.variant, origin: 'generated', enabled: !own.without.includes(b.key), definition: b.definition, original: null }; }),
    ];
  }
  info(x: Stored, c: CaseView): Json {
    const talks = conversations(c.definition), last = talks.at(-1)!.at(-1)!;
    return record('TestCaseInfo', { key: c.key, caseId: `${String(x.definition.id)}/${c.key}`, name: c.definition.name ?? null, variant: c.variant, origin: c.origin, enabled: c.enabled, kind: c.definition.kind ?? x.definition.kind, message: start(last.user), reference: last.reference ? start(last.reference) : null, checks: ((c.definition.graders ?? []) as Json[]).reduce((n, g) => n + (g.checks as Json[]).length, 0), conversations: talks.length, messages: talks.reduce((n, t) => n + t.length, 0) });
  }
  detail(x: Stored, key: string, seed: number): Json | null {
    const c = this.all(x, seed).find((y) => y.key === key);
    if (!c) return null;
    const last = conversations(c.definition).at(-1)!.at(-1)!;
    return record('TestCaseDetail', { testId: x.definition.id, suiteId: x.suiteId, testHash: this.hashOf(x), key, caseId: `${String(x.definition.id)}/${key}`, seed, origin: c.origin, enabled: c.enabled, dimension: x.definition.dimension, subDimension: x.definition.subDimension, definition: c.definition, original: c.original, editable: true, editBlock: null, patterns: explain(patternsOf(c.definition), [String(last.reference ?? '')]) });
  }

  hashOf(x: Stored): string { const { createdUtc: _c, updatedUtc: _u, by: _b, ...own } = this.at(x.suiteId, String(x.definition.id)); return hash([x.suiteId, x.definition, own]); }
  private differs(o: Overlay): string[] {
    return [...(o.enabled ? [] : ['off']), ...(o.casesOnly ? ['casesOnly'] : []), ...(o.description === null ? [] : ['description']), ...(Object.keys(o.options).length > 0 ? ['options'] : []),
      ...(o.cases.some((c) => c.replaces === null) ? ['casesAdded'] : []), ...(o.cases.some((c) => c.replaces !== null) ? ['casesChanged'] : []), ...(o.without.length > 0 ? ['casesRemoved'] : [])];
  }
  private changeOf(x: Stored): Json | null {
    const id = String(x.definition.id), o = this.at(x.suiteId, id), differences = this.differs(o);
    if (!this.builtIn(x.suiteId) || differences.length === 0) return null;
    const { id: _id, ...change } = record('TestChange', { testId: id, suiteId: x.suiteId, suite: x.definition.dimension, testHash: this.hashOf(x), baseVersion: 3, suiteVersion: 3, enabled: o.enabled, differences, casesAdded: o.cases.filter((c) => c.replaces === null).length, casesChanged: o.cases.filter((c) => c.replaces !== null).length, casesRemoved: o.without.length, changedByUserId: o.by?.id ?? null, changedByName: o.by?.name ?? null, createdUtc: o.createdUtc, updatedUtc: o.updatedUtc });
    return change;
  }
  private count(x: Stored): number { return this.at(x.suiteId, String(x.definition.id)).enabled ? this.all(x, 1).filter((c) => c.enabled).length : 0; }

  /** The fields of a test that follow from its cases. */
  around(x: Stored): Json {
    const o = this.at(x.suiteId, String(x.definition.id)), d = x.definition, usual = OPTIONS[String(d.dimension)] ?? {};
    return {
      definition: this.builtIn(x.suiteId) ? { ...d, description: o.description ?? d.description } : { ...d, description: o.description ?? d.description, enabled: o.enabled, casesOnly: o.casesOnly, cases: o.cases, without: o.without },
      testHash: this.hashOf(x), enabled: o.enabled, casesOnly: o.casesOnly, casesEditable: true, caseCount: this.count(x), ownCases: o.cases.length,
      options: Object.entries(this.optionsOf(x)).map(([name, values]) => ({ name, list: (usual[name] ?? []).length > 1, values, original: usual[name] ?? [] })), change: this.changeOf(x),
    };
  }
  /** Brings the list of tests up to date. */
  refresh(suiteId: string, id: string): void {
    const row = this.store.all('TemplateInfo').find((r) => r.suiteId === suiteId && r.id === id), x = this.tests.find(suiteId, id);
    if (!row || !x) return;
    const o = this.at(suiteId, id);
    Object.assign(row, { testHash: this.hashOf(x), enabled: o.enabled, changed: this.changeOf(x) !== null, caseCount: this.count(x), casesEditable: true, description: o.description ?? x.definition.description });
  }

  /** Changes a test, and checks first that nobody else did. */
  change(x: Stored, testHash: unknown, by: Row, how: (o: Overlay) => void): void {
    if (testHash !== this.hashOf(x)) throw new CaseIssue(409, 'testHash', 'changed');
    this.write(x, by, how);
  }
  private write(x: Stored, by: Row, how: (o: Overlay) => void): void {
    const id = String(x.definition.id), key = `${x.suiteId}/${id}`, o = copyOf(this.at(x.suiteId, id)), now = new Date().toISOString();
    how(o);
    o.createdUtc ||= now; o.updatedUtc = now; o.by = { id: by.id, name: String(by.name ?? by.email ?? '') };
    if (this.differs(o).length === 0) this.changes.delete(key); else this.changes.set(key, o);
    this.refresh(x.suiteId, id);
    if (!this.builtIn(x.suiteId)) this.tests.touch(x.suiteId);
  }
  /** What a change of a whole test says about its cases. Null keeps what is stored. */
  whole(x: Stored, d: Json, by: Row): void {
    this.write(x, by, (o) => {
      if (typeof d.enabled === 'boolean') o.enabled = d.enabled;
      if (typeof d.casesOnly === 'boolean') o.casesOnly = d.casesOnly;
      if (Array.isArray(d.cases)) o.cases = (d.cases as Json[]).map((c, i) => caseOf({ ...c, id: c.id ?? `case-${i + 1}` }));
      if (Array.isArray(d.without)) o.without = d.without as string[];
      o.description = null;
    });
  }
  settings(x: Stored, body: Json, by: Row): void {
    this.change(x, body.testHash, by, (o) => {
      if (typeof body.enabled === 'boolean') o.enabled = body.enabled;
      if (typeof body.casesOnly === 'boolean') { if (body.casesOnly && o.cases.length === 0) throw new CaseIssue(400, 'casesOnly', 'invalid'); o.casesOnly = body.casesOnly; }
      if (typeof body.description === 'string') o.description = body.description === (x.definition.description ?? '') ? null : body.description;
      for (const { name, values } of (body.options ?? []) as { name: string; values: number[] }[]) {
        const usual = OPTIONS[String(x.definition.dimension)]?.[name];
        if (!usual) throw new CaseIssue(400, 'options', 'unknown');
        if (JSON.stringify(usual) === JSON.stringify(values)) delete o.options[name]; else o.options[name] = values;
      }
    });
  }

  private freeId(o: Overlay, wanted: unknown): string {
    const taken = new Set(o.cases.map((c) => c.id));
    if (typeof wanted === 'string' && wanted !== '' && !taken.has(wanted)) return wanted;
    let n = 1;
    while (taken.has(`case-${n}`)) n += 1;
    return `case-${n}`;
  }
  private place(o: Overlay, d: Json, at: number | null): string {
    const made = caseOf({ ...d, id: this.freeId(o, d.id) });
    if (made.replaces !== null) { o.without = o.without.filter((k) => k !== made.replaces); o.cases = o.cases.filter((c) => c.replaces !== made.replaces); }
    o.cases.splice(at ?? o.cases.length, 0, made);
    if (o.cases.length > 500) throw new CaseIssue(400, 'cases', 'outOfRange');
    return made.replaces === null ? `c-${String(made.id)}` : String(made.replaces);
  }
  private answer(x: Stored, keys: readonly string[], removed: Json[], seed: number): Json {
    return { testHash: this.hashOf(x), suiteHash: this.store.find('Suite', x.suiteId)!.hash, cases: this.all(x, seed).filter((c) => keys.includes(c.key)).map((c) => this.info(x, c)), removed };
  }
  add(x: Stored, body: Json, by: Row): Json {
    const seed = Number(body.seed ?? 1), keys: string[] = [];
    this.change(x, body.testHash, by, (o) => {
      const made = this.all(x, seed).filter((c) => c.origin === 'generated');
      if (Array.isArray(body.cases)) for (const c of body.cases as { position: number | null; definition: Json }[]) keys.push(this.place(o, c.definition, c.position ?? null));
      else if (Array.isArray(body.from)) for (const [i, k] of (body.from as string[]).entries()) { const found = made.find((c) => c.key === k); if (!found) throw new CaseIssue(400, `from[${i}]`, 'unknown'); keys.push(this.place(o, { ...found.definition, replaces: k, enabled: found.enabled }, null)); }
      else if (typeof body.count === 'number') for (const c of made.slice(0, body.count)) keys.push(this.place(o, { ...c.definition, replaces: c.key }, null));
      else throw new CaseIssue(400, 'cases', 'required');
    });
    return this.answer(x, keys, [], seed);
  }
  put(x: Stored, key: string, body: Json, seed: number, by: Row): Json {
    const now = this.all(x, seed).find((c) => c.key === key)!;
    this.change(x, body.testHash, by, (o) => {
      const d = body.definition as Json;
      if (now.origin === 'generated') { this.place(o, { ...d, id: null, replaces: key }, null); return; }
      const at = o.cases.findIndex((c) => (now.origin === 'own' ? `c-${String(c.id)}` === key : c.replaces === key));
      o.cases[at] = caseOf({ ...d, id: now.definition.id, replaces: now.definition.replaces });
    });
    return this.detail(x, key, seed)!;
  }
  act(x: Stored, action: string, keys: readonly string[], testHash: unknown, seed: number, by: Row): Json {
    const touched: string[] = [], removed: Json[] = [];
    this.change(x, testHash, by, (o) => {
      const list = this.all(x, seed);
      for (const [i, key] of keys.entries()) {
        const c = list.find((y) => y.key === key), at = o.cases.findIndex((y) => (y.replaces === null ? `c-${String(y.id)}` : y.replaces) === key);
        if (!c) throw new CaseIssue(400, `keys[${i}]`, 'unknown');
        touched.push(key);
        const leave = () => { removed.push({ position: at, definition: o.cases[at] }); o.cases.splice(at, 1); };
        if (action === 'duplicate') touched.push(this.place(o, { ...c.definition, id: null, replaces: null, enabled: true }, null));
        else if (action === 'enable' || action === 'disable') { if (at >= 0) o.cases[at]!.enabled = action === 'enable'; else o.without = action === 'enable' ? o.without.filter((k) => k !== key) : [...new Set([...o.without, key])]; }
        else if (action === 'delete') { if (at >= 0) leave(); if (c.origin !== 'own') o.without = [...new Set([...o.without, key])]; }
        else { if (c.origin === 'own') throw new CaseIssue(400, `keys[${i}]`, 'invalid'); if (at >= 0) leave(); o.without = o.without.filter((k) => k !== key); }
      }
    });
    return this.answer(x, touched, removed, seed);
  }

  // Whole tests.
  changesHash(): string | null { const list = this.changed(); return list.length === 0 ? null : hash(list.map((c) => [c.testId, c.testHash])); }
  changed(): Json[] { return [...this.changes.keys()].filter((k) => k.startsWith('suite_builtin/')).flatMap((k) => { const x = this.tests.find('suite_builtin', k.slice(14)); const c = x && this.changeOf(x); return c ? [c] : []; }); }
  private result(suiteId: string, id: string, more: Json): Json { const { id: _id, ...rest } = record('TestBulkResult', { suiteId, ...more }); return { ...rest, id }; }
  restore(x: Stored): Json {
    const id = String(x.definition.id), key = `${x.suiteId}/${id}`, undo = this.changes.get(key);
    this.changes.delete(key); this.refresh(x.suiteId, id);
    return this.result(x.suiteId, id, { changed: undo !== undefined, testHash: this.hashOf(x), undo: undo ? { changes: copyOf(undo) } : null });
  }
  remove(x: Stored): Json {
    const id = String(x.definition.id), key = `${x.suiteId}/${id}`, undo = { test: copyOf(x), changes: copyOf(this.changes.get(key) ?? null) };
    this.tests.remove(x.suiteId, id); this.changes.delete(key);
    return this.result(x.suiteId, id, { changed: true, undo });
  }
  putBack(suiteId: string, id: string, undo: Json): Json {
    if (undo.test) this.tests.restore(undo.test as Stored);
    if (undo.changes) this.changes.set(`${suiteId}/${id}`, copyOf(undo.changes) as Overlay);
    this.refresh(suiteId, id);
    return this.result(suiteId, id, { changed: true, newSuiteId: suiteId, newId: id, testHash: this.hashOf(this.tests.find(suiteId, id)!) });
  }
  turn(x: Stored, on: boolean, by: Row): Json {
    const id = String(x.definition.id), was = this.at(x.suiteId, id).enabled;
    if (was !== on) this.write(x, by, (o) => { o.enabled = on; });
    return this.result(x.suiteId, id, { changed: was !== on, testHash: this.hashOf(x) });
  }
  copy(x: Stored, target: string, how: string, count: number, seed: number, by: Row, move = false): Json {
    const id = String(x.definition.id), o = copyOf(this.at(x.suiteId, id)), written = x.generator === null;
    const list = this.all(x, seed).filter((c) => c.enabled).slice(0, how === 'one' ? 1 : how === 'count' ? count : 200).map((c, i) => caseOf({ ...c.definition, id: `case-${i + 1}`, replaces: null }));
    const definition = written || move ? x.definition : define({ id, dimension: x.definition.dimension, subDimension: x.definition.subDimension, kind: x.definition.kind, requires: x.definition.requires, description: x.definition.description });
    const made = this.tests.place(target, definition, move ? x.generator : null);
    const newId = String(made.definition.id);
    this.changes.set(`${target}/${newId}`, written || move ? { ...fresh(), ...o } : { ...fresh(), casesOnly: true, cases: list });
    if (move) { this.tests.remove(x.suiteId, id); this.changes.delete(`${x.suiteId}/${id}`); }
    this.write(made, by, () => undefined);
    return this.result(x.suiteId, id, { changed: true, newSuiteId: target, newId, testHash: this.hashOf(made) });
  }
  /** Cases for the preview, as runs would ask them. */
  preview(x: Stored, seed: number, variants: number, original = false): Json[] {
    const id = String(x.definition.id);
    return this.all(x, seed, original ? fresh() : undefined).filter((c) => c.enabled && (c.variant === null || c.variant < variants)).slice(0, 60).map((c) => ({ ...this.tests.shown(x.definition, c.definition), caseId: `${id}/${c.key}`, variant: c.variant ?? 0 }));
  }
}
