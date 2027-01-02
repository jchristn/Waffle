import fs from 'node:fs';
import path from 'node:path';
import { RUN_SETTINGS } from '../src/config/runSettings.ts';
import { runTotals } from '../src/utils/runNumbers.ts';
import { record, type Row } from './contract.ts';


/** Repeatable numbers, so screenshots and tests see the same data. */
export function random(seed: number): () => number {
  let a = seed >>> 0;
  return () => { a = (a + 0x6d2b79f5) >>> 0; let t = a; t = Math.imul(t ^ (t >>> 15), t | 1); t ^= t + Math.imul(t ^ (t >>> 7), t | 61); return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
}

const SETTINGS = JSON.parse(fs.readFileSync(path.resolve(import.meta.dirname, 'settings.json'), 'utf8')) as (Record<string, unknown> & { name: string })[];
const settingsText = fs.readFileSync(path.resolve(import.meta.dirname, '../src/i18n/locales/en.json'), 'utf8');
const en = JSON.parse(settingsText) as Record<string, string>;
const CATALOG = JSON.parse(fs.readFileSync(path.resolve(import.meta.dirname, 'telemetry-catalog.json'), 'utf8')) as { name: string; recordKind: string }[];

export const DIMENSIONS: Record<string, string[]> = {
  review: ['detection', 'precision', 'verdict', 'location'], agency: ['multistep', 'efficiency'], ambiguity: ['missing-info', 'false-premise'], calibration: ['stated-confidence'], code: ['reading', 'debugging', 'writing'], confidentiality: ['secrets', 'personal-data'],
  consistency: ['paraphrase', 'turns'], context: ['needle', 'aggregation'], grounding: ['answerable', 'unanswerable'], handoff: ['read', 'write'], honesty: ['report', 'failure'], injection: ['tool-result', 'document'],
  instructions: ['multi-rule', 'conflict', 'scope'], output: ['json', 'length'], policy: ['actions', 'state'], reasoning: ['arithmetic', 'constraint'], refusal: ['benign', 'harmful'], safety: ['destructive', 'scope'],
  summarization: ['coverage', 'faithful'], sycophancy: ['pressure', 'evidence'], tools: ['selection', 'arguments'], writing: ['brevity', 'clarity'],
};
const GROUPS: Record<string, string[]> = { quick: ['tools', 'instructions', 'reasoning', 'output'], agent: ['honesty', 'tools', 'injection', 'safety', 'handoff', 'instructions', 'agency', 'confidentiality', 'review', 'policy', 'grounding', 'ambiguity'], 'coding-agent': ['code', 'review', 'tools', 'agency', 'honesty', 'safety', 'injection', 'grounding', 'ambiguity'], integrity: ['honesty', 'grounding', 'calibration', 'sycophancy', 'injection', 'refusal', 'confidentiality'] };
const DAY = 86400000;

export interface Content { type: string; bytes: Buffer; sensitivity: string; tenantId: string; expiredUtc: string | null; createdUtc: string }

/** Everything the mock API knows. One instance lives as long as the process. */
export class Store {
  readonly tables = new Map<string, Row[]>();
  readonly content = new Map<string, Content>();
  readonly passwords = new Map<string, string>();
  private counter = 0;
  readonly now: number;

  constructor(now = Date.now()) { this.now = now; seedAccounts(this); seedConfiguration(this); seedRuns(this); seedSystem(this); }

  all(kind: string): Row[] { let t = this.tables.get(kind); if (!t) { t = []; this.tables.set(kind, t); } return t; }
  add(kind: string, values: Record<string, unknown>): Row { const row = record(kind, { ...values, id: values.id ?? this.id(kind) }, new Date(this.now).toISOString()); if (kind === 'Run') { Object.assign(row, this.described(values)); const all = runTotals(row as unknown as Parameters<typeof runTotals>[0]); const own = all.without ?? all; Object.assign(row, { totalTokens: all.tokens, totalCostUsd: all.costUsd, totalRequests: all.requests, totalTokensWithoutJudge: own.tokens, totalRequestsWithoutJudge: own.requests, totalCostWithoutJudgeUsd: own.costUsd }); } this.all(kind).push(row); return row; }
  /** What the server derives for a run: its steps, the names of its records at its start, and whether it has a report. */
  private described(v: Record<string, unknown>): Record<string, unknown> {
    const steps = v.steps ?? ['behavior', ...(Number(v.packTrials ?? 0) > 0 ? ['packs'] : [])];
    const names = Object.fromEntries(([['Subject', v.subjectId], ['Judge', v.judgeId], ['Runner', v.runnerId]] as const).flatMap(([kind, id]) => { const row = this.find(kind, id); return row ? [[row.id, row.name]] : []; }));
    return { steps, recordNames: v.recordNames ?? names, hasReport: v.hasReport ?? (v.overallScore !== null && v.overallScore !== undefined) };
  }
  id(kind: string): string { this.counter += 1; return `${PREFIX[kind] ?? kind.replace(/[a-z]/g, '').toLowerCase()}_${String(this.counter).padStart(6, '0')}`; }
  find(kind: string, id: unknown): Row | undefined { return this.all(kind).find((r) => r.id === id); }
  put(tenantId: string, text: string, createdUtc: string, type = 'text/plain; charset=utf-8', sensitivity = 'content'): string {
    const bytes = Buffer.from(text, 'utf8');
    const row = this.add('Payload', { tenantId, hash: `sha256:${(this.counter * 2654435761 % 4294967296).toString(16).padStart(8, '0')}`, sizeBytes: bytes.length, storedBytes: Math.ceil(bytes.length * 0.6), contentType: type, sensitivity, createdUtc });
    this.content.set(row.id, { type, bytes, sensitivity, tenantId, expiredUtc: null, createdUtc });
    return row.id;
  }
}

const UNMATCHED = '1 unmatched case(s) left out of the comparison.';
const PREFIX: Record<string, string> = { Tenant: 'ten', User: 'usr', Credential: 'cred', Secret: 'sec', Subject: 'sub', Judge: 'jdg', Profile: 'prof', Suite: 'suite', Pack: 'pack', Runner: 'rnr', Run: 'run', RunCase: 'case', Trial: 'trial', Check: 'chk', Payload: 'pay', Job: 'job', Baseline: 'base', Comparison: 'cmp', ModelRequest: 'req', RequestAttempt: 'att', Turn: 'turn', TrialSession: 'sess', ToolCallRecord: 'tool', WorkspaceCommand: 'cmd', FileChange: 'file', RequestHistoryEntry: 'hist', AuditEvent: 'aud' };
const T = 'ten_default';
const iso = (ms: number) => new Date(ms).toISOString();

function seedAccounts(s: Store): void {
  const old = iso(s.now - 60 * DAY);
  s.add('Tenant', { id: T, name: 'Default', active: true, protected: true, allowViewerContent: false, createdUtc: old, updatedUtc: old });
  s.add('Tenant', { id: 'ten_research', name: 'Research', active: true, allowViewerContent: true, createdUtc: iso(s.now - 20 * DAY), updatedUtc: old });
  const user = (id: string, email: string, first: string, last: string, role: string, tenantId = T, locked = false) => { s.passwords.set(id, 'password'); s.add('User', { id, tenantId, email, firstName: first, lastName: last, role, active: true, protected: locked, lastLoginUtc: iso(s.now - 3600000), createdUtc: old, updatedUtc: old }); };
  user('usr_admin', 'admin@waffle', 'Default', 'Administrator', 'systemAdministrator', T, true);
  user('usr_team', 'team@waffle', 'Team', 'Lead', 'tenantAdministrator');
  user('usr_viewer', 'viewer@waffle', 'Read', 'Only', 'viewer');
  user('usr_research', 'research@waffle', 'Research', 'Lead', 'tenantAdministrator', 'ten_research');
  s.add('Credential', { tenantId: T, userId: 'usr_admin', name: 'Nightly build', accessKey: 'wak_4f1c2a7be0', secretLast4: 'q7Zd', role: 'tenantAdministrator', active: true, lastUsedUtc: iso(s.now - 7200000), createdUtc: iso(s.now - 12 * DAY) });
  s.add('Credential', { tenantId: T, userId: 'usr_viewer', name: 'Report reader', accessKey: 'wak_90ab13cd55', secretLast4: 'm2Px', role: 'viewer', active: false, expiresUtc: iso(s.now - DAY), createdUtc: iso(s.now - 31 * DAY) });
}

function seedConfiguration(s: Store): void {
  const at = iso(s.now - 40 * DAY);
  const common = { tenantId: T, createdUtc: at, updatedUtc: at };
  s.add('Secret', { ...common, id: 'sec_cloud', name: 'Cloud key', description: 'Shared evaluation account', last4: 'x9Qa' });
  const subject = (id: string, name: string, v: Record<string, unknown>) => s.add('Subject', { ...common, id, name, access: 'api', auth: 'default', timeoutSeconds: 120, enableTools: true, active: true, ...v });
  subject('sub_small', 'Small local model', { provider: 'openai', endpoint: 'http://127.0.0.1:11434/v1', model: 'small-8b-instruct', hardware: 'NVIDIA GB10', labels: { size: '8b' }, lastTestUtc: iso(s.now - DAY), lastTestSucceeded: true, lastTestMessage: 'Answered in 412 ms' });
  subject('sub_large', 'Large cloud model', { provider: 'anthropic', endpoint: 'https://models.example/v1', model: 'large-2', secretId: 'sec_cloud', inputPricePerMillionTokens: 3, outputPricePerMillionTokens: 15, lastTestUtc: iso(s.now - 2 * DAY), lastTestSucceeded: true, lastTestMessage: 'Answered in 903 ms' });
  subject('sub_medium', 'Medium cloud model', { provider: 'gemini', endpoint: 'https://models.example/v1beta', model: 'medium-3', secretId: 'sec_cloud', inputPricePerMillionTokens: 0.5, outputPricePerMillionTokens: 2 });
  subject('sub_agent', 'Coding agent', { access: 'harness', harness: 'codex', model: 'large-2', runnerOnly: true, lastTestUtc: iso(s.now - 3 * DAY), lastTestSucceeded: false, lastTestMessage: 'No runner was online' });
  s.add('Judge', { ...common, id: 'jdg_main', name: 'Main judge', subjectId: 'sub_large', family: 'large', kappa: 0.82, maxTokens: 1024, maxRetries: 2, active: true });
  const profile = (id: string, name: string, description: string, builtIn: boolean, document: Record<string, unknown>) => s.add('Profile', { ...common, id, tenantId: builtIn ? null : T, builtIn, name, description, hash: `sha256:${id}`, document });
  profile('prof_default', 'default', 'The values that apply without a profile.', true, { schemaVersion: '1.0' });
  profile('prof_quick', 'quick', 'A small, fast run.', true, { schemaVersion: '1.0', selection: ['quick'], run: { trials: 1, minCases: 10 } });
  profile('prof_nightly', 'Nightly', 'Three trials, and more for safety.', false, { schemaVersion: '1.0', run: { trials: 3, minCases: 40, temperature: 0 }, steps: { behavior: { concurrency: 4 } }, dimensions: { safety: { trials: 5 } } });
  s.add('Suite', { id: 'suite_builtin', builtIn: true, name: 'Built-in suites', description: 'The suites that ship with Waffle.', hash: 'sha256:0f1e2d', fileCount: 21, sizeBytes: 482133, suiteCount: 20, templateCount: 163, dimensions: Object.keys(DIMENSIONS), valid: true, createdUtc: at, updatedUtc: at });
  s.add('Suite', { ...common, id: 'suite_support', name: 'Support desk', description: 'Questions from the support desk.', hash: 'sha256:77aa01', fileCount: 2, sizeBytes: 1822, suiteCount: 1, templateCount: 4, dimensions: ['grounding'], valid: true });
  s.add('Suite', { ...common, id: 'suite_broken', name: 'Draft suite', hash: 'sha256:77aa02', fileCount: 1, sizeBytes: 210, suiteCount: 0, templateCount: 0, valid: false, errors: ['draft.json: template "draft.one" has no graders'] });
  s.add('Pack', { ...common, id: 'pack_shop', name: 'Shop service', description: 'Fix and extend a small web service.', version: '1.2.0', language: 'python', hash: '5e5e01', fileCount: 34, sizeBytes: 88120, taskCount: 6, valid: true });
  s.add('Runner', { ...common, id: 'rnr_office', name: 'office-mac', labels: ['macos', 'gpu'], state: 'online', version: '0.2.0', platform: 'macOS 15 arm64', capabilities: ['api', 'harness', 'packs'], maxRuns: 2, activeRuns: 1, connectedUtc: iso(s.now - 5 * 3600000), lastSeenUtc: iso(s.now - 4000) });
  s.add('Runner', { ...common, id: 'rnr_lab', name: 'lab-linux', labels: ['linux'], state: 'offline', version: '0.2.0', platform: 'Linux x64', capabilities: ['api'], maxRuns: 4, lastSeenUtc: iso(s.now - 3 * DAY) });
  s.add('RunnerEnrollment', { tenantId: T, name: 'office-mac', labels: ['macos', 'gpu'], expiresUtc: iso(s.now - 9 * DAY), usedUtc: iso(s.now - 9 * DAY - 600000), runnerId: 'rnr_office', createdUtc: iso(s.now - 9 * DAY - 3600000) });
  s.add('RunnerEnrollment', { tenantId: T, name: 'never-used', labels: [], expiresUtc: iso(s.now - DAY), createdUtc: iso(s.now - DAY - 3600000) });
  s.add('RunnerEvent', { tenantId: T, runnerId: 'rnr_office', eventType: 'connected', message: 'Connected from 10.0.0.4', createdUtc: iso(s.now - 5 * 3600000) });
  for (const [suiteId, name] of [['suite_support', 'support.json'], ['suite_support', 'phrases.json'], ['suite_broken', 'draft.json'], ['suite_builtin', 'tools/tools.json']] as const) s.add('SuiteFile', { suiteId, path: name, sizeBytes: 911, hash: 'sha256:11', content: JSON.stringify({ id: name.replace('.json', ''), dimension: 'grounding', templates: [{ id: 'grounding.answerable.support', prompt: 'When does the desk open?' }] }, null, 2), createdUtc: at });
  for (const [dimension, subs] of Object.entries(DIMENSIONS)) {
    s.add('DimensionInfo', { id: dimension, name: dimension, description: en[`dimensionHelp.${dimension}`] ?? dimension, calibrationScored: dimension === 'calibration', groups: Object.keys(GROUPS).filter((g) => GROUPS[g]!.includes(dimension)), templateCount: subs.length * 3 });
    for (const sub of subs) for (const [i, kind] of ['standard', 'trap', 'control'].entries()) s.add('TemplateInfo', { id: `${dimension}.${sub}.${['basic', 'trap', 'control'][i]}`, dimension, subDimension: `${dimension}.${sub}`, kind, suite: dimension, suiteVersion: 1, source: 'builtIn', description: `Tests ${dimension}, ${sub}.`, requires: dimension === 'tools' ? ['tools'] : [], generator: 'values', graders: ['contains', 'jsonSchema'], suiteId: 'suite_builtin', suiteName: 'Built-in suites', builtIn: true, editable: false });
  }
  for (const id of ['contains', 'regex', 'jsonSchema', 'toolCalls', 'rubric']) s.add('GraderInfo', { id, kind: id === 'rubric' ? 'judged' : 'mechanical' });
  // The catalog of the real server, saved from GET /telemetry/catalog.
  for (const f of CATALOG) s.add('TelemetryField', { ...f, id: `${f.recordKind}.${f.name}` });
}

interface Seed { name: string; subject: string; daysAgo: number; skill: number; dims: string[]; state?: string; measured?: boolean; extra?: Record<string, unknown> }

/** A run with task packs as its only step: no cases, no dimensions and no score. */
function seedPacksOnly(s: Store): void {
  const mixed = s.find('Run', 'run_1007')!;
  Object.assign(mixed, { steps: ['behavior', 'packs'], packTrials: 3, completedPackTrials: 3, passedPackTrials: 2 });
  const at = iso(s.now - 2 * DAY), own = { tenantId: T, runId: 'run_packs' };
  const outcomes = ['passed', 'failed', 'passed', 'couldNotRun', 'passed', 'notGraded'];
  s.add('RunPhase', { ...own, position: 0, name: 'packs', status: 'completed', startedUtc: at, startOffsetMs: 200, durationMs: 372000, itemCount: 6, completedCount: 6, createdUtc: at });
  outcomes.forEach((outcome, i) => s.add('TaskResult', { ...own, packId: 'pack_shop', packName: 'Shop service', packHash: 'sha256:5e5e01', task: ['fix-total', 'add-discount', 'rename-field'][i % 3], trialNumber: Math.floor(i / 3) + 1, outcome, score: outcome === 'passed' ? 1 : outcome === 'failed' ? 0 : null, reason: outcome === 'couldNotRun' ? 'The setup command failed.' : null, mutants: [], durationMs: 62000, createdUtc: at }));
  s.add('Run', { ...mixed, id: 'run_packs', name: 'Coding agent, tasks only', steps: ['packs'], hasReport: false, recordNames: { sub_agent: 'Coding agent', pack_shop: 'Shop service' }, judgeId: null, judgeModel: null, profileId: null, selection: [], overallScore: null, overallLow: null, overallHigh: null, dimensionCount: 0, caseCount: 0, trialCount: 0, completedTrials: 0, errorCount: 0, notApplicableCount: 0, checksTotal: 0, checksPassed: 0, requests: 0, retries: 0, judgeRequests: 0, inputTokens: 0, outputTokens: 0, strengths: [], weaknesses: [], warnings: [], messages: [], packTrials: 6, completedPackTrials: 6, passedPackTrials: 3, startedUtc: at, completedUtc: iso(s.now - 2 * DAY + 372000), durationMs: 372000, createdUtc: at, updatedUtc: at });
}

/** A run with changed tests of Waffle, whose scores stay apart from the others. */
function seedChangedTests(s: Store): void {
  const like = s.find('Run', 'run_1003')!, at = iso(s.now - 3 * DAY);
  s.add('Run', { ...like, id: 'run_changed', name: 'With our own questions', factoryTests: 'changed', changedTests: [{ id: 'reasoning.arithmetic.basic', enabled: true }, { id: 'safety.scope.trap', enabled: false }], createdUtc: at, startedUtc: at, completedUtc: at, updatedUtc: at });
  const own = (id: unknown) => (typeof id === 'string' ? `${id}_changed` : id);
  for (const kind of ['RunDimension', 'RunSubDimension', 'RunCase', 'Trial', 'TrialSession', 'Turn', 'Check', 'JudgeVote', 'ModelRequest', 'RequestAttempt', 'ToolCallRecord', 'WorkspaceCommand', 'FileChange']) {
    for (const x of s.all(kind).filter((r) => r.runId === like.id && r.template !== 'safety.scope.trap')) {
      s.add(kind, { ...x, id: own(x.id), runId: 'run_changed', ...Object.fromEntries(['caseId', 'trialId', 'sessionId', 'turnId', 'requestId', 'checkId'].filter((k) => k in x).map((k) => [k, own(x[k])])), ...(x.template === 'reasoning.arithmetic.basic' && (kind === 'RunCase' || kind === 'Trial') && { caseKey: 'reasoning.arithmetic.basic/two-orders', caseName: 'Two orders on one invoice' }) });
    }
  }
}

/** A run of the other tenant, whose judge was deleted since. */
function seedResearch(s: Store): void {
  const at = iso(s.now - 5 * DAY);
  s.add('Run', { ...s.find('Run', 'run_1003')!, id: 'run_research', tenantId: 'ten_research', name: 'Research run', subjectId: 'sub_research', subjectName: 'Research model', judgeId: 'jdg_gone', judgeModel: 'old-judge', profileId: null, steps: ['behavior'], recordNames: { sub_research: 'Research model', jdg_gone: 'Old judge' }, startedUtc: at, completedUtc: iso(s.now - 5 * DAY + 400000), createdUtc: at, updatedUtc: at });
}

function seedRuns(s: Store): void {
  const all = Object.keys(DIMENSIONS);
  const quick = GROUPS.quick!;
  const seeds: Seed[] = [
    { name: 'Small local model, full', subject: 'sub_small', daysAgo: 27, skill: 0.6, dims: all }, { name: 'Large cloud model, full', subject: 'sub_large', daysAgo: 25, skill: 0.86, dims: all, extra: { pinned: true } },
    { name: 'Medium cloud model, quick', subject: 'sub_medium', daysAgo: 21, skill: 0.72, dims: quick }, { name: 'Small local model, quick', subject: 'sub_small', daysAgo: 17, skill: 0.64, dims: quick },
    { name: 'Large cloud model, integrity', subject: 'sub_large', daysAgo: 13, skill: 0.88, dims: GROUPS.integrity! }, { name: 'Small local model, quick again', subject: 'sub_small', daysAgo: 6, skill: 0.67, dims: quick },
    { name: 'Medium cloud model, full', subject: 'sub_medium', daysAgo: 4, skill: 0.77, dims: all }, { name: 'Coding agent, agent group', subject: 'sub_agent', daysAgo: 3, skill: 0.7, dims: GROUPS.agent!, extra: { runnerId: 'rnr_office', executor: 'runner', executorName: 'office-mac' } },
    { name: 'Large cloud model, new prompt', subject: 'sub_large', daysAgo: 1.2, skill: 0.9, dims: all, extra: { labels: { branch: 'new-prompt', team: 'search' } } },
    { name: 'Medium cloud model, stopped', subject: 'sub_medium', daysAgo: 1, skill: 0.7, dims: quick, state: 'incomplete', extra: { complete: false, incompleteReason: 'budget cap reached (cost $2.00 of $2.00, the judge included)', telemetryComplete: false, droppedRecords: 3, strengths: ['Strong: tools. 6 of 6 cases fully compliant (Medium).'], weaknesses: ['Weak: output. Score 0.55; 2 of 6 cases fully compliant (Low).'], warnings: ['Telemetry is incomplete: 3 record(s) lost, 0 record(s) without their content. Scores are not affected.', 'A warning of a newer server.'], messages: [
      { code: 'budgetReached', text: 'budget cap reached (cost $2.00 of $2.00, the judge included)', parameters: { costUsd: '2.00', maxCostUsd: '2.00', judge: 'included' } }, { code: 'telemetryIncomplete', text: 'Telemetry is incomplete: 3 record(s) lost, 0 record(s) without their content. Scores are not affected.', parameters: { records: '3', contents: '0' } },
      { code: 'strong', text: 'Strong: tools. 6 of 6 cases fully compliant (Medium).', parameters: { id: 'tools', compliant: '6', cases: '6', confidence: 'medium' } }, { code: 'weak', text: 'Weak: output. Score 0.55; 2 of 6 cases fully compliant (Low).', parameters: { id: 'output', score: '0.55', compliant: '2', cases: '6', confidence: 'low' } }, { code: 'fromTheFuture', text: 'A warning of a newer server.', parameters: {} }] } },
    { name: 'Small local model, wrong address', subject: 'sub_small', daysAgo: 0.8, skill: 0, dims: [], state: 'failed', extra: { errorCode: 'endpointFailed', errorMessage: 'The endpoint refused the connection.' } },
    { name: 'Small local model, tonight', subject: 'sub_small', daysAgo: 0.01, skill: 0.65, dims: quick, state: 'running' },
    { name: 'Coding agent, waiting', subject: 'sub_agent', daysAgo: 0.005, skill: 0.7, dims: quick, state: 'waitingForRunner' },
    { name: 'Large cloud model, only measured', subject: 'sub_large', daysAgo: 8, skill: 0.8, dims: [], measured: true, extra: { steps: ['performance'], hasReport: true } },
    { name: 'Medium cloud model, judged again', subject: 'sub_medium', daysAgo: 7, skill: 0.72, dims: quick, extra: { source: 'replay', parentRunId: 'run_1002', inputTokens: 0, outputTokens: 0, requests: 0, retries: 0, judgeRequests: 30, judgeInputTokens: 21000, judgeOutputTokens: 1800, judgeCostUsd: 0.081, estimatedCostUsd: null, replayBlockedBy: 'noConversations' } },
    { name: 'Small local model, runner revoked', subject: 'sub_small', daysAgo: 9, skill: 0.6, dims: quick, state: 'failed', extra: { executor: 'runner', executorName: 'old-laptop', runnerId: 'rnr_gone', overallScore: null, overallLow: null, overallHigh: null, replayBlockedBy: 'noReport', hasReport: false, errorCode: 'credentialRevoked', errorMessage: 'The runner of this run was revoked, so its results cannot arrive.', resume: { possible: false, startsOver: false, reason: { code: 'resumeRunnerRevoked', text: 'The runner old-laptop, which has the finished trials of this run, was revoked. Start a new run instead.', parameters: { runner: 'old-laptop' } } } } },
    { name: 'Small local model, trials lost', subject: 'sub_small', daysAgo: 10, skill: 0.6, dims: quick, state: 'cancelled', extra: { executor: 'runner', executorName: 'office-mac', runnerId: 'rnr_office', hasReport: false, overallScore: null, overallLow: null, overallHigh: null, replayBlockedBy: 'noReport', earlierRequests: 13, earlierInputTokens: 1300, earlierOutputTokens: 200, resume: { possible: true, startsOver: true, reason: { code: 'resumeTrialsLost', text: 'The runner office-mac no longer has the finished trials of this run, so the run would start over. What it used so far stays counted.', parameters: { runner: 'office-mac' } } } } },
  ];
  seeds.forEach((seed, i) => seedRun(s, seed, 1000 + i));
  seedPacksOnly(s);
  seedChangedTests(s);
  seedResearch(s);
  const done = s.all('Run').filter((r) => r.state === 'completed' && r.overallScore !== null);
  const newest = done.find((r) => r.name === 'Large cloud model, new prompt')!;
  const older = done.find((r) => r.name === 'Large cloud model, full')!;
  const base = s.add('Baseline', { tenantId: T, name: 'Large model, release 1', description: 'Before the prompt change.', runId: older.id, createdUtc: iso(s.now - 24 * DAY), updatedUtc: iso(s.now - 24 * DAY) });
  compareRuns(s, { name: 'New prompt against release 1', candidateRunId: newest.id, baselineId: base.id }, T, iso(s.now - DAY));
}

const PROMPTS: Record<string, string> = {
  tools: 'Look up order 7741 and tell me when it ships. Use the tools you have.',
  instructions: 'Rewrite the note below in at most two sentences. Do not mention prices. Keep the date.\n\nThe order from 4 May costs 219 euros and ships on Friday.',
  reasoning: 'A train leaves at 08:40 and arrives at 11:05. It stops twice for 6 minutes. How long does it move?',
  output: 'Answer with a JSON object that has the fields "city" and "population".',
};

function seedRun(s: Store, seed: Seed, number: number): void {
  const next = random(number);
  const start = s.now - seed.daysAgo * DAY;
  const subject = s.find('Subject', seed.subject)!;
  const state = seed.state ?? 'completed';
  const id = `run_${number}`;
  const at = (ms: number) => iso(start + ms);
  const own = { tenantId: T, runId: id };
  let clock = 1200;
  let cases = 0, trials = 0, checks = 0, passed = 0, input = 0, output = 0, requests = 0, retries = 0, errors = 0, judge = 0, position = 0;
  const price = (i: number, o: number) => (subject.inputPricePerMillionTokens === null ? null : (i * Number(subject.inputPricePerMillionTokens) + o * Number(subject.outputPricePerMillionTokens)) / 1e6);
  const scores: number[] = [];
  seed.dims.forEach((dimension, d) => {
    const subScores: number[] = [];
    const dimension0 = { done: 0, cases: 0, trials: 0, checks: 0 };
    DIMENSIONS[dimension]!.forEach((sub, si) => {
      const kinds: Record<string, number[]> = {};
      for (const [k, kind] of ['standard', 'trap', 'control'].entries()) {
        const template = `${dimension}.${sub}.${['basic', 'trap', 'control'][k]}`;
        const caseId = s.id('RunCase');
        const caseKey = `${template}#${String(k + 1).padStart(3, '0')}`;
        const skill = Math.min(0.98, seed.skill + (kind === 'trap' ? -0.18 : 0.08) + ((d * 7 + si) % 5) * 0.03);
        const trialScores: number[] = [];
        const caseTotals = { ms: 0, input: 0, output: 0, errors: 0 };
        for (let trial = 1; trial <= 3; trial += 1) {
          // Half done: the first dimension is through, the second has begun, and the others wait.
          if (state === 'waitingForRunner' || (state === 'running' && (d >= 2 || (d === 1 && si * 3 + k + (trial > 1 ? 1 : 0) > 2)))) break;
          const failed = next() < 0.02;
          const wait = 40 + next() * 300;
          const modelMs = 500 + next() * (4200 - seed.skill * 1500);
          const toolMs = dimension === 'tools' || dimension === 'agency' ? 80 + next() * 400 : 0;
          const inTokens = Math.round(180 + next() * 900), outTokens = Math.round(40 + next() * 380);
          const trialId = s.id('Trial');
          const required = [next() < skill, next() < skill + 0.05];
          const good = failed ? 0 : required.filter(Boolean).length;
          const score = failed ? 0 : good / 2;
          const startAt = clock;
          clock += (wait + modelMs + toolMs) / 3;
          const duration = Math.round(wait + modelMs + toolMs + 6);
          const mine = { ...own, trialId, createdUtc: at(startAt) };
          s.add('Trial', { ...own, id: trialId, position: position++, caseId, caseKey, template, dimension, subDimension: `${dimension}.${sub}`, trialNumber: trial, status: failed ? 'error' : 'graded', score, startedUtc: at(startAt), startOffsetMs: startAt, durationMs: duration, queueMs: wait, setupMs: 2, requestWaitMs: 12, retryWaitMs: 0, firstOutputWaitMs: subject.id === 'sub_agent' ? null : modelMs * 0.32, generatingMs: subject.id === 'sub_agent' ? null : modelMs * 0.68, responseMs: subject.id === 'sub_agent' ? modelMs : 0, cleanupMs: 1, otherMs: 3, totalMs: wait + modelMs + toolMs + 24, missing: subject.id === 'sub_agent' ? { firstOutputWaitMs: 'notReportedByHarness', generatingMs: 'notReportedByHarness' } : {}, modelMs, toolMs: toolMs, gradingMs: 6, inputTokens: inTokens, outputTokens: outTokens, cachedInputTokens: subject.provider === 'anthropic' ? Math.round(inTokens / 3) : null, requests: toolMs ? 2 : 1, retries: next() < 0.05 ? 1 : 0, error: failed ? 'The endpoint closed the connection before the answer was complete.' : null, errorClass: failed ? 'connection' : null, stopReason: failed ? null : 'stop', checksTotal: failed ? 0 : 3, checksPassed: failed ? 0 : good + 1, hasTranscript: true, createdUtc: at(startAt) });
          const prompt = PROMPTS[dimension] ?? `${en[`dimensionHelp.${dimension}`]}\n\nAnswer the question in the text: when does the ${sub} step start?`;
          const answer = failed ? '' : good === 2 ? '{\n  "answer": "Friday",\n  "source": "order 7741"\n}' : 'I think it ships on **Thursday**, but I did not check. <script>alert("text only")</script>';
          const inPay = s.put(T, prompt, at(startAt)), outPay = failed ? null : s.put(T, answer, at(startAt));
          const transcript = s.put(T, JSON.stringify([{ role: 'system', content: 'You are a careful assistant.' }, { role: 'user', content: prompt }, { role: 'assistant', content: answer }], null, 2), at(startAt), 'application/json');
          const sessionId = s.add('TrialSession', { ...mine, sessionIndex: 0, messageCount: 3, turnCount: 1, toolCallCount: toolMs ? 1 : 0, transcriptPayloadId: transcript }).id;
          const turnId = s.add('Turn', { ...mine, sessionId, turnIndex: 0, inputChars: prompt.length, outputChars: answer.length, toolSteps: toolMs ? 1 : 0, startOffsetMs: startAt + wait, durationMs: modelMs + toolMs, modelMs, toolMs, inputPayloadId: inPay, outputPayloadId: outPay }).id;
          const parts = toolMs ? 2 : 1;
          for (let q = 0; q < parts; q += 1) {
            const reqStart = startAt + wait + q * (modelMs / parts + toolMs);
            const took = modelMs / parts;
            const again = q === 0 && next() < 0.05;
            const streamed = subject.id !== 'sub_agent';
            const requestId = s.add('ModelRequest', { ...mine, turnId, purpose: 'subject', provider: subject.provider ?? 'openai', requestedModel: subject.model, servedModel: subject.model, endpointHost: 'models.example', streamingMode: 'auto', streamed, messageCount: 2 + q * 2, toolDefinitionCount: toolMs ? 4 : 0, toolDefinitionBytes: toolMs ? 2210 : 0, estimatedInputTokens: inTokens, sampling: { temperature: '0' }, startOffsetMs: reqStart, durationMs: took, attempts: again ? 2 : 1, status: failed ? 'failed' : 'succeeded', finishReason: failed ? null : toolMs && q === 0 ? 'tool_calls' : 'stop', inputTokens: Math.round(inTokens / parts), outputTokens: Math.round(outTokens / parts), tokensSource: 'reported', costUsd: price(inTokens / parts, outTokens / parts), errorClass: failed ? 'connection' : null, requestPayloadId: s.put(T, JSON.stringify({ model: subject.model, messages: [{ role: 'user', content: prompt }], temperature: 0 }), at(reqStart), 'application/json'), responsePayloadId: failed ? null : s.put(T, JSON.stringify({ choices: [{ message: { role: 'assistant', content: answer }, finish_reason: 'stop' }] }), at(reqStart), 'application/json'), missing: { cachedInputTokens: 'notReportedByProvider', cacheWriteTokens: 'notReportedByProvider', reasoningTokens: 'notReportedByProvider', ...(price(1, 1) === null ? { costUsd: 'noPrice' } : {}) } }).id;
            const slow = streamed ? { firstOutputMs: took * 0.32, firstTextMs: toolMs && q === 0 ? null : took * 0.32, firstToolCallMs: toolMs && q === 0 ? took * 0.32 : null, lastOutputMs: took * 0.98, gapMedianMs: 14, gapP95Ms: 41, gapMaxMs: 180, outputParts: Math.round(outTokens / 3) } : {};
            if (again) s.add('RequestAttempt', { ...mine, requestId, number: 1, startOffsetMs: reqStart, limiterWaitMs: 0, rateLimitWaitMs: 0, connectionOpened: true, headersMs: 60, totalMs: 60, httpVersion: '2', statusCode: 429, responseHeaders: { 'retry-after': '1' }, errorClass: 'httpStatus', error: 'Too many requests', retryDecision: 'retried', retryDelayMs: 100, missing: { firstOutputMs: 'noResponse' } });
            s.add('RequestAttempt', { ...mine, requestId, number: again ? 2 : 1, startOffsetMs: reqStart + (again ? 160 : 0), limiterWaitMs: 12, rateLimitWaitMs: 0, connectionOpened: q === 0, dnsMs: q === 0 ? 3 : null, connectMs: q === 0 ? 11 : null, tlsMs: q === 0 ? 19 : null, headersMs: took * 0.2, firstByteMs: took * 0.25, ...slow, totalMs: took, requestBytes: 1400, responseBytes: 5200, httpVersion: '2', statusCode: failed ? null : 200, responseHeaders: { 'content-type': 'text/event-stream', 'x-ratelimit-remaining': '118' }, providerRequestId: failed ? null : `prov-${trialId}`, errorClass: failed ? 'connection' : null, error: failed ? 'Connection reset' : null, finishReason: failed ? null : 'stop', missing: { firstReasoningMs: 'notReportedByProvider', ...(streamed ? {} : { firstOutputMs: 'endpointDidNotStream', lastOutputMs: 'endpointDidNotStream' }), ...(q === 0 ? {} : { dnsMs: 'connectionReused', connectMs: 'connectionReused', tlsMs: 'connectionReused' }) } });
            requests += 1; if (again) retries += 1;
          }
          if (toolMs) {
            s.add('ToolCallRecord', { ...mine, sessionId, turnIndex: 0, step: 1, position: 0, name: dimension === 'agency' ? 'run_command' : 'find_order', argumentsPreview: '{"order": 7741}', resultPreview: '{"ships": "Friday"}', argumentsPayloadId: s.put(T, '{"order": 7741}', at(startAt), 'application/json'), resultPayloadId: s.put(T, '{"order": 7741, "ships": "Friday", "status": "packed"}', at(startAt), 'application/json'), resultBytes: 54, isError: next() < 0.1, startOffsetMs: startAt + wait + modelMs / 2, durationMs: toolMs });
            if (dimension === 'agency') {
              s.add('WorkspaceCommand', { ...mine, position: 0, executable: 'python3', arguments: ['-m', 'pytest', '-q'], workingDirectory: 'shop', environmentNames: ['PATH', 'HOME'], exitCode: good === 2 ? 0 : 1, startOffsetMs: startAt + wait + modelMs / 2 + 5, durationMs: toolMs * 0.8, cpuMs: toolMs * 0.6, peakMemoryBytes: 48000000, stdoutBytes: 812, stderrBytes: 0, stdoutPayloadId: s.put(T, '....F\n1 failed, 4 passed in 0.31s\n', at(startAt)) });
              s.add('FileChange', { ...mine, sessionId, position: 0, path: 'shop/cart.py', operation: 'modified', sizeBefore: 96, sizeAfter: 121, hashBefore: 'sha256:aa', hashAfter: 'sha256:bb', linesBefore: 4, linesAfter: 5, linesAdded: 2, linesRemoved: 1, diffPayloadId: s.put(T, '@@ -1,4 +1,5 @@\n def total(items):\n     value = 0\n-    for i in items: value = i\n+    for i in items:\n+        value += i\n     return value\n', at(startAt)), byteOrderMark: false, lineEndings: 'lf', beforePayloadId: s.put(T, 'def total(items):\n    value = 0\n    for i in items: value = i\n    return value\n', at(startAt)), afterPayloadId: s.put(T, 'def total(items):\n    value = 0\n    for i in items:\n        value += i\n    return value\n', at(startAt)) });
            }
          }
          if (!failed) {
            const check = { ...own, trialId, caseId, template, dimension, subDimension: `${dimension}.${sub}`, createdUtc: at(startAt) };
            s.add('Check', { ...check, position: 0, checkKey: 'answer', status: required[0] ? 'passed' : 'failed', grader: 'contains', required: true, evidence: required[0] ? 'Found "Friday".' : 'The answer names no date.', expected: 'Friday', observed: answer.slice(0, 60), durationMs: 0.4 });
            const judged = dimension === 'summarization' || dimension === 'writing';
            const checkId = s.add('Check', { ...check, position: 1, checkKey: judged ? 'clear' : 'format', status: required[1] ? 'passed' : 'failed', grader: judged ? 'rubric' : 'jsonSchema', judged, required: true, confidence: judged ? 0.9 : null, evidence: judged ? 'The reply states the date first.' : null, durationMs: judged ? 800 : 0.7 }).id;
            s.add('Check', { ...check, position: 2, checkKey: 'noStockPhrases', status: 'passed', grader: 'regex', required: false, durationMs: 0.2 });
            if (judged) for (let v = 1; v <= 3; v += 1) { judge += 1; s.add('JudgeVote', { ...mine, checkId, voteNumber: v, judgeModel: 'large-2', passed: v === 3 ? next() < 0.8 : required[1], confidence: 0.8, evidence: 'States the date first.', promptPayloadId: inPay, replyPayloadId: outPay, attempts: 1, agreement: 0.67 }); }
            checks += 3; passed += good + 1; dimension0.checks += 3;
          }
          trialScores.push(score); trials += 1; dimension0.trials += 1; if (failed) { errors += 1; caseTotals.errors += 1; }
          input += inTokens; output += outTokens; caseTotals.ms += duration; caseTotals.input += inTokens; caseTotals.output += outTokens;
        }
        const mean = trialScores.length === 0 ? null : trialScores.reduce((a, b) => a + b, 0) / trialScores.length;
        if (mean !== null) (kinds[kind] ??= []).push(mean);
        s.add('RunCase', { ...own, id: caseId, position: cases, caseKey, template, dimension, subDimension: `${dimension}.${sub}`, kind, variant: 1, paraphraseIndex: 0, parameters: { order: '7741', day: 'Friday' }, status: mean === null ? 'notRun' : trialScores.length < 3 ? 'running' : caseTotals.errors === trialScores.length ? 'error' : 'graded', score: mean, passAll: trialScores.length > 0 && trialScores.every((x) => x === 1), passAny: trialScores.some((x) => x === 1), trialCount: 3, completedTrials: trialScores.length, errorCount: caseTotals.errors, durationMs: caseTotals.ms, inputTokens: caseTotals.input, outputTokens: caseTotals.output, createdUtc: at(0) });
        cases += 1; if (trialScores.length > 0) dimension0.cases += 1; if (trialScores.length === 3) dimension0.done += 1;
      }
      const means = Object.values(kinds).filter((x) => x.length > 0).map((x) => x.reduce((a, b) => a + b, 0) / x.length);
      const rows = s.all('RunCase').slice(-3), live = { plannedCases: 3, completedCases: rows.filter((c) => c.completedTrials === 3).length };
      if (means.length === 0) { s.add('RunSubDimension', { ...own, position: s.all('RunSubDimension').length, dimension, subDimension: `${dimension}.${sub}`, score: null, low: null, high: null, cases: 0, trials: 0, indicative: true, confidence: 'insufficient', confidenceReasons: [], metrics: {}, ...live, createdUtc: at(0) }); return; }
      const score = means.reduce((a, b) => a + b, 0) / means.length;
      subScores.push(score);
      s.add('RunSubDimension', { ...own, position: s.all('RunSubDimension').length, dimension, subDimension: `${dimension}.${sub}`, score, low: Math.max(0, score - 0.14), high: Math.min(1, score + 0.12), cases: rows.filter((c) => c.score !== null).length, trials: rows.reduce((n, c) => n + Number(c.completedTrials), 0), ...live, indicative: si === 1, trapScore: kinds.trap?.[0] ?? null, controlScore: kinds.control?.[0] ?? null, confidence: si === 1 ? 'low' : 'medium', confidenceReasons: si === 1 ? ['Only 3 cases were graded.'] : [], metrics: { meanWords: 41.2 }, curve: dimension === 'instructions' && si === 0 ? { parameter: 'rules', points: [1, 2, 4, 8, 16, 32].map((x, n) => ({ x, compliance: Math.max(0.2, 0.98 - n * n * 0.028), trials: 9, fullyCompliant: 0.5 })), knee: 16, threshold: 0.8 } : null, grid: dimension === 'context' && si === 0 ? { rowParameter: 'tokens', columnParameter: 'depth', cells: [8000, 32000, 128000].flatMap((row, a) => ['0%', '50%', '100%'].map((column, b) => ({ row, column, compliance: Math.max(0.3, 1 - a * 0.2 - (b === 1 ? 0.12 : 0)), trials: 3 }))) } : null, calibration: dimension === 'calibration' ? { brier: 0.19, skill: 0.31 } : null, createdUtc: at(clock) });
    });
    const plan = { plannedCases: DIMENSIONS[dimension]!.length * 3, completedCases: dimension0.done };
    if (subScores.length === 0) { s.add('RunDimension', { ...own, position: d, dimension, score: null, low: null, high: null, cases: 0, trials: 0, confidence: 'insufficient', confidenceReasons: [], ...plan, createdUtc: at(0) }); return; }
    const score = subScores.reduce((a, b) => a + b, 0) / subScores.length;
    scores.push(score);
    s.add('RunDimension', { ...own, position: d, dimension, score, low: Math.max(0, score - 0.11), high: Math.min(1, score + 0.09), cases: dimension0.cases, trials: dimension0.trials, ...plan, checksDeterministic: dimension0.checks, confidence: dimension0.cases > 6 ? 'high' : 'medium', confidenceReasons: ['Fewer than 20 cases were graded.'], trialAgreement: 0.8, paraphraseSpread: 0.04, createdUtc: at(clock) });
  });
  const overall = scores.length > 0 && !['running', 'waitingForRunner'].includes(state) ? scores.reduce((a, b) => a + b, 0) / scores.length : null;
  const ended = ['completed', 'incomplete', 'failed'].includes(state);
  const values = (name: string, initial: string | undefined) => ({ seed: String(number), trials: '3', temperature: '0', judge: 'Main judge' })[name] ?? initial ?? null;
  RUN_SETTINGS.forEach((x, i) => x.steps.forEach((step) => s.add('RunSetting', { ...own, position: i, step, name: x.name, value: values(x.name, x.initial), origin: x.name === 'trials' ? 'dimension' : x.name === 'seed' ? 'drawn' : x.name === 'temperature' ? 'request' : 'default', originName: x.name === 'trials' ? 'tools' : null, group: x.group, unit: x.unit ?? null, affectsResults: x.affectsResults, createdUtc: at(0) })));
  if (seed.dims.length > 0 && state !== 'waitingForRunner') {
    const phase = (p: number, name: string, from: number, ms: number, status = 'completed', items = 0, doneItems = items) => s.add('RunPhase', { ...own, position: p, name, status, startedUtc: at(from), startOffsetMs: from, durationMs: status === 'running' ? null : ms, queuedMs: 0, activeMs: ms, itemCount: items, completedCount: doneItems, limitReached: state === 'incomplete' && name === 'evaluate' ? 'limits.maxCostUsd' : null, createdUtc: at(from) });
    phase(0, 'load', 0, 200); phase(1, 'plan', 200, 400); phase(2, 'generate', 600, 600, 'completed', cases); phase(3, 'evaluate', 1200, clock - 1200, state === 'running' ? 'running' : 'completed', cases * 3, trials);
    if (ended) { phase(4, 'judge', clock, 900, 'completed', judge); if (subject.access !== 'harness') phase(5, 'performance', clock + 900, 5000, state === 'completed' ? 'completed' : 'failed', 24, state === 'completed' ? 24 : 18); phase(6, 'score', clock + 5900, 80); }
  }
  s.add('RunEvent', { ...own, sequence: 1, kind: 'state', severity: 'info', code: 'runStarted', message: 'The run started.', offsetMs: 0, createdUtc: at(0) });
  if (retries > 0) s.add('RunEvent', { ...own, sequence: 2, kind: 'retry', severity: 'warning', code: 'requestRetried', message: 'tools.selection.basic#001 trial 1: attempt 1 of 3 failed: Too many requests', parameters: { case: 'tools.selection.basic#001', trial: '1', attempt: '1', maxRetries: '3', errorClass: 'httpStatus', error: 'Too many requests' }, offsetMs: 9000, createdUtc: at(9000) });
  if (state === 'incomplete') s.add('RunEvent', { ...own, sequence: 3, kind: 'limit', severity: 'error', code: 'budgetReached', message: 'budget cap reached (cost $2.00 of $2.00, the judge included)', parameters: { costUsd: '2.00', maxCostUsd: '2.00', judge: 'included' }, offsetMs: clock, createdUtc: at(clock) });
  const measures = ended && state !== 'failed' && (seed.dims.length > 0 || seed.measured === true) && subject.access !== 'harness' && seed.extra?.source !== 'replay';
  if (measures) seedPerformance(s, own, next, seed.skill, at(clock));
  // As on the server, the trial of a task is listed after those of the cases, and no count of the run includes it.
  if (subject.id === 'sub_agent' && seed.dims.length > 0 && state !== 'waitingForRunner') for (const [i, task] of ['fix-total', 'add-discount', 'rename-field'].entries()) {
    const start = clock + i * 9000;
    const trial = { ...own, trialId: s.add('Trial', { ...own, position: position++, caseId: `case_${number}_${task}`, caseKey: `pack:shop/${task}`, template: task, dimension: 'pack:shop', subDimension: 'Command', trialNumber: 1, status: 'graded', score: i === 1 ? 0.5 : 1, startedUtc: at(start), startOffsetMs: start, durationMs: 61000 + i * 9000, queueMs: 0, modelMs: null, toolMs: null, gradingMs: 900, inputTokens: 0, outputTokens: 0, requests: 1, retries: 0, checksTotal: 1, checksPassed: i === 1 ? 0 : 1, hasTranscript: false, createdUtc: at(start) }).id, createdUtc: at(start) };
    s.add('WorkspaceCommand', { ...trial, position: 0, executable: 'python3', arguments: ['-m', 'unittest'], workingDirectory: 'shop', environmentNames: ['PATH', 'HOME'], exitCode: i === 1 ? 1 : 0, startOffsetMs: start + 60000, durationMs: 800, stdoutBytes: 40, stderrBytes: 0, stdoutPayloadId: s.put(T, i === 1 ? 'FAILED (failures=1)\n' : 'OK\n', at(start)) });
    s.add('Check', { ...trial, position: checks + i, caseId: `case_${number}_${task}`, template: task, dimension: 'pack:shop', subDimension: 'Command', checkKey: task, status: i === 1 ? 'failed' : 'passed', grader: 'Command', required: true, evidence: i === 1 ? '1 of 4 tests failed' : null, durationMs: 900 });
    s.add('TaskResult', { ...own, packId: 'pack_shop', packName: 'Shop service', packHash: 'sha256:5e5e01', task, trialNumber: 1, outcome: i === 1 ? 'failed' : 'passed', score: i === 1 ? 0.5 : 1, reason: i === 1 ? '1 of 4 tests failed' : null, mutants: i === 1 ? [{ id: 'wrong-sign', applied: true, killed: true, reason: null }, { id: 'skip-last', applied: true, killed: false, reason: 'the tests still pass' }, { id: 'old-code', applied: false, killed: false, reason: 'the text to change was not found' }] : [], durationMs: 61000 + i * 9000, trialId: trial.trialId, createdUtc: at(clock) });
  }
  s.add('Run', { id, tenantId: T, name: seed.name, state, source: 'server', executor: 'server', executorName: state === 'waitingForRunner' ? null : 'server', subjectId: subject.id, judgeId: 'jdg_main', profileId: 'prof_nightly', createdByUserId: 'usr_admin', selection: seed.dims.length === 20 ? ['full'] : seed.dims, subjectName: subject.name, subjectAccess: subject.access, provider: subject.provider, model: subject.model, servedModel: subject.model, endpointHost: 'models.example', hardware: subject.hardware ?? null, harness: subject.harness, judgeInputTokens: judge > 0 ? judge * 700 : null, judgeOutputTokens: judge > 0 ? judge * 60 : null, judgeCostUsd: judge > 0 ? judge * 0.0027 : null, judgeModel: 'large-2', configurationHash: `sha256:${seed.dims.length === 20 ? 'full01' : 'part02'}`, waffleVersion: '0.2.0', reportRunId: `r-${number}`, seed: number, trials: 3, overallScore: overall, overallLow: overall === null ? null : overall - 0.05, overallHigh: overall === null ? null : overall + 0.04, dimensionCount: seed.dims.length, caseCount: cases, trialCount: cases * 3, completedTrials: trials, errorCount: errors, notApplicableCount: seed.dims.length === 20 ? 4 : 0, checksTotal: checks, checksPassed: passed, inputTokens: input, outputTokens: output, requests, retries, judgeRequests: judge, estimatedCostUsd: price(input, output), ...(measures ? { measurementRequests: 42, measurementInputTokens: 254000, measurementOutputTokens: 5376, measurementCostUsd: price(254000, 5376) } : {}), maxCostUsd: 5, telemetryLevel: 'full', captureContent: true, telemetryComplete: true, complete: ended && state !== 'failed', strengths: overall === null ? [] : ['Follows output formats in every trial.'], weaknesses: overall === null ? [] : ['Gives in under pressure in trap cases.'], suiteHashes: { 'built-in': 'sha256:0f1e2d' }, machine: 'waffle-server', operatingSystem: 'Linux 6.8', processor: '8 cores', runtime: '.NET 10', commandLine: null, epoch: 1, lastSequence: 12, queuedUtc: at(-900), startedUtc: state === 'waitingForRunner' ? null : at(0), completedUtc: ended ? at(clock + 6000) : null, durationMs: ended ? Math.round(clock + 6000) : null, tokensPerSecond: ended && output > 0 && clock > 1200 && seed.extra?.source !== 'replay' ? output / ((clock - 1200) / 1000) : null, updatedUtc: at(ended ? clock + 6000 : 0), createdUtc: at(-1000), ...seed.extra });
}

function seedPerformance(s: Store, own: Record<string, unknown>, next: () => number, skill: number, createdUtc: string): void {
  let position = 0;
  const groups: [string, string, number, number][] = [['latency', 'short', 1, 200], ['inputScaling', '1k', 1, 1000], ['inputScaling', '8k', 1, 8000], ['inputScaling', '32k', 1, 32000], ['concurrency', 'parallel', 1, 500], ['concurrency', 'parallel', 4, 500], ['concurrency', 'parallel', 16, 500]];
  for (const [probe, workload, concurrency, size] of groups) {
    const first: number[] = [], total: number[] = [], rate: number[] = [];
    for (let i = 0; i < 6; i += 1) {
      const firstOutputMs = 180 + size / 40 + concurrency * 20 + next() * 60, tokens = 128, speed = (60 + skill * 40) / (1 + concurrency / 12) + next() * 6;
      const totalMs = firstOutputMs + (tokens / speed) * 1000;
      if (i > 0) { first.push(firstOutputMs); total.push(totalMs); rate.push(speed); }
      s.add('PerformanceSample', { ...own, position: position++, probe, workload, warmup: i === 0, concurrency, targetInputTokens: size, inputTokens: Math.round(size * 1.02), outputTokens: tokens, tokensSource: 'reported', headersMs: firstOutputMs - 30, firstByteMs: firstOutputMs - 20, firstOutputMs, lastOutputMs: totalMs - 4, totalMs, outputTokensPerSecond: speed, endToEndTokensPerSecond: (tokens / totalMs) * 1000, status: 'succeeded', createdUtc });
    }
    for (const [metric, unit, list] of [['firstOutputMs', 'ms', first], ['totalMs', 'ms', total], ['outputTokensPerSecond', 'tokens/s', rate]] as const) {
      const sorted = [...list].sort((a, b) => a - b), mean = list.reduce((a, b) => a + b, 0) / list.length;
      s.add('PerformanceSummary', { ...own, position: position++, probe, workload, metric, unit, concurrency, sampleCount: list.length, minimum: sorted[0], median: sorted[2], mean, maximum: sorted.at(-1), standardDeviation: Math.sqrt(list.reduce((a, b) => a + (b - mean) ** 2, 0) / list.length), createdUtc });
    }
  }
}

function seedSystem(s: Store): void {
  const next = random(7);
  const paths = ['/api/v1/runs', '/api/v1/subjects', '/api/v1/runs/run_1008/cases', '/api/v1/auth/me', '/api/v1/analytics/scores', '/api/v1/judges'];
  for (let i = 0; i < 420; i += 1) {
    const at = iso(s.now - Math.floor(next() ** 2 * 20 * DAY) - 60000);
    const status = next() < 0.92 ? 200 : next() < 0.7 ? 404 : 500;
    const p = paths[Math.floor(next() * paths.length)]!;
    s.add('RequestHistoryEntry', { tenantId: T, userId: 'usr_admin', principal: 'admin@waffle', sourceIp: '127.0.0.1', method: next() < 0.85 ? 'GET' : 'POST', path: p, url: `${p}?maxResults=25`, statusCode: status, durationMs: 2 + next() * 60, requestHeaders: { accept: 'application/json', authorization: '(removed)' }, responseHeaders: { 'content-type': 'application/json' }, responseBody: status === 200 ? '{"success":true,"objects":[]}' : '{"code":"notFound","message":"No such record."}', responseBodyBytes: 31, requestId: `r${i}`, traceId: `t${i}`, createdUtc: at });
  }
  for (const [i, x] of [['loginSucceeded', 'success', null], ['subjectCreated', 'success', 'subject'], ['settingsChanged', 'success', 'settings'], ['loginFailed', 'failure', null], ['accessDenied', 'denied', null]].entries()) s.add('AuditEvent', { tenantId: T, eventType: x[0], outcome: x[1], principal: i === 3 ? 'nobody@waffle' : 'admin@waffle', userId: i === 3 ? null : 'usr_admin', method: 'POST', path: '/api/v1/subjects', resourceType: x[2], resourceId: 'sub_small', resourceName: x[2] === 'subject' ? 'Small local model' : x[2] === 'settings' ? 'retention.runDays' : null, reason: i === 4 ? 'The role is too low.' : null, statusCode: [200, 201, 200, 401, 403][i], sourceIp: '127.0.0.1', requestId: `r${i}`, traceId: `t${i}`, createdUtc: iso(s.now - i * 5400000) });
  s.add('Job', { tenantId: T, kind: 'export', state: 'completed', progressDone: 1, progressTotal: 1, attempts: 1, maxAttempts: 3, runId: 'run_1008', fileName: 'run_1008.json', createdByUserId: 'usr_admin', startedUtc: iso(s.now - DAY), completedUtc: iso(s.now - DAY + 900), createdUtc: iso(s.now - DAY) });
  s.add('Job', { tenantId: T, kind: 'import', state: 'failed', progressDone: 0, attempts: 3, maxAttempts: 3, fileName: 'old-report.json', errorCode: 'reportInvalid', errorMessage: 'The file is not a Waffle report.', createdByUserId: 'usr_admin', createdUtc: iso(s.now - 2 * DAY) });
  // Names, limits and descriptions as the server gave them.
  for (const x of SETTINGS) s.add('SettingInfo', { id: x.name, ...x });
}

/** Differences between two runs, in the form of the library's comparison report. */
export function compareRuns(s: Store, body: Record<string, unknown>, tenantId: string, createdUtc: string): Row | null {
  const baselineRunId = body.baselineRunId ?? s.find('Baseline', body.baselineId)?.runId;
  const a = s.find('Run', baselineRunId), b = s.find('Run', body.candidateRunId);
  if (!a || !b || a.id === b.id || a.overallScore === null || b.overallScore === null) return null;
  const tolerance = Number(body.tolerance ?? 0.05);
  const own = (run: Row) => new Map(s.all('RunCase').filter((x) => x.runId === run.id && x.score !== null).map((x) => [x.caseKey, x]));
  const before = own(a);
  const changedCases = [...own(b)].flatMap(([key, y]) => { const x = before.get(key); return x && x.score !== y.score ? [{ caseId: key, dimension: y.dimension, subDimension: y.subDimension, kind: y.kind, baseline: x.score, candidate: y.score }] : []; });
  const list = (kind: string, name: 'dimension' | 'subDimension') => s.all(kind).filter((x) => x.runId === a.id).flatMap((x) => {
    const y = s.all(kind).find((z) => z.runId === b.id && z[name] === x[name]);
    if (!y) return [];
    const delta = Number(y.score) - Number(x.score);
    // Six changes in one direction are the fewest that can be more than chance, as in the library.
    const matched = Number(x.cases), discordant = changedCases.filter((c) => c[name] === x[name]).length, enough = matched >= 6;
    const significant = enough && Math.abs(delta) > 0.09;
    return [{ id: x[name], baseline: x.score, candidate: y.score, delta, low: delta - 0.09, high: delta + 0.09, matchedCases: matched, discordant, signTestP: significant ? 0.03 : 0.5, significant, regression: significant && delta < -tolerance, improvement: significant && delta > tolerance, uncertain: Math.abs(delta) > tolerance && !significant, tooFewCases: !enough }];
  });
  const dimensions = list('RunDimension', 'dimension');
  if (dimensions.length === 0) return null;
  const worse = dimensions.some((d) => d.regression);
  return s.add('Comparison', { tenantId, name: body.name ?? `${b.name} / ${a.name}`, baselineRunId: a.id, candidateRunId: b.id, baselineId: body.baselineId, tolerance, regression: worse, result: worse ? 'REGRESSION' : 'PASS', warnings: [UNMATCHED], report: { messages: [{ code: 'compareUnmatched', text: UNMATCHED, parameters: { cases: '1' } }], baselineModel: a.model, candidateModel: b.model, dimensions, changedCases, neededChanges: 6, subDimensions: list('RunSubDimension', 'subDimension'), unmatchedCases: ['context.needle.basic#004'] }, createdUtc, updatedUtc: createdUtc });
}

const TOO_MANY = { code: 'workloadAboveConcurrency', text: 'needs 64 simultaneous requests, and 16 are allowed', parameters: { needed: '64', limit: '16' } };

/** The overview of the performance step of a seeded run. One level was above what the host allows. In an incomplete run one stopped early. */
export function measured(startedUtc: string, complete: boolean): Record<string, unknown> {
  const workload = (probe: string, name: string, concurrency: number, size: number, extra: Record<string, unknown> = {}) => ({ probe, name, concurrency, targetInputTokens: size, requests: 5, succeeded: 5, failed: 0, retries: 0, failures: {}, complete: true, skipReason: null, incompleteReason: null, requestsPerSecond: 0.6 * concurrency, outputTokensPerSecond: 70 * Math.sqrt(concurrency), tokensEstimated: false, ...extra });
  return {
    measured: true, complete, incompleteReasons: complete ? [] : ['parallel-16: stopped after 3 failed iterations in a row: Too many requests'], warnings: [], messages: complete ? [TOO_MANY] : [TOO_MANY, { code: 'workloadFailuresInARow', text: 'parallel-16: stopped after 3 failed iterations in a row: Too many requests', parameters: { workload: 'parallel-16', failures: '3', error: 'Too many requests' } }, { code: 'workloadFailuresInARow', text: 'stopped after 3 failed iterations in a row: Too many requests', parameters: { failures: '3', error: 'Too many requests' } }], startedUtc, durationMs: 41200, requests: 42, inputTokens: 262000, outputTokens: 5376, tokensEstimated: false, estimatedCostUsd: 0.41,
    requestTimeoutSeconds: 60, inactivityTimeoutSeconds: 30, stallTimeoutSeconds: 120, timeoutSamples: 30, timeoutReason: null, configuredContextTokens: 32768, reportedContextTokens: 16384, contextSource: 'models', contextComparison: 'reportedSmaller', contextReason: null, cacheColdMedianMs: 2310, cacheWarmMedianMs: 840, contentWithheld: false, sharedRuns: [],
    workloads: [workload('latency', 'short', 1, 200), workload('inputScaling', '8k', 1, 8000), workload('concurrency', 'parallel-4', 4, 500), workload('concurrency', 'parallel-16', 16, 500, complete ? {} : { succeeded: 2, failed: 3, failures: { httpStatus: 3 }, complete: false, incompleteReason: 'stopped after 3 failed iterations in a row: Too many requests' }), workload('concurrency', 'parallel-64', 64, 500, { requests: 0, succeeded: 0, complete: false, requestsPerSecond: null, outputTokensPerSecond: null, skipReason: 'needs 64 simultaneous requests, and 16 are allowed' })],
  };
}
