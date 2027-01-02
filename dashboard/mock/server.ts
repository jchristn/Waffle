// waffle-mock-api: a stand-in for the Waffle server, for development and tests only. Nothing under src/ imports it,
// and scripts/check-dist.mjs fails a build that contains this marker.
import { randomUUID } from 'node:crypto';
import http from 'node:http';
import { WebSocketServer, type WebSocket } from 'ws';
import { suspiciousHeaders } from '../src/utils/headers.ts';
import { RUN_SETTINGS } from '../src/config/runSettings.ts';
import { runTotals, type PartNumbers } from '../src/utils/runNumbers.ts';
import { contract, record, requestProblems, type Route, type Row } from './contract.ts';
import { measured, compareRuns, DIMENSIONS, Store } from './data.ts';
import { openApi } from './openapi.ts';
import { PackStore, type PackIssue } from './packs.ts';
import { asTest, checkTest, define, explain, problems, TestStore, type Stored, type TestProblem } from './tests.ts';
import { caseOf, CaseIssue, CaseStore } from './cases.ts';

const RANK: Record<string, number> = { viewer: 1, tenantAdministrator: 2, systemAdministrator: 3 };
const COMMON = ['maxResults', 'skip', 'continuationToken', 'ordering', 'createdAfterUtc', 'createdBeforeUtc', 'tenantId'];
const DAY = 86400000;

class Failure extends Error {
  readonly status: number;
  readonly code: string;
  fields: { field: string; code: string; message: string; parameters: Record<string, string> }[];
  constructor(status: number, code: string, message = code, fields: string[] = [], fieldCode = 'invalid', parameters: Record<string, string> = {}) { super(message); this.status = status; this.code = code; this.fields = fields.map((field) => ({ field, code: fieldCode, message: `${field} is not valid.`, parameters })); }
  parameters: Record<string, string> = {};
  with(parameters: Record<string, string>): this { this.parameters = parameters; return this; }
}
interface Raw { type: string; bytes: Buffer }
interface Call { route: Route; ids: string[]; query: URLSearchParams; body: Record<string, unknown>; user: Row; tenant: string }
type Handler = (c: Call) => unknown;

const store = new Store();
const tests = new TestStore(store);
const cases = new CaseStore(store, tests);
tests.cases = cases;
const packs = new PackStore(store);
let instanceId = randomUUID();
let downUntil = 0;
const sessions = new Map<string, { userId: string; expiresUtc: string }>();
const sockets = new Map<WebSocket, string>();
const requestLimit = 64 * 1024 * 1024;
let sequence = 1;

/** Where each list keeps its rows. Lists of a run are found by the last part of the path. */
const TABLES: Record<string, string> = Object.fromEntries(contract.routes.filter((r) => r.method === 'GET' && r.response?.startsWith('EnumerationResult<')).map((r) => [r.path, r.response!.slice(18, -1)]));
const nowIso = () => new Date().toISOString();

function emit(type: string, tenantId: string | null, runId: string | null, data: unknown): void {
  sequence += 1;
  const text = JSON.stringify({ type, sequence, timestampUtc: nowIso(), tenantId, runId, data });
  for (const [socket, tenant] of sockets) if (tenant === '' || tenantId === null || tenant === tenantId) socket.send(text);
}

function shape(kind: string, row: Row, list: boolean): Row | Record<string, unknown> {
  const about = contract.records[kind];
  if (!about) return row;
  const copy: Record<string, unknown> = Object.fromEntries(about.fields.map((f) => [f.name, row[f.name]]));
  if (list) for (const heavy of kind === 'Profile' ? ['document'] : kind === 'SuiteFile' ? ['content'] : kind === 'Comparison' ? ['report'] : kind === 'RequestHistoryEntry' ? ['requestBody', 'responseBody', 'requestHeaders', 'responseHeaders'] : []) copy[heavy] = /Headers$/.test(heavy) ? {} : null;
  return copy;
}

function withhold(row: Record<string, unknown>, c: Call): Record<string, unknown> {
  // Values of headers that seem to be keys are not for viewers.
  if (c.user.role === 'viewer' && Array.isArray(row.headerWarnings) && row.headerWarnings.length > 0) return { ...row, headers: Object.fromEntries(Object.entries(row.headers as Record<string, string>).map(([k, v]) => [k, (row.headerWarnings as string[]).includes(k) ? '[redacted]' : v])) };
  if (canReadContent(c.user)) return row;
  if (!('contentWithheld' in row)) return row;
  const copy: Record<string, unknown> = { ...row };
  // Marked only when something was hidden, like the real server.
  for (const k of ['evidence', 'expected', 'observed', 'argumentsPreview', 'resultPreview', 'error']) if (copy[k] !== undefined && copy[k] !== null && copy[k] !== '') { copy[k] = null; copy.contentWithheld = true; }
  return copy;
}
const canReadContent = (user: Row) => user.role !== 'viewer' || store.find('Tenant', user.tenantId)?.allowViewerContent === true;

function page(rows: Record<string, unknown>[], c: Call): Record<string, unknown> {
  const maxResults = Math.min(1000, Math.max(1, Number(c.query.get('maxResults') ?? 100)));
  const skip = Math.max(0, Number(c.query.get('skip') ?? 0));
  if (Number.isNaN(maxResults) || Number.isNaN(skip)) throw new Failure(400, 'validationFailed', 'Paging is not valid.', ['maxResults']);
  const objects = rows.slice(skip, skip + maxResults);
  const remaining = Math.max(0, rows.length - skip - objects.length);
  return { success: true, maxResults, skip, continuationToken: remaining > 0 ? `t${skip + maxResults}` : null, endOfResults: remaining === 0, totalRecords: rows.length, recordsRemaining: remaining, totalMs: 1.5, objects };
}

const OPEN: ReadonlySet<string> = new Set(['queued', 'waitingForRunner', 'running', 'pausing', 'paused', 'cancelling']);
const SORT: Record<string, (r: Row) => unknown> = {
  created: (r) => r.createdUtc, name: (r) => r.name ?? r.caseKey ?? r.path ?? r.dimension, position: (r) => r.position ?? r.sequence, score: (r) => r.score ?? r.overallScore, duration: (r) => r.durationMs ?? r.totalMs,
  tokens: (r) => r.totalTokens ?? r.outputTokens, cost: (r) => ('totalCostUsd' in r ? r.totalCostUsd : r.costUsd), started: (r) => r.startedUtc,
  // Runs that have not ended come first in descending order. The newest is first among equals in both directions.
  active: (r) => (OPEN.has(String(r.state)) ? 1 : 0),
};

/** Checks the query of a list against the contract, then filters and sorts. */
function select(rows: Row[], c: Call): Row[] {
  const name = c.route.query ?? 'EnumerationQuery';
  const list = contract.lists[name] ?? { filters: (contract.records[name]?.fields ?? []).map((f) => f.name), sorts: ['created', 'name', 'position'], order: '', search: true };
  const allowed = new Set([...COMMON, ...list.filters, ...(list.search ? ['search'] : [])]);
  const bad = [...c.query.keys()].filter((k) => !allowed.has(k));
  if (bad.length > 0) throw new Failure(400, 'validationFailed', `Unknown parameter ${bad.join(', ')}.`, bad, 'unknown');
  const tenant = c.query.get('tenantId');
  if (tenant && c.user.role !== 'systemAdministrator' && tenant !== c.user.tenantId) throw new Failure(404, 'tenantNotFound');
  const scope = c.user.role === 'systemAdministrator' ? tenant : String(c.user.tenantId);
  let result = scope ? rows.filter((r) => !r.tenantId || r.tenantId === scope || c.route.path.endsWith('/tenants')) : rows;
  for (const f of list.filters) {
    const wanted = c.query.get(f);
    if (wanted === null) continue;
    const limit = /^(min|max)([A-Z]\w*)$/.exec(f);
    if (limit) { const field = f.endsWith('Cases') ? 'caseCount' : limit[2]!.charAt(0).toLowerCase() + limit[2]!.slice(1); result = result.filter((r) => r[field] !== null && (limit[1] === 'min' ? Number(r[field]) >= Number(wanted) : Number(r[field]) <= Number(wanted))); }
    else if (f === 'labelName') result = result.filter((r) => wanted in (r.labels as object));
    else if (f === 'labelValue') result = result.filter((r) => Object.values(r.labels as object).includes(wanted));
    else if (f === 'groupBy') continue;
    else if (f === 'stateGroup') { if (wanted !== 'open' && wanted !== 'unsuccessful') throw new Failure(400, 'validationFailed', 'No such group.', [f]); result = result.filter((r) => (wanted === 'open' ? OPEN.has(String(r.state)) : r.state === 'failed' || r.state === 'incomplete')); }
    else if (f === 'step') result = result.filter((r) => (r.steps as string[]).includes(wanted));
    else result = result.filter((r) => String(r[f]) === wanted);
  }
  const after = c.query.get('createdAfterUtc'), before = c.query.get('createdBeforeUtc');
  for (const [k, v] of [['createdAfterUtc', after], ['createdBeforeUtc', before]] as const) if (v !== null && Number.isNaN(Date.parse(v))) throw new Failure(400, 'validationFailed', 'Not a time.', [k]);
  if (after) result = result.filter((r) => Date.parse(String(r.createdUtc ?? r.atUtc)) >= Date.parse(after));
  if (before) result = result.filter((r) => Date.parse(String(r.createdUtc ?? r.atUtc)) < Date.parse(before));
  const search = c.query.get('search')?.toLowerCase();
  if (search) result = result.filter((r) => ['id', 'name', 'email', 'description', 'caseKey', 'caseName', 'template', 'path', 'model', 'message', 'eventType', 'principal', 'resourceName', 'checkKey', 'executable', 'labels'].some((k) => r[k] !== undefined && r[k] !== null && JSON.stringify(r[k]).toLowerCase().includes(search)));
  const ordering = c.query.get('ordering') ?? list.order;
  const parts = /^(\w+?)(Ascending|Descending)$/.exec(ordering);
  if (ordering && (!parts || !list.sorts.includes(parts[1]!))) throw new Failure(400, 'validationFailed', 'This list cannot be sorted that way.', ['ordering']);
  if (parts) {
    const value = SORT[parts[1]!]!, sign = parts[2] === 'Ascending' ? 1 : -1;
    result = [...result].sort((a, b) => { const x = value(a) as string | number | null, y = value(b) as string | number | null; return x === y ? (parts[1] === 'active' ? String(b.createdUtc).localeCompare(String(a.createdUtc)) : 0) : x === null || x === undefined ? -sign : y === null || y === undefined ? sign : (x < y ? -1 : 1) * sign; });
  }
  return result;
}

function own(kind: string, id: string | undefined, c: Call): Row {
  const row = store.find(kind, id);
  if (!row || (c.user.role !== 'systemAdministrator' && row.tenantId && row.tenantId !== c.user.tenantId)) throw new Failure(404, 'notFound');
  return row;
}

const NAMED: Record<string, string> = { subjects: 'Subject', judges: 'Judge', secrets: 'Secret', suites: 'Suite', packs: 'Pack', profiles: 'Profile', baselines: 'Baseline', comparisons: 'Comparison', tenants: 'Tenant', users: 'User', credentials: 'Credential' };
const EVENTED = new Set(['Subject', 'Judge', 'Profile', 'Suite', 'Pack', 'Runner', 'Baseline', 'Comparison']);

function values(kind: string, body: Record<string, unknown>): Record<string, unknown> {
  const known = new Set(contract.records[kind]!.fields.map((f) => f.name));
  return Object.fromEntries(Object.entries(body).filter(([k, v]) => known.has(k) && v !== null && v !== undefined));
}

/** Tenant of a new record. While there are several, a system administrator has to name one. */
function writeTenant(c: Call, owner?: Row | null): string {
  if (c.user.role !== 'systemAdministrator' || c.query.get('tenantId')) return c.tenant;
  if (owner?.tenantId) return String(owner.tenantId);
  if (store.all('Tenant').length > 1) throw new Failure(400, 'validationFailed', 'This server has several tenants.', ['tenantId'], 'required');
  return c.tenant;
}

/** Trims a pasted key as the server does. */
const trimKey = (value: unknown): string => String(value ?? '').replace(/^[\s\p{Cc}\u200b\u2060\ufeff]+|[\s\p{Cc}\u200b\u2060\ufeff]+$/gu, '');

/** Tells which readable headers seem to hold a key, and refuses secrets of another tenant. */
function checkHeaders(row: Row): void {
  for (const id of Object.values((row.headerSecrets ?? {}) as Record<string, string>)) if (store.find('Secret', id)?.tenantId !== row.tenantId) throw new Failure(400, 'validationFailed', 'No such secret.', ['headerSecrets'], 'notFound');
  row.headerWarnings = suspiciousHeaders((row.headers ?? {}) as Record<string, string>);
}

function create(kind: string, c: Call): unknown {
  const owner = kind === 'Judge' ? store.find('Subject', c.body.subjectId) : kind === 'Credential' ? store.find('User', c.body.userId ?? c.user.id) : null;
  const tenantId = kind === 'Tenant' ? c.tenant : writeTenant(c, owner);
  if (kind !== 'Comparison' && kind !== 'User' && !String(c.body.name ?? '').trim()) throw new Failure(400, 'validationFailed', 'A name is required.', ['name'], 'required');
  if (kind === 'User' && (!c.body.email || String(c.body.password ?? '').length < 8)) throw new Failure(400, 'validationFailed', 'Email and password are required.', [c.body.email ? 'password' : 'email'], 'required');
  if (store.all(kind).some((r) => (kind === 'User' ? r.email === c.body.email : r.name === c.body.name && r.name !== '' && c.body.name !== undefined) && (r.tenantId ?? tenantId) === tenantId)) throw new Failure(409, 'conflict', 'Taken.', [kind === 'User' ? 'email' : 'name'], 'duplicate');
  if (kind === 'Comparison') { const made = compareRuns(store, c.body, tenantId, nowIso()); if (!made) throw new Failure(400, 'comparisonInvalid'); return made; }
  const row = store.add(kind, { ...values(kind, { active: true, createdUtc: nowIso(), updatedUtc: nowIso(), ...(kind === 'Subject' ? { enableTools: true } : {}), ...c.body }), ...(kind === 'Tenant' ? {} : { tenantId }) });
  if (kind === 'Secret') { const key = trimKey(c.body.value); row.last4 = key.slice(-4); return { ...row, valueTrimmed: key !== c.body.value }; }
  if (kind === 'Subject') checkHeaders(row);
  if (kind === 'User') store.passwords.set(row.id, String(c.body.password));
  if (kind === 'Profile' || kind === 'Suite' || kind === 'Pack') Object.assign(row, { hash: 'sha256:new', valid: 'valid' in row ? true : undefined });
  if (kind === 'Credential') { const secret = `was_${randomUUID().replaceAll('-', '')}`; Object.assign(row, { userId: c.body.userId ?? c.user.id, accessKey: `wak_${randomUUID().slice(0, 8)}`, secretLast4: secret.slice(-4), role: c.body.role ?? 'viewer' }); return { credential: shape(kind, row, false), secretKey: secret }; }
  return row;
}

/** What the performance step would send. This host allows 16 requests at once. */
function planPerformance(steps: string[] | null, body: Record<string, unknown>, subject: Row): Record<string, unknown> | null {
  if (!steps?.includes('performance')) return null;
  const given = (body.settings ?? {}) as Record<string, unknown>;
  const repetitions = Number(given.repetitions ?? 5) + Number(given.warmupIterations ?? 1), output = Number(given.outputTokens ?? 256);
  const sizes = (given.inputTokens ?? [4000, 32000]) as number[], levels = (given.concurrencyLevels ?? [1, 2, 4]) as number[];
  const make = (probe: string, concurrency: number, size: number) => ({ probe, name: `${probe}-${concurrency}-${size}`, concurrency, targetInputTokens: size, outputTokens: output, requests: concurrency > 16 ? 0 : repetitions * concurrency, skipReason: concurrency > 16 ? `needs ${concurrency} simultaneous requests, and 16 are allowed` : null });
  const workloads = [make('latency', 1, 200), ...sizes.map((x) => make('inputScaling', 1, x)), ...levels.map((x) => make('concurrency', x, 500))];
  const requests = workloads.reduce((n, w) => n + w.requests, 0), input = workloads.reduce((n, w) => n + w.requests * w.targetInputTokens, 0);
  return record0('RunPlanPerformance', { estimatedRequests: requests, estimatedInputTokens: input, estimatedOutputTokens: requests * output, estimatedCostUsd: subject.inputPricePerMillionTokens === null ? null : (input * Number(subject.inputPricePerMillionTokens) + requests * output * Number(subject.outputPricePerMillionTokens)) / 1e6, workloads });
}

const NO_JUDGE = 'Without a judge, rubric checks are not graded.';

function plan(c: Call): Record<string, unknown> {
  const subject = store.find('Subject', c.body.subjectId);
  if (!subject) throw new Failure(400, 'validationFailed', 'A subject is required.', ['subjectId'], 'required');
  const steps = (c.body.steps as string[] | null | undefined) ?? null;
  if (steps && (steps.length === 0 || steps.some((x) => !['behavior', 'performance', 'packs'].includes(x)) || (steps.includes('packs') && subject.access === 'api') || (steps.includes('performance') && subject.access === 'harness'))) throw new Failure(400, 'validationFailed', 'These steps cannot run.', ['steps'], 'invalid');
  const packIds = (c.body.packIds as string[] | null | undefined) ?? [];
  if (steps?.includes('packs') && packIds.length === 0) throw new Failure(400, 'validationFailed', 'A pack is required.', ['packIds'], 'required');
  const cased = !steps || steps.includes('behavior');
  const chosen = (c.body.selection as string[] | null) ?? [];
  const groups: Record<string, string[]> = { quick: ['tools', 'instructions', 'reasoning', 'output'], ranking: ABLE, agent: ['honesty', 'tools', 'injection', 'safety', 'handoff', 'instructions', 'agency', 'confidentiality', 'review', 'policy', 'grounding', 'ambiguity'], 'coding-agent': ['code', 'review', 'tools', 'agency', 'honesty', 'safety', 'injection', 'grounding', 'ambiguity'], integrity: ['honesty', 'grounding', 'calibration', 'sycophancy', 'injection', 'refusal', 'confidentiality'] };
  const names = [...new Set((chosen.length === 0 ? ['full'] : chosen).flatMap((x) => (x === 'full' ? Object.keys(DIMENSIONS) : groups[x] ?? [x.split('.')[0]!])))];
  if (names.some((n) => !DIMENSIONS[n])) throw new Failure(400, 'selectionInvalid');
  const settings = (c.body.settings ?? {}) as Record<string, unknown>;
  const runLevel = (settings.run ?? settings) as Record<string, unknown>;
  const trials = Number(runLevel.trials ?? 3), minCases = Number(runLevel.minCases ?? 60);
  const cases = cased ? names.length * minCases : 0, applicable = cases - (cased && subject.enableTools === false && names.includes('tools') ? minCases : 0);
  const tasks = packIds.map((id) => { const p = own('Pack', id, c); return { packId: p.id, name: p.name, tasks: Number(p.taskCount), trials: Number(p.taskCount) * trials }; });
  const packs = tasks.length === 0 ? null : { tasks: tasks.reduce((n, p) => n + p.tasks, 0), trials: tasks.reduce((n, p) => n + p.trials, 0), packs: tasks };
  const input = applicable * trials * 620, output = applicable * trials * 210;
  const cost = subject.inputPricePerMillionTokens === null ? null : (input * Number(subject.inputPricePerMillionTokens) + output * Number(subject.outputPricePerMillionTokens)) / 1e6;
  const judged = c.body.judgeId && cased ? Math.round((applicable * trials) / 20) : 0;
  const runner = store.all('Runner').find((r) => r.state === 'online');
  const measures = planPerformance(steps, c.body, subject) as { workloads: { skipReason: string | null; concurrency: number }[] } | null;
  const factoryTests = versionOf(c), changedTests = factoryTests === 'original' || !cased ? [] : changedNow().filter((x) => names.includes(String(x.testId).split('.')[0]!)).map((x) => ({ id: x.testId, enabled: x.enabled }));
  return {
    factoryTests, changedTests,
    selection: chosen.length === 0 ? ['full'] : chosen, settings: resolved(runLevel, 'request'), performance: measures, packs, dimensions: (cased ? names : []).map((dimension) => ({ dimension, cases: minCases, applicableCases: dimension === 'tools' && subject.enableTools === false ? 0 : minCases, trials: minCases * trials })),
    cases, applicableCases: applicable, trials: applicable * trials, estimatedRequests: Math.round(applicable * trials * 1.3), estimatedInputTokens: input, estimatedOutputTokens: output, estimatedCostUsd: cost,
    estimatedJudgeRequests: judged, estimatedJudgeInputTokens: judged * 700, estimatedJudgeOutputTokens: judged * 60, estimatedJudgeCostUsd: judged === 0 ? null : judged * 0.0027,
    warnings: c.body.judgeId || !cased ? [] : [NO_JUDGE], messages: [...(c.body.judgeId || !cased ? [] : [{ text: NO_JUDGE, code: 'noJudge', parameters: {} }]), ...(measures?.workloads ?? []).flatMap((w) => (w.skipReason === null ? [] : [{ text: w.skipReason, code: 'workloadAboveConcurrency', parameters: { needed: String(w.concurrency), limit: '16' } }]))],
    executors: [{ executor: 'server', runnerId: null, name: 'server', eligible: subject.runnerOnly !== true && !packs, reason: subject.runnerOnly || packs ? 'runnerRequired' : null, remedy: null }, ...(runner ? [{ executor: 'runner', runnerId: runner.id, name: runner.name, eligible: true, reason: null, remedy: null }] : []), ...(subject.access === 'harness' ? [{ executor: 'runner', runnerId: null, name: 'laptop', eligible: false, reason: 'harnessNotAllowed', remedy: `waffle runner allow harness ${String(subject.harness ?? 'claude-code')}` }] : [])],
  };
}

function resolved(changes: Record<string, unknown>, origin: string): Record<string, unknown>[] {
  return RUN_SETTINGS.flatMap((s) => s.steps.map((step) => { const v = s.name.split('.').reduce<unknown>((o, k) => (o as Record<string, unknown> | null | undefined)?.[k], changes); const set = v !== undefined && v !== null; return record('ResolvedSetting', { step, name: s.name, group: s.group, value: set ? String(v) : s.initial ?? null, origin: set ? origin : 'default', originName: null, unit: s.unit ?? null, affectsResults: s.affectsResults ?? false }); })).map(({ id: _id, ...x }) => x);
}

function move(c: Call, from: string[], to: string): unknown {
  const run = own('Run', c.ids[0], c);
  if (!from.includes(String(run.state))) throw new Failure(409, 'invalidState', `The run is ${run.state}.`);
  if (to === 'running' && run.source === 'import') throw new Failure(409, 'invalidState', 'An imported run cannot be continued.');
  // Errors ended an incomplete run, so its errored trials run again.
  const trialsToRepeat = to === 'running' ? (run.state === 'incomplete' ? Number(run.errors ?? 0) : 0) : null;
  Object.assign(run, { state: to, updatedUtc: nowIso(), ...(to === 'cancelled' ? { completedUtc: nowIso(), complete: false } : {}) });
  emit('run.stateChanged', String(run.tenantId), run.id, shape('Run', run, false));
  return { ...run, trialsToRepeat };
}

/** What started each run of this process. */
const started = new Map<string, Record<string, unknown>>();

function requestOf(c: Call): unknown {
  const run = own('Run', c.ids[0], c);
  if (run.source !== 'server') throw new Failure(409, 'invalidState', 'Only a run that was started here has a request.');
  const { id: _id, ...request } = record('RunRequest', started.get(run.id) ?? { subjectId: run.subjectId, judgeId: run.judgeId, profileId: run.profileId, selection: run.selection, steps: run.steps, packIds: Number(run.packTrials) > 0 ? ['pack_shop'] : [], settings: { trials: run.trials, seed: run.seed, temperature: 0.2, limits: { maxCostUsd: run.maxCostUsd } }, executor: run.executor, runnerId: run.runnerId });
  return { ...request, name: run.name, labels: run.labels };
}

function newRun(c: Call, subject: Row, source: Partial<Row>): Row {
  const run = store.add('Run', { tenantId: subject.tenantId, name: String(c.body.name ?? '') || `${subject.name}`, state: subject.runnerOnly ? 'waitingForRunner' : 'running', source: 'server', executor: 'server', executorName: 'server', subjectId: subject.id, judgeId: c.body.judgeId, profileId: c.body.profileId, subjectName: subject.name, subjectAccess: subject.access, provider: subject.provider, model: subject.model, harness: subject.harness, selection: c.body.selection ?? ['full'], trials: 3, trialCount: 24, caseCount: 8, telemetryLevel: 'standard', telemetryComplete: true, epoch: 1, labels: c.body.labels ?? {}, startedUtc: nowIso(), createdUtc: nowIso(), updatedUtc: nowIso(), createdByUserId: c.user.id, ...source });
  started.set(run.id, { ...c.body, idempotencyKey: null });
  emit('run.created', String(subject.tenantId), run.id, shape('Run', run, false));
  return run;
}

/** Numbers that stay the same for the same name. */
const fixed = (name: string, low: number, high: number): number => { let h = 7; for (const c of name) h = (h * 31 + c.codePointAt(0)!) % 9973; return low + ((h % 1000) / 1000) * (high - low); };
const spread = (middle: number, count: number) => ({ count, mean: middle * 1.2, minimum: middle * 0.2, p05: count < 20 ? null : middle * 0.35, p25: middle * 0.7, median: middle, p75: middle * 1.5, p95: count < 20 ? null : middle * 2.8, maximum: middle * 6 });

/** Dimensions of the selection `ranking`. */
const ABLE = ['reasoning', 'instructions', 'grounding', 'output', 'code', 'tools', 'agency', 'review', 'policy', 'context'];

/** What five or more models would say about the tests. The numbers follow from the names. */
function testQuality(c: Call): Record<string, unknown> {
  const ask = (k: string) => c.query.get(k) || null;
  const row = (id: string, dimension: string, sub: string, key: string | null) => {
    const name = key ?? id, solveRate = Math.max(0, Math.min(1, fixed(`${name}q`, -0.1, 1.15))), discrimination = solveRate === 0 || solveRate === 1 ? null : fixed(`${name}d`, -0.35, 0.95);
    const flags = [...(solveRate === 0 ? ['nobodySolves'] : []), ...(solveRate === 1 ? ['everybodySolves'] : []), ...(discrimination !== null && discrimination < -0.2 ? ['negativeDiscrimination'] : [])];
    return { template: id, caseKey: key, dimension, subDimension: `${dimension}.${sub}`, models: 6, cases: key === null ? 3 : 1, solveRate, meanScore: Math.min(1, solveRate * 0.8 + 0.2), discrimination, flags, review: key === null && flags.some((f) => f !== 'everybodySolves') };
  };
  const templates = Object.entries(DIMENSIONS).flatMap(([dimension, subs]) => subs.flatMap((sub) => ['basic', 'trap', 'control'].map((kind) => ({ id: `${dimension}.${sub}.${kind}`, dimension, sub }))));
  const wanted = ask('template'), flag = ask('flag');
  const rows = wanted === null ? templates.map((x) => row(x.id, x.dimension, x.sub, null)) : templates.filter((x) => x.id === wanted).flatMap((x) => [1, 2, 3].map((n) => row(x.id, x.dimension, x.sub, `${x.id}#00${n}`)));
  return page(rows.filter((r) => (ask('dimension') === null || r.dimension === ask('dimension')) && (flag === null || (flag === 'review' ? r.review : r.flags.includes(flag)))), c);
}

/** Speed, use and behavior of an entry of the leaderboard. */
function profileOf(e: Record<string, unknown>): Record<string, unknown> {
  const name = `${String(e.model)}${String(e.harness ?? '')}`, own = (e.dimensions as Row[]).filter((d) => d.ranked), tokens = Math.round(fixed(name, 60, 900)), speed = fixed(`${name}s`, 12, 95), graded = own.length * 24;
  const part = (id: string, dimension: string, score: number, trials: number) => ({ id, dimension, score: Math.min(1, Math.max(0, score)), trials, solved: Math.round(trials * Math.min(1, Math.max(0, score))), medianAnswerMs: (fixed(name + dimension, 0.6, 1.8) * tokens * 1000) / speed, meanOutputTokens: tokens * fixed(dimension + name, 0.5, 1.6) });
  const parts = own.map((d) => part(String(d.dimension), String(d.dimension), Number(d.score), 24));
  const solved = parts.reduce((n, p) => n + p.solved, 0), failed = Math.round((graded - solved) / 3), hosted = e.provider !== 'ollama';
  return {
    rankFrom: e.rankFrom, rankTo: e.rankTo, pool: e.pool, model: e.model, harness: e.harness, score: e.score, runIds: [...new Set(own.map((d) => String(d.runId)))], endpointHosts: [hosted ? 'api.example.com' : '192.168.1.20'], graded, solved, partial: graded - solved - failed, failed, errors: Math.round(fixed(`${name}e`, 0, 3)), checksTotal: graded * 4, checksPassed: Math.round(graded * 4 * (0.4 + 0.6 * (solved / Math.max(1, graded)))),
    repeatedCases: Math.round(graded / 3), steadyCases: Math.round((graded / 3) * fixed(name, 0.6, 1)), requests: graded, retries: Math.round(fixed(`${name}r`, 0, 5)), inputTokens: graded * 210, outputTokens: graded * tokens, reasoningTokens: Math.round(graded * tokens * fixed(name, 0.1, 0.6)), costUsd: hosted ? (graded * tokens * fixed(`${name}c`, 2, 12)) / 1000000 : null, tokensPerSecond: e.tokensPerSecond,
    answerMs: graded > 0 ? spread((tokens * 1000) / speed, graded) : null, firstOutputMs: hosted && graded > 0 ? spread(fixed(name, 180, 1400), graded) : null, answerTokensPerSecond: graded > 0 ? spread(speed, graded) : null, answerTokens: graded > 0 ? spread(tokens, graded) : null, dimensions: parts,
    subDimensions: own.flatMap((d) => ['first', 'second'].map((s) => part(`${String(d.dimension)}.${s}`, String(d.dimension), Number(d.score) + fixed(name + s + String(d.dimension), -0.2, 0.2), 12))), tests: own.flatMap((d) => ['first.a', 'first.b', 'second.a'].map((s) => part(`${String(d.dimension)}.${s}`, String(d.dimension), Number(d.score) + fixed(name + s + String(d.dimension), -0.35, 0.35), 8))),
  };
}

function analytics(kind: 'leaderboard' | 'models' | 'scores' | 'latency' | 'usage' | 'errors', c: Call): Record<string, unknown> {
  const probe = select([], c);
  void probe;
  const since = Date.parse(c.query.get('createdAfterUtc') ?? '1970-01-01T00:00:00Z');
  const filter = (k: string, r: Row) => c.query.get(k) === null || r[k] === c.query.get(k);
  const runs = store.all('Run').filter((r) => (c.user.role === 'systemAdministrator' || r.tenantId === c.user.tenantId) && (!c.query.get('tenantId') || r.tenantId === c.query.get('tenantId')) && Date.parse(String(r.createdUtc)) >= since && (kind === 'latency' || kind === 'usage' || kind === 'errors' || testsOf(r) === (c.query.get('tests') ?? 'original')) && filter('subjectId', r) && filter('model', r));
  const byId = new Map(runs.map((r) => [r.id, r]));
  const dimension = c.query.get('dimension');
  if (kind === 'leaderboard' || kind === 'models') {
    const newest = new Map<string, Row[]>();
    for (const r of [...runs].filter((x) => x.overallScore !== null && x.state === 'completed' && x.source !== 'replay').sort((a, b) => String(b.startedUtc ?? b.createdUtc).localeCompare(String(a.startedUtc ?? a.createdUtc)))) { const k = `${String(r.model ?? r.subjectName)}|${String(r.harness ?? '')}`; newest.set(k, [...(newest.get(k) ?? []), r]); }
    const entries = [...newest.values()].map((list) => {
      const own = new Map<string, Row>();
      for (const r of list) for (const d of store.all('RunDimension').filter((x) => x.runId === r.id && x.score !== null)) if (!own.has(String(d.dimension))) own.set(String(d.dimension), { ...d, runId: r.id, runName: r.name, atUtc: r.startedUtc ?? r.createdUtc, judgeModel: r.judgeModel ?? null });
      return { list, own };
    }).filter((e) => e.own.size > 0);
    const counted = dimension ? [dimension] : ABLE;
    const rows = entries.map(({ list, own }) => {
      const missing = counted.filter((d) => !own.has(d)), ranked = missing.length === 0, first = list[0]!, hosted = !/\d+b\b/.test(String(first.model));
      const mean = (f: string) => { const v = counted.map((d) => own.get(d)?.[f]); return !ranked || v.some((x) => typeof x !== 'number') ? null : v.reduce<number>((a, x) => a + Number(x), 0) / v.length; };
      return {
        rankFrom: null as number | null, rankTo: null as number | null, groups: [] as number[], pool: 0, poolModels: 0, smallestDifference: null as number | null, reasons: ranked ? [] as Row[] : [{ code: 'rankMissingDimensions', text: `Dimensions that count were not measured: ${missing.join(', ')}.`, parameters: { dimensions: missing.join(',') } }], notMeasured: [] as string[], casesTooLong: hosted ? 0 : 4, runId: String(own.get(counted.find((d) => own.has(d)) ?? '')?.runId ?? first.id),
        setup: { hardware: hosted ? 'Example Cloud' : 'NVIDIA GB10', quantization: hosted ? null : 'Q4_K_M', parameterSize: hosted ? null : '8.0B', contextTokens: hosted ? null : 32768, trials: 3, seed: 2026, maxContextTokens: 16000, maxToolIterations: 12, temperature: 0, topP: null, maxTokens: null, reasoningEffort: null, suiteVersions: Object.fromEntries([...own.keys()].sort().map((d) => [d, '4'])) }, comparisons: [] as { model: unknown; harness: unknown; difference: number; standardError: number; pValue: number; separable: boolean }[],
        model: first.model ?? first.subjectName, harness: first.harness ?? null, provider: first.provider ?? null, subjectId: first.subjectId ?? null, subjectName: first.subjectName ?? null, score: mean('score'), low: mean('low'), high: mean('high'),
        cases: counted.reduce((n, d) => n + Number(own.get(d)?.cases ?? 0), 0), runs: list.length, tokensPerSecond: (list.find((r) => typeof r.tokensPerSecond === 'number')?.tokensPerSecond as number | undefined) ?? null, lastUtc: first.startedUtc ?? first.createdUtc,
        dimensions: [...own.values()].map((d) => ({ dimension: d.dimension, score: d.score, low: d.low, high: d.high, cases: d.cases, confidence: d.confidence, subDimensions: 2, capability: ABLE.includes(String(d.dimension)), comparable: true, ranked: counted.includes(String(d.dimension)), judgeModel: d.judgeModel, runId: d.runId, runName: d.runName, atUtc: d.atUtc })).sort((a, b) => String(a.dimension).localeCompare(String(b.dimension))),
      };
    }).sort((a, b) => (b.score ?? -1) - (a.score ?? -1));
    // The server compares the cases of two models. Here a fixed distance does it.
    const APART = 0.09, pool = rows.filter((r) => r.score !== null);
    if (pool.length === 1) { Object.assign(pool[0]!, { score: null, low: null, high: null, reasons: [{ code: 'rankNothingToCompare', text: 'No other model has scores that cover the same dimensions.', parameters: {} }] }); pool.length = 0; }
    const scores = pool.map((r) => r.score!);
    // Neighbors in the order of the scores form a group as long as its ends are not apart.
    const groups = scores.map((top, a) => ({ a, b: scores.findLastIndex((x) => top - x <= APART) })).filter((g, n, list) => n === 0 || g.b > list[n - 1]!.b);
    pool.forEach((r, at) => Object.assign(r, {
      rankFrom: 1 + scores.filter((x) => x - scores[at]! > APART).length, rankTo: pool.length - scores.filter((x) => scores[at]! - x > APART).length, pool: 1, poolModels: pool.length, smallestDifference: APART, groups: groups.flatMap((g, n) => (at >= g.a && at <= g.b ? [n + 1] : [])),
      comparisons: pool.filter((x) => x !== r).map((x) => { const difference = r.score! - x.score!; return { model: x.model, harness: x.harness, difference, standardError: APART / 2.8, pValue: Math.abs(difference) > APART ? 0.0004 : Math.min(1, 0.06 / Math.max(0.05, Math.abs(difference) / APART)), separable: Math.abs(difference) > APART }; }),
    }));
    return page(kind === 'models' ? rows.map(profileOf) : rows, c);
  }
  if (kind === 'scores') {
    const points = runs.filter((r) => r.overallScore !== null).flatMap((r) => [{ dimension: 'overall', score: r.overallScore, low: r.overallLow, high: r.overallHigh, cases: r.caseCount }, ...store.all('RunDimension').filter((d) => d.runId === r.id)].filter((d) => !dimension || d.dimension === dimension).map((d) => ({ runId: r.id, runName: r.name, subjectId: r.subjectId, model: r.model, dimension: d.dimension, score: d.score, low: d.low, high: d.high, cases: d.cases, selection: r.selection, selectionHash: d.dimension === 'overall' ? String((r.selection as string[]).join()).replace(/[^a-z]/g, '').slice(0, 16) : `${String(d.dimension)}0`, atUtc: r.completedUtc, subDimensions: Number(r.dimensionCount) * 2, judged: r.judgeId !== null, complete: r.complete })));
    return page(points, c);
  }
  const requests = store.all('ModelRequest').filter((r) => byId.has(String(r.runId)));
  if (kind === 'latency') {
    const groups = new Map<string, number[]>();
    for (const r of requests) { const k = String(r.servedModel); groups.set(k, [...(groups.get(k) ?? []), Number(r.durationMs)]); }
    return page([...groups].map(([key, list]) => { const s = list.sort((a, b) => a - b); return { key, source: 'attempts', count: s.length, minimumMs: s[0], medianMs: s[Math.floor(s.length / 2)], meanMs: s.reduce((a, b) => a + b, 0) / s.length, p95Ms: s.length >= 20 ? s[Math.floor(s.length * 0.95)] : null, maximumMs: s.at(-1) }; }), c);
  }
  if (kind === 'usage') {
    const by = c.query.get('groupBy') ?? 'model';
    const groups = new Map<string, Row[]>();
    for (const r of runs.filter((x) => totalsOf(x).requests > 0)) { const k = by === 'day' ? String(r.createdUtc).slice(0, 10) : String(r[by] ?? ''); groups.set(k, [...(groups.get(k) ?? []), r]); }
    const parts = (l: Row[], of?: string): PartNumbers[] => l.flatMap((r) => totalsOf(r).parts).filter((x) => of === undefined || x.part === of);
    const cost = (l: PartNumbers[]) => { const known = l.flatMap((x) => (x.costUsd === null ? [] : [x.costUsd])); return known.length === 0 ? null : known.reduce((n, x) => n + x, 0); };
    const sum = (l: Row[], ...fields: string[]) => l.reduce((n, r) => n + fields.reduce((m, k) => m + Number(r[k] ?? 0), 0), 0);
    const kinds = ['', 'measurement', 'pack', 'judge', 'earlier'];
    const all = (what: string) => kinds.map((k) => (k === '' ? what[0]!.toLowerCase() + what.slice(1) : k + what));
    return page([...groups].sort(([a], [b]) => (a < b ? -1 : 1)).map(([key, l]) => ({
      key, runs: l.length, trials: sum(l.filter((r) => r.source !== 'replay'), 'completedTrials'), requests: sum(l, ...all('Requests')), inputTokens: sum(l, ...all('InputTokens')), outputTokens: sum(l, ...all('OutputTokens')), costUsd: cost(parts(l)),
      measurementRequests: sum(l, 'measurementRequests'), measurementInputTokens: sum(l, 'measurementInputTokens'), measurementOutputTokens: sum(l, 'measurementOutputTokens'), measurementCostUsd: cost(parts(l, 'measurements')),
      judgeRequests: sum(l, 'judgeRequests'), judgeInputTokens: sum(l, 'judgeInputTokens'), judgeOutputTokens: sum(l, 'judgeOutputTokens'), judgeCostUsd: cost(parts(l, 'judge')),
      costWithoutJudgeUsd: cost(parts(l).filter((x) => x.part !== 'judge')), unpricedRunsWithoutJudge: l.filter((r) => totalsOf(r).unknown.some((x) => x !== 'judge')).length,
      pricedRuns: l.filter((r) => totalsOf(r).costUsd !== null).length, unpricedRuns: l.filter((r) => totalsOf(r).unknown.length > 0).length,
    })), c);
  }
  const groups = new Map<string, Row[]>();
  for (const t of store.all('Trial').filter((x) => x.errorClass && byId.has(String(x.runId)) && (!dimension || x.dimension === dimension))) { const k = `${t.errorClass}|${byId.get(String(t.runId))!.model}`; groups.set(k, [...(groups.get(k) ?? []), t]); }
  return page([...groups].map(([k, l]) => ({ errorClass: k.split('|')[0], model: k.split('|')[1], count: l.length, runs: new Set(l.map((x) => x.runId)).size, lastUtc: l.map((x) => String(x.createdUtc)).sort().at(-1), example: l[0]!.error })).sort((a, b) => b.count - a.count), c);
}

const NO_PARTS = { measurementRequests: 0, measurementInputTokens: 0, measurementOutputTokens: 0, measurementCostUsd: null, judgeRequests: 0, judgeInputTokens: 0, judgeOutputTokens: 0, judgeCostUsd: null, costWithoutJudgeUsd: null, unpricedRunsWithoutJudge: 0, pricedRuns: 0, unpricedRuns: 0 };
const totalsOf = (run: Row) => runTotals(run as unknown as Parameters<typeof runTotals>[0]);

function usageOf(run: Row): Record<string, unknown> {
  const requests = store.all('ModelRequest').filter((r) => r.runId === run.id);
  const trials = new Map(store.all('Trial').filter((t) => t.runId === run.id).map((t) => [t.id, t]));
  const by = (key: (r: Row) => string) => { const g = new Map<string, Row[]>(); for (const r of requests) g.set(key(r), [...(g.get(key(r)) ?? []), r]); return [...g].map(([k, l]) => ({ key: k, runs: 1, trials: new Set(l.map((r) => r.trialId)).size, requests: l.length, inputTokens: l.reduce((a, r) => a + Number(r.inputTokens), 0), outputTokens: l.reduce((a, r) => a + Number(r.outputTokens), 0), costUsd: l[0]!.costUsd === null ? null : l.reduce((a, r) => a + Number(r.costUsd), 0), ...NO_PARTS })); };
  const names = { cases: 'subject', measurements: 'performance', packs: 'packs', judge: 'judge', earlier: 'earlier' } as const;
  const prefix = { cases: 'i', measurements: 'measurementI', packs: 'packI', judge: 'judgeI', earlier: 'earlierI' } as const;
  const replay = run.source === 'replay';
  const purposes = totalsOf(run).parts.map((x) => { const inputTokens = Number(run[`${prefix[x.part]}nputTokens`] ?? 0); return { key: names[x.part], runs: 1, trials: x.part === 'cases' ? run.completedTrials : 0, requests: x.requests, inputTokens, outputTokens: x.tokens - inputTokens, costUsd: x.costUsd, ...NO_PARTS }; });
  return {
    ...Object.fromEntries(contract.records.RunUsage!.fields.filter((f) => !f.name.startsWith('by')).map((f) => [f.name, run[f.name] ?? (f.nullable ? null : 0)])),
    byDimension: replay ? [] : by((r) => String(trials.get(String(r.trialId))?.dimension ?? '')), byTemplate: replay ? [] : by((r) => String(trials.get(String(r.trialId))?.template ?? '')), byPurpose: purposes.sort((a, b) => a.key.localeCompare(b.key)),
  };
}

/** Checks have a duration and no start, as on the real server. */
function timeline(c: Call): Record<string, unknown> {
  const trial = own('Trial', c.ids[0], c);
  const of = (kind: string) => store.all(kind).filter((r) => r.trialId === trial.id);
  const requests = of('ModelRequest');
  const items = [
    ...of('Turn').map((r) => ({ id: r.id, parentId: null, kind: 'turn', name: `#${Number(r.turnIndex) + 1}`, status: null, r })), ...requests.map((r) => ({ id: r.id, parentId: r.turnId, kind: 'request', name: r.requestedModel, status: r.status, r })),
    ...of('RequestAttempt').map((r) => ({ id: r.id, parentId: r.requestId, kind: 'attempt', name: `#${r.number}`, status: r.errorClass ? 'failed' : 'succeeded', r })), ...of('ToolCallRecord').map((r) => ({ id: r.id, parentId: of('Turn')[0]?.id ?? null, kind: 'toolCall', name: r.name, status: r.isError ? 'failed' : 'succeeded', r })),
    ...of('WorkspaceCommand').map((r) => ({ id: r.id, parentId: of('ToolCallRecord')[0]?.id ?? null, kind: 'command', name: r.executable, status: r.exitCode === 0 ? 'succeeded' : 'failed', r })), ...of('Check').map((r) => ({ id: r.id, parentId: null, kind: 'check', name: r.checkKey, status: r.status, r })),
  ];
  return page(items.map(({ r, ...x }, position) => ({ ...x, startOffsetMs: (r as Row).startOffsetMs ?? null, durationMs: (r as Row).durationMs ?? (r as Row).totalMs ?? null, position })), c);
}

function serverInfo(): Record<string, unknown> {
  const runs = store.all('Run');
  const { id: _id, ...info } = record('ServerInfo', { product: 'Waffle', version: '0.2.0', commit: 'mock', runtime: '.NET 10.0', operatingSystem: 'Linux 6.8', instanceId, startedUtc: nowIso(), databaseType: 'sqlite', schemaVersion: 2, developmentKeys: true, inContainer: true, serverExecutorAvailable: true, activeRuns: runs.filter((r) => r.state === 'running').length, queuedRuns: runs.filter((r) => r.state === 'queued' || r.state === 'waitingForRunner').length, contentBytes: 41200000, contentLimitBytes: 10737418240, maxPageSize: 1000 });
  return info;
}
const health = () => ({ status: 'ready', checks: { database: 'ok', server: 'ok' } });
const settingsNow = () => { const settings = store.all('SettingInfo').map((s) => shape('SettingInfo', s, false)); return { settings, restartRequired: settings.some((s) => s.pendingRestart) }; };
const job = (c: Call, v: Record<string, unknown>) => { const j = store.add('Job', { tenantId: c.tenant, state: 'completed', progressDone: 1, progressTotal: 1, attempts: 1, maxAttempts: 3, createdByUserId: c.user.id, startedUtc: nowIso(), completedUtc: nowIso(), createdUtc: nowIso(), updatedUtc: nowIso(), ...v }); setTimeout(() => emit('job.updated', c.tenant, null, shape('Job', j, false)), 200); return j; };

const HANDLERS: Record<string, Handler> = {
  'GET /api/v1/server/info': serverInfo,
  'GET /api/v1/settings': settingsNow,
  'PUT /api/v1/settings': (c) => {
    const changes = (c.body.values ?? {}) as Record<string, string | null>;
    for (const [name, value] of Object.entries(changes)) {
      const s = store.all('SettingInfo').find((x) => x.name === name);
      if (!s) throw new Failure(400, 'validationFailed', 'Unknown setting.', [`values.${name}`], 'unknown');
      if (s.overridden) throw new Failure(409, 'settingOverridden');
      if (value !== null && s.type === 'integer' && !(Number(value) >= Number(s.minimum) && Number(value) <= Number(s.maximum))) throw new Failure(400, 'validationFailed', 'Out of range.', [`values.${name}`], 'outOfRange');
      if (s.secret) s.isSet = value !== null; else s.value = value ?? s.defaultValue;
      s.pendingRestart = s.applies === 'restart';
    }
    emit('settings.updated', null, null, { names: Object.keys(changes) });
    return settingsNow();
  },
  'POST /api/v1/server/restart': () => { emit('server.stopping', null, null, {}); downUntil = Date.now() + 1500; setTimeout(() => { instanceId = randomUUID(); store.all('SettingInfo').forEach((s) => { s.pendingRestart = false; }); for (const s of sockets.keys()) s.close(1001); }, 50); return { status: 'restarting', checks: {} }; },
  'GET /api/v1/auth/me': (c) => ({ user: shape('User', c.user, false), tenant: shape('Tenant', store.find('Tenant', c.user.tenantId)!, false), role: c.user.role, credentialId: null, sessionId: 'session', expiresUtc: new Date(Date.now() + 8 * 3600000).toISOString(), canReadContent: canReadContent(c.user) }),
  'POST /api/v1/auth/password': (c) => { if (store.passwords.get(c.user.id) !== c.body.currentPassword) throw new Failure(400, 'invalidCredentials', 'The current password is wrong.', ['currentPassword'], 'incorrect'); store.passwords.set(c.user.id, String(c.body.newPassword)); return undefined; },
  'POST /api/v1/subjects/{id}/test': (c) => { const s = own('Subject', c.ids[0], c); const works = !s.runnerOnly && !String(s.endpoint).includes('bad'); Object.assign(s, { lastTestUtc: nowIso(), lastTestSucceeded: works, lastTestMessage: works ? 'Answered in 412 ms' : 'The endpoint did not answer.' }); return record0('SubjectTestResponse', works ? { succeeded: true, message: 'It answered.', servedModel: s.model, reply: `I am ${s.model}, a language model. I write and explain code, and I summarize long texts.`, durationMs: 412, firstOutputMs: 96, outputTokensPerSecond: 74.7, inputTokens: 38, outputTokens: 24, reasoningTokens: null, toolCalling: s.enableTools === false ? 'off' : 'works' } : { succeeded: false, message: 'The endpoint did not answer.', errorCode: s.runnerOnly ? 'runnerRequired' : 'endpointUnreachable', durationMs: 5000 }); },
  // The address decides the answer, so that a test can have each one.
  'POST /api/v1/subjects/models': async (c) => {
    writeTenant(c);
    const endpoint = String(c.body.endpoint ?? '');
    const fail = (reason: string, message: string): never => { throw new Failure(502, 'endpointFailed', message).with({ reason }); };
    if (!/^https?:\/\//.test(endpoint)) throw new Failure(400, 'validationFailed', 'The endpoint is not valid.', ['endpoint']);
    if (c.body.secretId) own('Secret', String(c.body.secretId), c);
    if (c.body.runnerOnly) throw new Failure(400, 'subjectInvalid', 'No runner.').with({ reason: 'runnerRequired' });
    if (endpoint.includes('slow')) await new Promise((resolve) => setTimeout(resolve, 1500));
    if (endpoint.includes('refused') || endpoint.includes(':9/')) fail('unreachable', 'Connection refused.');
    if (endpoint.includes('locked') && c.body.apiKey !== 'sk-open') fail('unauthorized', 'HTTP 401');
    if (endpoint.includes('late')) fail('timedOut', 'No answer.');
    if (endpoint.includes('nolist')) fail('notOffered', 'HTTP 404');
    if (endpoint.includes('empty')) return page([], c);
    return page((endpoint.includes('slow') ? ['slow-model'] : c.body.provider === 'ollama' ? ['gemma3:4b', 'llama3.2:latest', 'nomic-embed-text:latest', 'qwen3:8b'] : ['large-1', 'model-1', 'small-3b-instruct']).map((id) => ({ id })), c);
  },
  'GET /api/v1/subjects/{id}/models': (c) => { const s = own('Subject', c.ids[0], c); return page([{ id: s.model }, { id: 'small-3b-instruct' }], c); },
  'GET /api/v1/templates': (c) => {
    const suiteId = c.query.get('suiteId'), origin = c.query.get('origin') ?? 'builtIn', query = new URLSearchParams(c.query);
    if (!['all', 'builtIn', 'own'].includes(origin)) throw new Failure(400, 'validationFailed', 'No such origin.', ['origin']);
    if (suiteId) own('Suite', suiteId, c);
    query.delete('suiteId'); query.delete('origin');
    const mine = (r: Row) => { const suite = store.find('Suite', r.suiteId); return r.builtIn === true || (suite !== undefined && (c.user.role === 'systemAdministrator' ? !query.get('tenantId') || suite.tenantId === query.get('tenantId') : suite.tenantId === c.user.tenantId)); };
    return page(select(store.all('TemplateInfo').filter((r) => mine(r) && (suiteId ? r.suiteId === suiteId : origin === 'all' || (origin === 'builtIn') === r.builtIn)), { ...c, query }).map((r) => shape('TemplateInfo', r, true)), c);
  },
  'POST /api/v1/templates/{id}/preview': (c) => {
    const row = template(c), seed = Number(c.body.seed ?? 1), variants = Number(c.body.variants ?? 3), factoryTests = versionOf(c), x = tests.find(String(row.suiteId), row.id)!;
    return { templateId: row.id, seed, factoryTests, cases: cases.preview(x, seed, variants, factoryTests === 'original' && row.builtIn === true) };
  },
  'POST /api/v1/templates/{id}/copy': (c) => {
    const row = template(c), seed = Number(c.body.seed ?? 1), variant = Number(c.body.variant ?? 0), x = tests.find(String(row.suiteId), row.id)!, how = String(c.body.cases ?? 'one');
    const list = cases.all(x, seed).filter((y) => y.enabled), one = list.find((y) => `${row.id}/${y.key}` === c.body.caseId) ?? list.find((y) => y.variant === variant) ?? list[0], start = { ...x.definition, id: null, description: `A copy of ${row.id}.` };
    const taken = how === 'all' ? list : list.slice(0, Number(c.body.count ?? 1));
    const definition = how !== 'one' ? { ...define(start), casesOnly: true, cases: taken.map((y, i) => caseOf({ ...y.definition, id: `case-${i + 1}`, replaces: null })) } : x.generator === null ? { ...x.definition, id: null } : one ? { ...asTest(start, one.definition), id: null, description: start.description } : null;
    return { templateId: row.id, caseId: `${row.id}/${one?.key ?? `v${variant}`}`, seed, variant, copyable: definition !== null, copyBlock: definition === null ? 'noCase' : null, definition, caseCount: how === 'one' ? 1 : taken.length };
  },
  'POST /api/v1/tests/patterns': (c) => ({ patterns: explain((c.body.patterns ?? []) as string[], [String(c.body.sample ?? '')]) }),
  'POST /api/v1/tests/check': (c) => { if (c.body.suiteId) own('Suite', String(c.body.suiteId), c); definitionOf(c); return checkTest(c.body, Object.keys(DIMENSIONS), testProblem); },
  'GET /api/v1/suites/{id}/tests/{testId}': (c) => tests.detail(storedTest(c)),
  'POST /api/v1/suites/{id}/tests': (c) => {
    const suite = own('Suite', c.ids[0], c), definition = definitionOf(c);
    if (suite.builtIn) throw new Failure(409, 'builtIn');
    if (!String(c.body.name ?? '').trim()) throw new Failure(400, 'validationFailed', 'A name is required.', ['name'], 'required');
    refuse(definition);
    if (c.body.suiteHash && c.body.suiteHash !== suite.hash) throw new Failure(409, 'conflict', 'The suite changed.', ['suiteHash'], 'changed');
    const made = tests.save(suite.id, bare(definition), String(c.body.name));
    cases.whole(made, definition, c.user);
    return suiteChanged(suite, tests.detail(made));
  },
  'PUT /api/v1/suites/{id}/tests/{testId}': (c) => {
    const stored = storedTest(c), suite = own('Suite', c.ids[0], c), definition = definitionOf(c);
    if (suite.builtIn) throw new Failure(409, 'builtIn');
    if (stored.generator !== null) throw new Failure(409, 'invalidState');
    if (c.body.suiteHash !== suite.hash) throw new Failure(409, 'conflict', 'The suite changed.', ['suiteHash'], 'changed');
    refuse(definition);
    const made = tests.save(suite.id, { ...bare(definition), id: stored.definition.id });
    cases.whole(made, definition, c.user);
    return suiteChanged(suite, tests.detail(made));
  },
  'DELETE /api/v1/suites/{id}/tests/{testId}': (c) => {
    const stored = storedTest(c), suite = own('Suite', c.ids[0], c);
    if (suite.builtIn) throw new Failure(409, 'builtIn');
    if (c.query.get('suiteHash') !== suite.hash) throw new Failure(409, 'conflict', 'The suite changed.', ['suiteHash'], 'changed');
    tests.remove(suite.id, String(stored.definition.id));
    return suiteChanged(suite, undefined);
  },
  'GET /api/v1/suites/{id}/tests/{testId}/cases': (c) => {
    const x = storedTest(c), seed = Number(c.query.get('seed') ?? 1), query = new URLSearchParams(c.query);
    query.delete('seed'); query.delete('search');
    const word = (c.query.get('search') ?? '').toLowerCase(), rows = cases.all(x, seed).filter((y) => word === '' || JSON.stringify(y.definition).toLowerCase().includes(word)).map((y) => cases.info(x, y) as Row);
    return page(select(rows, { ...c, query }).map((r) => shape('TestCaseInfo', r, true)), c);
  },
  'POST /api/v1/suites/{id}/tests/{testId}/cases': (c) => {
    const x = storedTest(c);
    ((c.body.cases ?? []) as { definition: Record<string, unknown> }[]).forEach((y, i) => refuseCase(x, y.definition, `cases[${i}].definition`));
    return casesChanged(c, () => cases.add(x, c.body, c.user));
  },
  'POST /api/v1/suites/{id}/tests/{testId}/cases/bulk': (c) => { const x = storedTest(c); return casesChanged(c, () => cases.act(x, String(c.body.action), (c.body.keys ?? []) as string[], c.body.testHash, Number(c.body.seed ?? 1), c.user)); },
  'GET /api/v1/suites/{id}/tests/{testId}/cases/{key}': (c) => { const found = cases.detail(storedTest(c), c.ids[2]!, Number(c.query.get('seed') ?? 1)); if (!found) throw new Failure(404, 'notFound'); return shape('TestCaseDetail', found as Row, false); },
  'PUT /api/v1/suites/{id}/tests/{testId}/cases/{key}': (c) => {
    const x = storedTest(c), seed = Number(c.query.get('seed') ?? 1);
    if (!cases.detail(x, c.ids[2]!, seed)) throw new Failure(404, 'notFound');
    refuseCase(x, definitionOf(c), 'definition');
    return shape('TestCaseDetail', casesChanged(c, () => cases.put(x, c.ids[2]!, c.body, seed, c.user)) as Row, false);
  },
  'DELETE /api/v1/suites/{id}/tests/{testId}/cases/{key}': (c) => { const x = storedTest(c); return casesChanged(c, () => cases.act(x, 'delete', [c.ids[2]!], c.query.get('testHash'), 1, c.user)); },
  'PUT /api/v1/suites/{id}/tests/{testId}/changes': (c) => { const x = storedTest(c); return casesChanged(c, () => { cases.settings(x, c.body, c.user); return tests.detail(x); }); },
  'DELETE /api/v1/suites/{id}/tests/{testId}/changes': (c) => { const x = storedTest(c); if (c.query.get('testHash') !== cases.hashOf(x)) throw new Failure(409, 'conflict', 'The test changed.', ['testHash'], 'changed'); return casesChanged(c, () => ({ results: [cases.restore(x)] })); },
  'GET /api/v1/tests/changes': (c) => page(cases.changed(), c),
  'GET /api/v1/tests/changes/summary': () => { const list = cases.changed(); return { changesHash: cases.changesHash(), changedTests: list.length, testsOff: list.filter((x) => x.enabled === false).length, valid: true }; },
  'DELETE /api/v1/tests/changes': (c) => { if (c.query.get('changesHash') !== cases.changesHash()) throw new Failure(409, 'conflict', 'The tests changed.', ['changesHash'], 'changed'); return { results: cases.changed().map((x) => cases.restore(tests.find(String(x.suiteId), String(x.testId))!)) }; },
  'POST /api/v1/tests/bulk': bulkTests,
  'GET /api/v1/analytics/test-sets': (c) => {
    if (c.query.get('ordering')) throw new Failure(400, 'validationFailed', 'This list cannot be put into this order.', ['ordering']);
    const sets = new Map<string, Row[]>();
    for (const r of store.all('Run').filter((x) => x.overallScore !== null && (c.user.role === 'systemAdministrator' || x.tenantId === c.user.tenantId))) sets.set(testsOf(r), [...(sets.get(testsOf(r)) ?? []), r]);
    return page([...sets].sort(([a], [b]) => Number(b === 'original') - Number(a === 'original')).map(([name, runs]) => ({ tests: name, runs: runs.length, changedTests: runs[0]!.changedTests, lastUtc: runs.map((r) => String(r.createdUtc)).sort().at(-1) })), c);
  },
  'POST /api/v1/suites/upload': (c) => store.add('Suite', { tenantId: writeTenant(c), name: c.query.get('name') || 'Uploaded suite', description: c.query.get('description'), hash: 'sha256:up', fileCount: 1, sizeBytes: 400, suiteCount: 1, templateCount: 2, dimensions: ['grounding'], valid: true, createdUtc: nowIso(), updatedUtc: nowIso() }),
  'POST /api/v1/packs/upload': (c) => newPack(c, c.query.get('name') || 'Uploaded pack', c.query.get('description'), 'pack_shop'),
  'POST /api/v1/packs': (c) => { if (!String(c.body.name ?? '').trim()) throw new Failure(400, 'validationFailed', 'A name is required.', ['name'], 'required'); return newPack(c, String(c.body.name), (c.body.description as string | null) ?? null, null); },
  'GET /api/v1/packs': (c) => {
    const origin = c.query.get('origin') ?? 'own', query = new URLSearchParams(c.query);
    if (!['all', 'builtIn', 'own'].includes(origin)) throw new Failure(400, 'validationFailed', 'No such origin.', ['origin']);
    query.delete('origin');
    return page(select(store.all('Pack').filter((r) => origin === 'all' || (origin === 'builtIn') === (r.builtIn === true)), { ...c, query }).map((r) => shape('Pack', r, true)), c);
  },
  'GET /api/v1/packs/{id}/detail': (c) => packs.detail(own('Pack', c.ids[0], c).id, testProblem),
  'PUT /api/v1/packs/{id}/detail': (c) => {
    const row = packOf(c);
    if (c.body.name && store.all('Pack').some((r) => r.id !== row.id && r.name === c.body.name)) throw new Failure(409, 'conflict', 'Taken.', ['name'], 'duplicate');
    refusePack(packs.change(row.id, { pack: c.body.pack as Record<string, unknown> | null, order: c.body.taskOrder as string[] | null, edits: c.body.files as never }));
    for (const k of ['name', 'description']) if (typeof c.body[k] === 'string') row[k] = c.body[k];
    return packChanged(row, packs.detail(row.id, testProblem));
  },
  'POST /api/v1/packs/check': (c) => { if (c.body.packId) own('Pack', String(c.body.packId), c); return packs.check(c.body, testProblem); },
  'POST /api/v1/packs/{id}/copy': (c) => { const row = own('Pack', c.ids[0], c); return newPack(c, String(c.body.name ?? '') || String(row.name), row.description as string | null, row.id); },
  'GET /api/v1/packs/{id}/archive': (c) => { own('Pack', c.ids[0], c); return { type: 'application/zip', bytes: Buffer.from([0x50, 0x4b, 5, 6, ...Array.from({ length: 18 }, () => 0)]) } satisfies Raw; },
  'POST /api/v1/packs/{id}/tasks': (c) => { const row = packOf(c, false), made = packs.saveTask(row.id, null, c.body.task as Record<string, unknown>, (c.body.files ?? []) as never); refusePack(made.found); return packChanged(row, packs.task(row.id, made.id, testProblem)); },
  'GET /api/v1/packs/{id}/tasks/{taskId}': (c) => taskOf(c),
  'PUT /api/v1/packs/{id}/tasks/{taskId}': (c) => { taskOf(c); const row = packOf(c); refusePack(packs.saveTask(row.id, c.ids[1]!, c.body.task as Record<string, unknown>, (c.body.files ?? []) as never).found); return packChanged(row, taskOf(c)); },
  'DELETE /api/v1/packs/{id}/tasks/{taskId}': (c) => { taskOf(c); const row = packOf({ ...c, body: { packHash: c.query.get('packHash') } }); packs.removeTask(row.id, c.ids[1]!, c.query.get('deleteFiles') === 'true'); return packChanged(row, undefined); },
  'POST /api/v1/packs/{id}/tasks/{taskId}/copy': (c) => { taskOf(c); const row = packOf(c, false); return packChanged(row, packs.task(row.id, packs.copyTask(row.id, c.ids[1]!, (c.body.title as string | null) ?? null), testProblem)); },
  'POST /api/v1/suites/validate': () => ({ valid: true, errors: [], warnings: [], itemCount: 1 }), 'POST /api/v1/packs/validate': () => ({ valid: true, errors: [], warnings: [], itemCount: 1 }),
  'POST /api/v1/suites/{id}/validate': (c) => { const s = own('Suite', c.ids[0], c); return { valid: s.valid, errors: s.errors, warnings: [], itemCount: s.templateCount }; },
  'POST /api/v1/packs/{id}/validate': (c) => { const s = own('Pack', c.ids[0], c); return { valid: s.valid, errors: s.errors, warnings: [], itemCount: s.taskCount }; },
  'GET /api/v1/packs/{id}/files/{fileId}': (c) => { const bytes = packs.bytes(own('Pack', c.ids[0], c).id, c.ids[1]!); if (!bytes) throw new Failure(404, 'notFound'); return { type: 'application/octet-stream', bytes } satisfies Raw; },
  'POST /api/v1/profiles/validate': (c) => { const run = ((c.body.document as Record<string, unknown> | null)?.run ?? {}) as Record<string, unknown>; const bad = Object.keys(run).filter((k) => !RUN_SETTINGS.some((s) => s.name === k)); return { valid: bad.length === 0, errors: bad.map((k) => `run.${k}: there is no such setting.`), warnings: [], itemCount: Object.keys(run).length }; },
  'POST /api/v1/profiles/resolve': (c) => { const p = c.body.profileId ? own('Profile', String(c.body.profileId), c) : null; return { settings: resolved((((c.body.document ?? c.body.profile ?? p?.document) as Record<string, unknown> | null)?.run ?? {}) as Record<string, unknown>, 'run') }; },
  'POST /api/v1/runs/plan': plan,
  'POST /api/v1/runs': (c) => { const p = plan(c) as { factoryTests: string; changedTests: unknown[]; trials: number; applicableCases: number; packs: { trials: number } | null }; return newRun(c, own('Subject', String(c.body.subjectId), c), p.packs && p.trials === 0 ? { trialCount: 0, caseCount: 0, packTrials: p.packs.trials, state: 'running', factoryTests: p.factoryTests, changedTests: p.changedTests } : { packTrials: p.packs?.trials ?? 0, factoryTests: p.factoryTests, changedTests: p.changedTests }); },
  'GET /api/v1/runs/{id}/request': requestOf,
  'PATCH /api/v1/runs/{id}': (c) => { const r = own('Run', c.ids[0], c); Object.assign(r, values('Run', c.body), { updatedUtc: nowIso() }); emit('run.updated', String(r.tenantId), r.id, shape('Run', r, false)); return r; },
  'DELETE /api/v1/runs/{id}': (c) => { const r = own('Run', c.ids[0], c); if (r.pinned) throw new Failure(409, 'pinned'); if (OPEN.has(String(r.state))) throw new Failure(409, 'invalidState'); if (store.all('Baseline').some((b) => b.runId === r.id)) throw new Failure(409, 'inUse'); for (const x of store.all('Comparison').filter((v) => v.baselineRunId === r.id || v.candidateRunId === r.id)) drop('Comparison', x.id); drop('Run', r.id); emit('run.deleted', String(r.tenantId), r.id, { id: r.id }); return undefined; },
  'POST /api/v1/runs/{id}/pause': (c) => move(c, ['queued', 'waitingForRunner', 'running'], 'paused'), 'POST /api/v1/runs/{id}/resume': (c) => move(c, ['paused', 'incomplete', 'failed', 'cancelled'], 'running'),
  'POST /api/v1/runs/{id}/cancel': (c) => move(c, ['queued', 'waitingForRunner', 'running', 'pausing', 'paused'], 'cancelled'),
  'POST /api/v1/runs/{id}/clone': (c) => { const r = own('Run', c.ids[0], c); if (r.judgeId && !store.find('Judge', r.judgeId)) throw new Failure(400, 'validationFailed', 'A record of this run was deleted.', ['judgeId'], 'deleted', { name: String((r.recordNames as Record<string, string>)[String(r.judgeId)]) }); return newRun(c, own('Subject', String(r.subjectId), c), { parentRunId: r.id, name: String(c.body.name ?? `${r.name} copy`) }); },
  'POST /api/v1/runs/{id}/replay': (c) => { const r = own('Run', c.ids[0], c); if (r.replayBlockedBy) throw new Failure(409, 'invalidState'); return newRun(c, own('Subject', String(r.subjectId), c), { parentRunId: r.id, source: 'replay', name: String(c.body.name ?? `${r.name}, judged again`) }); },
  'POST /api/v1/runs/{id}/pin': (c) => Object.assign(own('Run', c.ids[0], c), { pinned: true }), 'DELETE /api/v1/runs/{id}/pin': (c) => Object.assign(own('Run', c.ids[0], c), { pinned: false }),
  'GET /api/v1/runs/{id}/report': (c) => { const r = own('Run', c.ids[0], c); if (r.overallScore === null) throw new Failure(409, 'invalidState'); return { schemaVersion: '1.0', runId: r.reportRunId, model: r.model, overall: { score: r.overallScore, low: r.overallLow, high: r.overallHigh }, dimensions: store.all('RunDimension').filter((d) => d.runId === r.id).map((d) => ({ id: d.dimension, score: d.score, cases: d.cases })) }; },
  'GET /api/v1/runs/{id}/performance/overview': (c) => { const run = own('Run', c.ids[0], c); return record0('RunPerformance', store.all('PerformanceSample').some((x) => x.runId === run.id) ? measured(String(run.completedUtc), run.state === 'completed') : { measured: false }); },
  'GET /api/v1/runs/{id}/usage': (c) => usageOf(own('Run', c.ids[0], c)),
  'GET /api/v1/trials/{id}/timeline': timeline,
  'GET /api/v1/payloads/{id}/content': (c) => { const p = own('Payload', c.ids[0], c); if (!canReadContent(c.user)) throw new Failure(403, 'contentForbidden'); const x = store.content.get(p.id)!; return { type: x.type, bytes: x.bytes } satisfies Raw; },
  'GET /api/v1/analytics/leaderboard': (c) => analytics('leaderboard', c), 'GET /api/v1/analytics/models': (c) => analytics('models', c), 'GET /api/v1/analytics/test-quality': testQuality, 'GET /api/v1/analytics/scores': (c) => analytics('scores', c), 'GET /api/v1/analytics/latency': (c) => analytics('latency', c), 'GET /api/v1/analytics/usage': (c) => analytics('usage', c), 'GET /api/v1/analytics/errors': (c) => analytics('errors', c),
  'POST /api/v1/imports': (c) => { if (!('runId' in c.body) && !('schemaVersion' in c.body)) throw new Failure(400, 'reportInvalid'); return job(c, { tenantId: writeTenant(c), kind: 'import', fileName: c.query.get('name') }); },
  // Takes a moment, as on the real server.
  'POST /api/v1/exports': (c) => {
    const chosen = (c.body.runIds as string[]).map((id) => own('Run', id, c)), bare = chosen.find((r) => !r.hasReport);
    if (new Set(chosen.map((r) => r.tenantId)).size > 1) throw new Failure(400, 'validationFailed', 'The runs belong to several tenants.', ['runIds'], 'severalTenants');
    if (bare) throw new Failure(400, 'validationFailed', 'A run has no report.', ['runIds'], 'noReport', { name: String(bare.name) });
    const ids = c.body.runIds as string[], markdown = c.body.format === 'markdown';
    const name = ids.length > 1 ? 'waffle-reports.zip' : `${String(own('Run', ids[0], c).name).replace(/[^\w ,-]/g, '-')}.${markdown ? 'md' : 'json'}`;
    const j = job(c, { kind: 'export', state: 'running', progressDone: 0, progressTotal: ids.length, completedUtc: null, runId: ids.length === 1 ? ids[0] : null });
    setTimeout(() => { Object.assign(j, { state: 'completed', progressDone: ids.length, completedUtc: nowIso(), fileName: name }); emit('job.updated', c.tenant, null, shape('Job', j, false)); }, 700);
    return j;
  },
  'GET /api/v1/exports/{id}/content': (c) => { const markdown = String(own('Job', c.ids[0], c).fileName).endsWith('.md'); return { type: markdown ? 'text/markdown' : 'application/json', bytes: Buffer.from(markdown ? '# Waffle report\n' : '{"schemaVersion":"1.0"}') } satisfies Raw; },
  'GET /api/v1/comparisons/{id}/content': (c) => {
    const x = own('Comparison', c.ids[0], c), format = c.query.get('format') ?? 'json';
    if (format !== 'json' && format !== 'markdown') throw new Failure(400, 'validationFailed', 'Unknown format.', ['format']);
    return { type: format === 'json' ? 'application/json' : 'text/markdown', bytes: Buffer.from(format === 'json' ? JSON.stringify(x.report) : `# Comparison: ${String(x.name)}\n`) } satisfies Raw;
  },
  'POST /api/v1/jobs/{id}/cancel': (c) => Object.assign(own('Job', c.ids[0], c), { state: 'cancelled', cancelRequested: true }), 'POST /api/v1/jobs/{id}/retry': (c) => Object.assign(own('Job', c.ids[0], c), { state: 'queued', errorCode: null, errorMessage: null }),
  'POST /api/v1/runner-enrollments': (c) => ({ enrollment: shape('RunnerEnrollment', store.add('RunnerEnrollment', { tenantId: writeTenant(c), name: c.body.name, expiresUtc: new Date(Date.now() + 900000).toISOString() }), false), token: `wre_${randomUUID().replaceAll('-', '')}` }),
  'DELETE /api/v1/runners/{id}': (c) => { const r = own('Runner', c.ids[0], c); if (r.state !== 'revoked') throw new Failure(409, 'invalidState'); drop('Runner', r.id); return undefined; },
  'POST /api/v1/runners/{id}/revoke': (c) => Object.assign(own('Runner', c.ids[0], c), { state: 'revoked', revokedUtc: nowIso() }),
  'GET /api/v1/request-history/summary': (c) => {
    const allowed = contract.records.RequestHistorySummaryQuery!.fields.map((f) => f.name);
    const bad = [...c.query.keys()].filter((k) => !allowed.includes(k) && k !== 'tenantId');
    if (bad.length > 0) throw new Failure(400, 'validationFailed', 'Unknown parameter.', bad, 'unknown');
    const from = Date.parse(c.query.get('fromUtc') ?? new Date(Date.now() - DAY).toISOString()), to = Date.parse(c.query.get('toUtc') ?? nowIso()), step = Number(c.query.get('bucketMinutes') ?? 60) * 60000;
    const rows = store.all('RequestHistoryEntry').filter((r) => { const t = Date.parse(String(r.createdUtc)); return t >= from && t < to && (!c.query.get('method') || r.method === c.query.get('method')) && (!c.query.get('statusCode') || String(r.statusCode) === c.query.get('statusCode')); });
    const mean = (l: Row[]) => (l.length === 0 ? 0 : l.reduce((a, r) => a + Number(r.durationMs), 0) / l.length);
    const good = (l: Row[]) => l.filter((r) => Number(r.statusCode) < 400).length;
    const buckets = Array.from({ length: Math.ceil((to - from) / step) }, (_, i) => { const l = rows.filter((r) => { const t = Date.parse(String(r.createdUtc)); return t >= from + i * step && t < from + (i + 1) * step; }); return { bucketStartUtc: new Date(from + i * step).toISOString(), bucketEndUtc: new Date(from + (i + 1) * step).toISOString(), successCount: good(l), failureCount: l.length - good(l), averageDurationMs: mean(l) }; });
    return { totalCount: rows.length, totalSuccess: good(rows), totalFailure: rows.length - good(rows), averageDurationMs: mean(rows), buckets };
  },
  'DELETE /api/v1/request-history': (c) => { if ([...c.query.keys()].every((k) => ['maxResults', 'skip', 'continuationToken', 'ordering', 'tenantId'].includes(k))) throw new Failure(400, 'validationFailed', 'Send at least one filter.', ['filter'], 'required'); const gone = select(store.all('RequestHistoryEntry'), c); gone.forEach((r) => drop('RequestHistoryEntry', r.id)); return { deletedCount: gone.length }; },
  'DELETE /api/v1/request-history/{id}': (c) => { drop('RequestHistoryEntry', own('RequestHistoryEntry', c.ids[0], c).id); return undefined; },
};
/** The English sentence of a problem. The dashboard has texts of its own for each code. */
const testProblem = (p: TestProblem): Record<string, unknown> => ({ field: p.field, code: p.code, message: `${p.code}: ${Object.values(p.parameters ?? {}).join(', ')}`, parameters: p.parameters ?? {} });
function refuse(definition: Record<string, unknown>): void {
  const found = problems(definition, Object.keys(DIMENSIONS));
  if (found.length > 0) throw Object.assign(new Failure(400, 'validationFailed', 'The test has problems.'), { fields: found.map(testProblem) });
}
function definitionOf(c: Call): Record<string, unknown> {
  if (c.body.definition === null || typeof c.body.definition !== 'object') throw new Failure(400, 'validationFailed', 'A definition is required.', ['definition'], 'required');
  return c.body.definition as Record<string, unknown>;
}
function template(c: Call): Row {
  const row = store.all('TemplateInfo').find((r) => r.id === c.ids[0] && (r.builtIn === true || ((c.body.suiteIds ?? []) as string[]).includes(String(r.suiteId))));
  if (!row) throw new Failure(404, 'notFound');
  return row;
}
function storedTest(c: Call) { const found = tests.find(own('Suite', c.ids[0], c).id, c.ids[1]!); if (!found) throw new Failure(404, 'notFound'); return found; }
/** A test without its cases, which are kept apart. */
const bare = (d: Record<string, unknown>): Record<string, unknown> => ({ ...d, cases: null, without: null, enabled: null, casesOnly: null });
const changedNow = (): Record<string, unknown>[] => cases.changed();
function versionOf(c: Call): 'original' | 'changed' {
  if (c.body.factoryTests === 'changed' || c.body.factoryTests === 'original') return c.body.factoryTests;
  return cases.changed().length > 0 ? 'changed' : 'original';
}
/** The version of the tests that a run used, as the filter of the results names it. */
const testsOf = (r: Row): string => (r.factoryTests === 'changed' && (r.changedTests as unknown[]).length > 0 ? `sha256:${Buffer.from(JSON.stringify(r.changedTests)).toString('hex').slice(0, 24)}` : 'original');
function refuseCase(x: Stored, d: Record<string, unknown>, at: string): void {
  const found = problems(asTest(x.definition, d), Object.keys(DIMENSIONS)).filter((p) => p.code !== 'testPlaceholderUnknown');
  if (found.length > 0) throw Object.assign(new Failure(400, 'validationFailed', 'The case has problems.'), { fields: found.map((p) => testProblem({ ...p, field: p.field.replace(/^definition/, at) })) });
}
/** Runs a change of cases and tells the other pages about it. */
function casesChanged<T>(c: Call, how: () => T): T {
  try { return suiteChanged(own('Suite', c.ids[0], c), how()) as T; } catch (e) {
    if (e instanceof CaseIssue) throw new Failure(e.status, e.status === 409 ? 'conflict' : 'validationFailed', e.message, [e.field], e.reason);
    throw e;
  }
}
function bulkTests(c: Call): unknown {
  const action = String(c.body.action), list = (c.body.tests ?? []) as { suiteId: string; id: string; testHash: string | null; undo: Record<string, unknown> | null }[];
  if (list.length === 0 || list.length > 200) throw new Failure(400, 'validationFailed', 'One to 200 tests.', ['tests'], 'outOfRange');
  if (action === 'putBack') return { results: list.map((x) => cases.putBack(own('Suite', x.suiteId, c).id, x.id, x.undo ?? {})) };
  const found = list.map((x, i) => {
    const suite = own('Suite', x.suiteId, c), test = tests.find(suite.id, x.id);
    if (!test) throw new Failure(404, 'notFound');
    if (suite.builtIn && (action === 'delete' || action === 'move')) throw new Failure(409, 'builtIn');
    if (!suite.builtIn && action === 'restore') throw new Failure(400, 'validationFailed', 'Only for tests of Waffle.', [`tests[${i}].id`]);
    if (action !== 'copy' && x.testHash !== cases.hashOf(test)) throw new Failure(409, 'conflict', 'The test changed.', [`tests[${i}].testHash`], 'changed');
    return test;
  });
  const target = action === 'copy' || action === 'move' ? own('Suite', String(c.body.targetSuiteId), c) : null;
  if (target?.builtIn) throw new Failure(409, 'builtIn');
  const act = (x: Stored): unknown => {
    if (action === 'enable' || action === 'disable') return cases.turn(x, action === 'enable', c.user);
    if (action === 'restore') return cases.restore(x);
    if (action === 'delete') return cases.remove(x);
    return cases.copy(x, target!.id, String(c.body.cases ?? 'all'), Number(c.body.count ?? 1), Number(c.body.seed ?? 1), c.user, action === 'move');
  };
  return { results: found.map(act) };
}
function suiteChanged(suite: Row, result: unknown): unknown { emit('suite.updated', String(suite.tenantId), null, { id: suite.id, action: 'updated' }); return result; }
function newPack(c: Call, name: string, description: string | null, from: string | null): Row {
  const tenantId = writeTenant(c), at = nowIso(), taken = (x: string) => store.all('Pack').some((r) => r.tenantId === tenantId && String(r.name).toLowerCase() === x.toLowerCase());
  if (taken(name)) throw new Failure(409, 'conflict', 'Taken.', ['name'], 'duplicate');
  const row = store.add('Pack', { tenantId, name, description, valid: true, createdUtc: at, updatedUtc: at });
  packs.fill(row.id, from);
  emit('pack.updated', tenantId, null, { id: row.id, action: 'created' });
  return row;
}
function packOf(c: Call, hashed = true): Row {
  const row = own('Pack', c.ids[0], c);
  if (row.builtIn) throw new Failure(409, 'builtIn');
  if ((hashed || c.body.packHash) && c.body.packHash !== row.hash) throw new Failure(409, 'conflict', 'The pack changed.', ['packHash'], 'changed');
  return row;
}
function taskOf(c: Call): unknown { const found = packs.task(own('Pack', c.ids[0], c).id, c.ids[1]!, testProblem); if (!found) throw new Failure(404, 'notFound'); return found; }
function refusePack(found: PackIssue[]): void { if (found.length > 0) throw Object.assign(new Failure(400, 'validationFailed', 'The pack has problems.'), { fields: found.map(testProblem) }); }
function packChanged(pack: Row, result: unknown): unknown { pack.updatedUtc = nowIso(); emit('pack.updated', String(pack.tenantId), null, { id: pack.id, action: 'updated' }); return result; }
function record0(kind: string, v: Record<string, unknown>): Record<string, unknown> { const { id: _id, ...x } = record(kind, v); return x; }
function drop(kind: string, id: string): void { store.tables.set(kind, store.all(kind).filter((r) => r.id !== id)); }

/** Lists, single records and simple changes follow the same rules everywhere. */
function general(c: Call): unknown {
  const { method, path } = c.route;
  const kind = TABLES[path];
  if (method === 'GET' && kind) {
    let rows = store.all(kind);
    const parent = /^\/api\/v1\/(runs|suites|packs|runners)\/\{id\}\//.exec(path);
    if (parent) { const owner = own({ runs: 'Run', suites: 'Suite', packs: 'Pack', runners: 'Runner' }[parent[1] as 'runs'], c.ids[0], c); const key = { runs: 'runId', suites: 'suiteId', packs: 'packId', runners: 'runnerId' }[parent[1] as 'runs']; rows = rows.filter((r) => r[key] === owner.id); }
    const result = page(select(rows, c), c);
    return { ...result, objects: (result.objects as Row[]).map((r) => withhold(shape(kind, r, true), c)) };
  }
  if (method === 'GET' && c.route.response && contract.records[c.route.response]) return withhold(shape(c.route.response, own(c.route.response, c.ids.at(-1), c), false), c);
  const named = NAMED[path.split('/')[3]!];
  if (!named) throw new Failure(501, 'internalError', `The mock does not play ${method} ${path}.`);
  let result: unknown;
  let id: string;
  if (method === 'POST') { result = create(named, c); id = String((result as Row).id ?? ''); }
  else {
    const row = own(named, c.ids[0], c);
    id = row.id;
    if (row.builtIn) throw new Failure(409, 'builtIn');
    if (method === 'DELETE') {
      if (row.protected) throw new Failure(409, 'protected');
      if (named === 'Subject' && store.all('Judge').some((j) => j.subjectId === row.id)) throw new Failure(409, 'inUse');
      if (named === 'Suite') tests.removeSuite(row.id);
      drop(named, row.id);
    } else {
      if (row.protected && c.body.active === false) throw new Failure(409, 'protected');
      if (c.body.name !== undefined && store.all(named).some((r) => r.id !== row.id && r.tenantId === row.tenantId && r.name === c.body.name)) throw new Failure(409, 'conflict', 'Taken.', ['name'], 'duplicate');
      Object.assign(row, values(named, c.body), { id: row.id, updatedUtc: nowIso() });
      if (named === 'Subject') checkHeaders(row);
      for (const [k, v] of Object.entries(c.body)) if (v === null && k in row && k !== 'id') row[k] = null;
      result = row;
    }
  }
  if (EVENTED.has(named)) emit(`${named.toLowerCase()}.updated`, c.tenant, null, { id, action: method === 'POST' ? 'created' : method === 'PUT' ? 'updated' : 'deleted' });
  return result;
}

interface Match { route: Route; ids: string[] }
const compiled = contract.routes.map((route) => ({ route, test: new RegExp(`^${route.path.replace(/\{\w+\}/g, '([^/]+)')}$`), fixed: route.path.split('/').filter((p) => !p.startsWith('{')).length })).sort((a, b) => b.fixed - a.fixed);
function match(method: string, path: string): Match | null {
  for (const { route, test } of compiled) { const m = route.method === method ? test.exec(path) : null; if (m) return { route, ids: m.slice(1).map(decodeURIComponent) }; }
  return null;
}

function identify(headers: http.IncomingHttpHeaders | string): Row | null {
  const token = typeof headers === 'string' ? headers : (/^Bearer (.+)$/.exec(headers.authorization ?? '')?.[1] ?? String(headers['x-token'] ?? ''));
  const session = sessions.get(token);
  return session ? store.find('User', session.userId) ?? null : null;
}

function login(body: Record<string, unknown>): unknown {
  const user = store.all('User').find((u) => u.email === body.email && u.active && store.passwords.get(u.id) === body.password);
  if (!user) throw new Failure(401, 'invalidCredentials');
  const token = randomUUID().replaceAll('-', '');
  const expiresUtc = new Date(Date.now() + 8 * 3600000).toISOString();
  sessions.set(token, { userId: user.id, expiresUtc });
  return { token, expiresUtc, user: shape('User', user, false), tenant: shape('Tenant', store.find('Tenant', user.tenantId)!, false) };
}

const TOOLS = [
  { name: 'waffle_list_runs', description: 'List evaluations, newest first.', inputSchema: { type: 'object', properties: { maxResults: { type: 'integer', minimum: 1, maximum: 1000 } } } },
  { name: 'waffle_get_run', description: 'Read one evaluation.', inputSchema: { type: 'object', required: ['id'], properties: { id: { type: 'string', example: 'run_1008' } } } },
];
function mcp(body: Record<string, unknown>): unknown {
  const params = (body.params ?? {}) as Record<string, unknown>;
  const reply = (result: unknown) => ({ jsonrpc: '2.0', id: body.id, result });
  if (body.method === 'initialize') return reply({ protocolVersion: '2025-06-18', capabilities: { tools: {} }, serverInfo: { name: 'waffle', version: '0.2.0' } });
  if (body.method === 'tools/list') return reply({ tools: TOOLS });
  if (body.method === 'tools/call') {
    const args = (params.arguments ?? {}) as Record<string, unknown>;
    const found = params.name === 'waffle_get_run' ? store.find('Run', args.id) : store.all('Run').slice(0, Number(args.maxResults ?? 5));
    return reply(found ? { content: [{ type: 'text', text: JSON.stringify(found, null, 2) }] } : { isError: true, content: [{ type: 'text', text: 'There is no such run.' }] });
  }
  return body.id === undefined ? null : { jsonrpc: '2.0', id: body.id, error: { code: -32601, message: 'Unknown method' } };
}

const server = http.createServer((req, res) => {
  const chunks: Buffer[] = [];
  let size = 0;
  req.on('data', (d: Buffer) => { size += d.length; if (size <= requestLimit) chunks.push(d); });
  req.on('end', () => { try { answer(req, res, Buffer.concat(chunks)); } catch (e) { fail(res, e); } });
});

function send(res: http.ServerResponse, status: number, body: unknown, headers: Record<string, string> = {}): void {
  res.writeHead(status, { 'content-type': 'application/json; charset=utf-8', 'x-request-id': randomUUID(), 'x-mock': 'waffle-mock-api', ...headers });
  res.end(body === undefined ? undefined : JSON.stringify(body));
}
function fail(res: http.ServerResponse, e: unknown): void {
  const f = e instanceof Failure ? e : new Failure(500, 'internalError', e instanceof Error ? e.message : '');
  if (!(e instanceof Failure)) console.error(e);
  send(res, f.status, { code: f.code, message: f.message, parameters: f.parameters, fields: f.fields, requestId: randomUUID(), traceId: null });
}

function answer(req: http.IncomingMessage, res: http.ServerResponse, bytes: Buffer): void {
  if (Date.now() < downUntil) { req.socket.destroy(); return; }
  const url = new URL(req.url ?? '/', 'http://mock');
  const method = req.method ?? 'GET';
  let body: Record<string, unknown> = {};
  if (bytes.length > 0 && (req.headers['content-type'] ?? '').includes('json')) { try { body = JSON.parse(bytes.toString('utf8')) as Record<string, unknown>; } catch { throw new Failure(400, 'invalidJson'); } }
  if (url.pathname === '/openapi.json') { send(res, 200, openApi()); return; }
  if (url.pathname === '/health' || url.pathname === '/ready') { send(res, 200, health()); return; }
  if (url.pathname === '/mcp') {
    if (!identify(req.headers)) throw new Failure(401, 'notAuthenticated');
    const reply = mcp(body);
    if (reply === null) { res.writeHead(202); res.end(); return; }
    // The first call answers as JSON, the others as an event stream, because servers may use either.
    if (body.method === 'initialize') { send(res, 200, reply, { 'mcp-session-id': 'mock-session' }); return; }
    res.writeHead(200, { 'content-type': 'text/event-stream' }); res.end(`event: message\ndata: ${JSON.stringify(reply)}\n\n`); return;
  }
  const found = match(method, url.pathname);
  if (!found) throw new Failure(404, 'routeNotFound');
  const { route, ids } = found;
  if (route.path === '/api/v1/auth/options') { send(res, 200, { defaultSignIn: store.passwords.get('usr_admin') === 'password' }); return; }
  if (route.path === '/api/v1/auth/login') { send(res, 200, login(body)); return; }
  const user = identify(req.headers);
  if (!user) throw new Failure(401, 'notAuthenticated');
  if ((RANK[String(user.role)] ?? 0) < (RANK[route.role] ?? 0)) throw new Failure(403, 'accessDenied');
  if (route.path === '/api/v1/auth/logout') { sessions.delete(/^Bearer (.+)$/.exec(req.headers.authorization ?? '')?.[1] ?? ''); send(res, 204, undefined); return; }
  if (route.request && contract.records[route.request]) { const bad = requestProblems(route.request, body); if (bad.length > 0) throw new Failure(400, 'validationFailed', `Unknown field ${bad.join(', ')}.`, bad, 'unknown'); }
  const call: Call = { route, ids, query: url.searchParams, body, user, tenant: url.searchParams.get('tenantId') || String(user.tenantId) };
  const reply = (result: unknown): void => {
    if (result !== null && typeof result === 'object' && 'bytes' in result && 'type' in result && Buffer.isBuffer((result as unknown as Raw).bytes)) { const raw = result as unknown as Raw; res.writeHead(200, { 'content-type': raw.type }); res.end(raw.bytes); return; }
    const kind = route.response ?? '';
    send(res, route.status, route.status === 204 ? undefined : result && contract.records[kind] && 'id' in (result as object) ? shape(kind, result as Row, false) : result);
  };
  const made = (HANDLERS[`${method} ${route.path}`] ?? general)(call);
  if (made instanceof Promise) made.then(reply).catch((e: unknown) => fail(res, e)); else reply(made);
}

const events = new WebSocketServer({ noServer: true });
server.on('upgrade', (req, socket, head) => { if (!req.url?.startsWith('/api/v1/events')) { socket.destroy(); return; } events.handleUpgrade(req, socket, head, (ws) => greet(ws)); });
function greet(ws: WebSocket): void {
  const late = setTimeout(() => ws.close(4408), 10000);
  ws.on('message', (data: Buffer) => {
    const m = JSON.parse(data.toString()) as Record<string, unknown>;
    if (m.type === 'authenticate') {
      const user = identify(String(m.token));
      if (!user) { ws.send(JSON.stringify({ type: 'error', code: 'notAuthenticated', message: '' })); ws.close(4401); return; }
      clearTimeout(late);
      sockets.set(ws, user.role === 'systemAdministrator' ? '' : String(user.tenantId));
      ws.send(JSON.stringify({ type: 'welcome', instanceId, sequence, heartbeatSeconds: 15, tenantId: user.tenantId, role: user.role }));
    } else if (m.type === 'subscribe') ws.send(JSON.stringify({ type: m.instanceId && m.instanceId !== instanceId ? 'resync' : 'subscribed', sequence }));
    else if (m.type === 'ping') ws.send('{"type":"pong"}');
  });
  ws.on('close', () => { clearTimeout(late); sockets.delete(ws); });
}
setInterval(() => { for (const ws of sockets.keys()) ws.send(JSON.stringify({ type: 'heartbeat', sequence })); }, 15000).unref();
/** Stores one more trial with the scores so far, as the server does, for a run that has rows. */
function advance(run: Row): void {
  const mine = (kind: string) => store.all(kind).filter((x) => x.runId === run.id), cases = mine('RunCase');
  const at = cases.findIndex((c) => Number(c.completedTrials) < Number(c.trialCount) && c.status !== 'notApplicable'), row = cases[at];
  if (!row) return;
  const ended = Number(row.completedTrials) + 1;
  Object.assign(row, { completedTrials: ended, status: ended >= Number(row.trialCount) ? 'graded' : 'running', score: ended === 2 ? 0.75 : 1, durationMs: Number(row.durationMs) + 1400, inputTokens: Number(row.inputTokens) + 420, outputTokens: Number(row.outputTokens) + 130 });
  const mean = (values: number[]) => (values.length === 0 ? null : values.reduce((a, b) => a + b, 0) / values.length);
  const update = (target: Row | undefined, of: Row[], score: number | null) => { if (target) Object.assign(target, { score, cases: of.filter((c) => c.score !== null).length, trials: of.reduce((n, c) => n + Number(c.completedTrials), 0), completedCases: of.filter((c) => Number(c.completedTrials) >= Number(c.trialCount)).length }); };
  const scores = (rows: Row[]) => mean(rows.flatMap((x) => (x.score === null ? [] : [Number(x.score)])));
  const part = cases.filter((c) => c.subDimension === row.subDimension), whole = cases.filter((c) => c.dimension === row.dimension);
  update(mine('RunSubDimension').find((x) => x.subDimension === row.subDimension), part, scores(part));
  update(mine('RunDimension').find((x) => x.dimension === row.dimension), whole, scores(mine('RunSubDimension').filter((x) => x.dimension === row.dimension)));
  emit('run.results', String(run.tenantId), run.id, { id: run.id, kinds: ['trials', 'cases', 'dimensions', 'subdimensions'] });
}
// Active runs move a little every second, so the live view has something to show.
setInterval(() => {
  for (const run of store.all('Run').filter((r) => r.state === 'running')) {
    const tasks = Number(run.trialCount) === 0 && Number(run.packTrials) > 0;
    const done = tasks ? 0 : Math.min(Number(run.trialCount) - 2, Number(run.completedTrials) + 1);
    if (!tasks && done > Number(run.completedTrials)) advance(run);
    if (tasks) run.completedPackTrials = Math.min(Number(run.packTrials) - 1, Number(run.completedPackTrials) + 1);
    Object.assign(run, { completedTrials: done, inputTokens: Number(run.inputTokens) + 420, outputTokens: Number(run.outputTokens) + 130, totalTokens: Number(run.totalTokens) + 550, totalTokensWithoutJudge: Number(run.totalTokensWithoutJudge) + 550, totalRequests: Number(run.totalRequests) + 1, totalRequestsWithoutJudge: Number(run.totalRequestsWithoutJudge) + 1, requests: Number(run.requests) + 1 });
    run.progress = record('RunProgress', { ...Object.fromEntries(contract.records.RunProgress!.fields.filter((f) => f.name in run).map((f) => [f.name, run[f.name]])), phase: tasks ? 'packs' : 'running', totalTrials: run.trialCount, activeTrials: 2, errors: run.errorCount, elapsedMs: Date.now() - Date.parse(String(run.startedUtc)), message: null });
    emit('run.progress', String(run.tenantId), run.id, run.progress as Record<string, unknown>);
  }
}, 1000).unref();

const port = Number(process.env.WAFFLE_MOCK_PORT ?? 18840);
server.listen(port, '127.0.0.1', () => console.log(`waffle-mock-api on http://127.0.0.1:${port}`));
