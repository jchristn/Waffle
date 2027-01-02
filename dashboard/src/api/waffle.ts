import { ApiClient } from './client.ts';
import type { Query } from './query.ts';
import type * as T from './types.ts';

const V1 = '/api/v1';

/** Lists at the top level, by path. */
export interface Lists {
  tenants: T.Tenant; users: T.User; credentials: T.Credential; 'audit-events': T.AuditEvent; subjects: T.Subject; judges: T.Judge; secrets: T.Secret;
  dimensions: T.DimensionInfo; templates: T.TemplateInfo; graders: T.GraderInfo; 'telemetry/catalog': T.TelemetryField; suites: T.Suite; packs: T.Pack; profiles: T.Profile;
  runs: T.Run; baselines: T.Baseline; comparisons: T.Comparison; jobs: T.Job; runners: T.Runner; 'request-history': T.RequestHistoryEntry;
  'telemetry/requests': T.ModelRequest; 'telemetry/tool-calls': T.ToolCallRecord; 'telemetry/commands': T.WorkspaceCommand; 'telemetry/checks': T.Check;
  'analytics/leaderboard': T.LeaderboardEntry; 'analytics/models': T.ModelProfile; 'analytics/test-quality': T.TestQualityEntry; 'analytics/scores': T.ScorePoint; 'analytics/latency': T.LatencyGroup; 'analytics/usage': T.UsageGroup; 'analytics/errors': T.ErrorGroup;
  'tests/changes': T.TestChange; 'analytics/test-sets': T.TestSetInfo;
}

/** Lists that belong to a run. */
export interface RunLists {
  settings: T.RunSetting; phases: T.RunPhase; events: T.RunEvent; dimensions: T.RunDimension; subdimensions: T.RunSubDimension; cases: T.RunCase; trials: T.Trial; checks: T.Check;
  performance: T.PerformanceSummary; 'performance/samples': T.PerformanceSample; tasks: T.TaskResult; requests: T.ModelRequest; attempts: T.RequestAttempt; 'tool-calls': T.ToolCallRecord;
  commands: T.WorkspaceCommand; 'file-changes': T.FileChange; 'judge-votes': T.JudgeVote; sessions: T.TrialSession; turns: T.Turn; 'harness-events': T.HarnessEvent;
}

/** Records that can be created, changed and deleted, with their request type. */
export interface Editable {
  tenants: T.TenantRequest; users: T.UserRequest; credentials: T.CredentialRequest; subjects: T.SubjectRequest; judges: T.JudgeRequestBody; secrets: T.SecretRequest;
  suites: T.SuiteRequest; packs: T.PackRequest; profiles: T.ProfileRequest; baselines: T.BaselineRequest; comparisons: T.ComparisonRequest;
}

export type RunAction = 'pause' | 'resume' | 'cancel';

/** Lists whose records are shared by every tenant, or that are not records at all. They take no tenant. */
const UNSCOPED: ReadonlySet<string> = new Set(['tenants', 'dimensions', 'graders', 'telemetry/catalog']);

const id = encodeURIComponent;

/** Named calls for every route the pages use. Pages never build an address themselves. */
export class WaffleApi {
  readonly http: ApiClient;
  /** Tenant chosen by a system administrator. Empty means every tenant in lists. A new record then needs a tenant of its own. */
  tenantId = '';

  constructor(http: ApiClient) {
    this.http = http;
  }

  /** Adds the tenant to a query: the one given for a new record or named by the query itself, or the chosen one. */
  private scoped(kind: string, query?: Query, tenantId?: string | null): Query | undefined {
    const tenant = tenantId || query?.tenantId || this.tenantId;
    return tenant && !UNSCOPED.has(kind) ? { ...query, tenantId: tenant } : query;
  }

  login(body: T.LoginRequest): Promise<T.LoginResponse> { return this.http.post(`${V1}/auth/login`, body, { direct: true }); }
  /** What the sign-in page may show. Needs no session. */
  signInOptions(signal?: AbortSignal): Promise<T.SignInOptions> { return this.http.json('GET', `${V1}/auth/options`, { signal, direct: true }); }
  logout(): Promise<void> { return this.http.post(`${V1}/auth/logout`, undefined, { direct: true }); }
  me(signal?: AbortSignal): Promise<T.IdentityResponse> { return this.http.json('GET', `${V1}/auth/me`, { signal, direct: true }); }
  changePassword(body: T.PasswordChangeRequest): Promise<void> { return this.http.post(`${V1}/auth/password`, body); }

  list<K extends keyof Lists>(kind: K, query?: Query, signal?: AbortSignal): Promise<T.Page<Lists[K]>> { return this.http.get(`${V1}/${kind}`, this.scoped(kind, query), signal); }
  get<K extends keyof Lists>(kind: K, key: string, signal?: AbortSignal): Promise<Lists[K]> { return this.http.get(`${V1}/${kind}/${id(key)}`, undefined, signal); }
  create<K extends keyof Editable>(kind: K, body: Editable[K], tenantId?: string | null): Promise<K extends 'credentials' ? T.CredentialCreatedResponse : Lists[K]> { return this.http.post(`${V1}/${kind}`, body, { query: this.scoped(kind, undefined, tenantId) }); }
  update<K extends keyof Editable>(kind: K, key: string, body: Editable[K]): Promise<Lists[K]> { return this.http.json('PUT', `${V1}/${kind}/${id(key)}`, { body }); }
  remove(kind: keyof Editable | 'runs' | 'runners' | 'request-history', key: string): Promise<void> { return this.http.json('DELETE', `${V1}/${kind}/${id(key)}`); }

  serverInfo(signal?: AbortSignal): Promise<T.ServerInfo> { return this.http.get(`${V1}/server/info`, undefined, signal); }
  health(signal?: AbortSignal): Promise<T.HealthResponse> { return this.http.get('/health', undefined, signal); }
  /** Whether the server can take work. It answers 503 with the same body when it cannot. */
  async ready(signal?: AbortSignal): Promise<T.HealthResponse> { return (await (await this.http.raw({ method: 'GET', path: '/ready', signal })).json()) as T.HealthResponse; }
  settings(signal?: AbortSignal): Promise<T.SettingsResponse> { return this.http.get(`${V1}/settings`, undefined, signal); }
  saveSettings(values: Record<string, string | null>): Promise<T.SettingsResponse> { return this.http.json('PUT', `${V1}/settings`, { body: { values } }); }
  restart(): Promise<T.HealthResponse> { return this.http.post(`${V1}/server/restart`); }

  testSubject(key: string): Promise<T.SubjectTestResponse> { return this.http.post(`${V1}/subjects/${id(key)}/test`); }
  subjectModels(key: string, signal?: AbortSignal): Promise<T.Page<T.ModelInfo>> { return this.http.get(`${V1}/subjects/${id(key)}/models`, { maxResults: 1000 }, signal); }
  /** Models of an endpoint that no subject is saved for yet. Nothing is stored. */
  endpointModels(body: T.SubjectModelsRequest, tenantId?: string | null, signal?: AbortSignal): Promise<T.Page<T.ModelInfo>> { return this.http.json('POST', `${V1}/subjects/models`, { body, query: this.scoped('subjects', undefined, tenantId), signal }); }
  previewTemplate(key: string, body: T.TemplatePreviewRequest): Promise<T.TemplatePreviewResponse> { return this.http.post(`${V1}/templates/${id(key)}/preview`, body, { query: this.ofTenant() }); }
  /** One case of a template as a written test. Stores nothing. */
  copyTemplate(key: string, body: T.TestCopyRequest, signal?: AbortSignal): Promise<T.TestCopyResponse> { return this.http.json('POST', `${V1}/templates/${id(key)}/copy`, { body, signal, query: this.ofTenant() }); }
  test(suiteId: string, testId: string, signal?: AbortSignal): Promise<T.TestDetail> { return this.http.get(this.testPath(suiteId, testId), this.ofTenant(), signal); }
  createTest(suiteId: string, body: T.TestRequest): Promise<T.TestDetail> { return this.http.post(`${V1}/suites/${id(suiteId)}/tests`, body); }
  updateTest(suiteId: string, testId: string, body: T.TestRequest): Promise<T.TestDetail> { return this.http.json('PUT', `${V1}/suites/${id(suiteId)}/tests/${id(testId)}`, { body }); }
  /** `suiteHash` is the hash of the suite as the person saw it. */
  removeTest(suiteId: string, testId: string, suiteHash: string): Promise<void> { return this.http.json('DELETE', `${V1}/suites/${id(suiteId)}/tests/${id(testId)}`, { query: { suiteHash } }); }
  /** Tries a test without storing it. */
  checkTest(body: T.TestCheckRequest, signal?: AbortSignal): Promise<T.TestCheckResponse> { return this.http.json('POST', `${V1}/tests/check`, { body, signal }); }
  /** Explains regular expressions by texts that fit them. */
  explainPatterns(body: T.TestPatternRequest, signal?: AbortSignal): Promise<T.TestPatternResponse> { return this.http.json('POST', `${V1}/tests/patterns`, { body, signal }); }
  /** Every case of a test, those that it makes by itself with those that somebody wrote. */
  testCases(suiteId: string, testId: string, query?: Query, signal?: AbortSignal): Promise<T.Page<T.TestCaseInfo>> { return this.http.get(`${this.testPath(suiteId, testId)}/cases`, this.ofTenant(query), signal); }
  /** A key can hold a slash. `seed` chooses the question of a case that the test makes. */
  testCase(suiteId: string, testId: string, key: string, seed: number, signal?: AbortSignal): Promise<T.TestCaseDetail> { return this.http.get(`${this.testPath(suiteId, testId)}/cases/${id(key)}`, this.ofTenant({ seed }), signal); }
  addTestCases(suiteId: string, testId: string, body: T.TestCaseRequest): Promise<T.TestCasesResponse> { return this.http.post(`${this.testPath(suiteId, testId)}/cases`, body, { query: this.ofTenant() }); }
  updateTestCase(suiteId: string, testId: string, key: string, body: T.TestCaseUpdateRequest): Promise<T.TestCaseDetail> { return this.http.json('PUT', `${this.testPath(suiteId, testId)}/cases/${id(key)}`, { body, query: this.ofTenant() }); }
  /** Turns cases on or off, removes, restores or duplicates them: all of them or none. */
  changeTestCases(suiteId: string, testId: string, body: T.TestCaseBulkRequest): Promise<T.TestCasesResponse> { return this.http.post(`${this.testPath(suiteId, testId)}/cases/bulk`, body, { query: this.ofTenant() }); }
  /** Changes a test as a whole. For a test that comes with Waffle, the change is kept beside the original. */
  changeTest(suiteId: string, testId: string, body: T.TestChangeRequest): Promise<T.TestDetail> { return this.http.json('PUT', `${this.testPath(suiteId, testId)}/changes`, { body, query: this.ofTenant() }); }
  /** How many tests that come with Waffle are changed. The changes belong to a tenant. */
  testChanges(tenantId?: string | null, signal?: AbortSignal): Promise<T.TestChangesSummary> { return this.http.get(`${V1}/tests/changes/summary`, this.scoped('tests/changes', undefined, tenantId), signal); }
  /** Restores the originals of all tests that come with Waffle. */
  restoreTests(changesHash: string): Promise<T.TestBulkResponse> { return this.http.json('DELETE', `${V1}/tests/changes`, { query: this.ofTenant({ changesHash }) }); }
  /** Changes several tests: all of them or none. */
  changeTests(body: T.TestBulkRequest): Promise<T.TestBulkResponse> { return this.http.post(`${V1}/tests/bulk`, body, { query: this.ofTenant() }); }
  /** Tests that come with Waffle look different for each tenant, because the changes belong to one. */
  private ofTenant(query?: Query): Query | undefined { return this.scoped('tests/changes', query); }
  private testPath(suiteId: string, testId: string): string { return `${V1}/suites/${id(suiteId)}/tests/${id(testId)}`; }
  upload(kind: 'suites' | 'packs', file: Blob, name: string, description: string, tenantId?: string | null): Promise<T.Suite | T.Pack> {
    return this.http.json('POST', `${V1}/${kind}/upload`, { raw: new Blob([file], { type: 'application/zip' }), query: this.scoped(kind, { name, description }, tenantId) });
  }
  validateStored(kind: 'suites' | 'packs', key: string): Promise<T.ValidationResponse> { return this.http.post(`${V1}/${kind}/${id(key)}/validate`); }
  files<K extends 'suites' | 'packs'>(kind: K, key: string, query?: Query, signal?: AbortSignal): Promise<T.Page<K extends 'suites' ? T.SuiteFile : T.PackFile>> { return this.http.get(`${V1}/${kind}/${id(key)}/files`, query, signal); }
  suiteFile(key: string, fileId: string, signal?: AbortSignal): Promise<T.SuiteFile> { return this.http.get(`${V1}/suites/${id(key)}/files/${id(fileId)}`, undefined, signal); }
  packFile(key: string, fileId: string, signal?: AbortSignal): Promise<Blob> { return this.http.blob(`${V1}/packs/${id(key)}/files/${id(fileId)}`, { signal }); }
  /** A pack for people: its values, tasks and files, and the commands that a runner starts. */
  pack(key: string, signal?: AbortSignal): Promise<T.PackDetail> { return this.http.get(`${V1}/packs/${id(key)}/detail`, undefined, signal); }
  /** Changes the values, the order of the tasks or the files. `packHash` is the hash of the pack as the person saw it. */
  updatePack(key: string, body: T.PackChangeRequest): Promise<T.PackDetail> { return this.http.json('PUT', `${V1}/packs/${id(key)}/detail`, { body }); }
  copyPack(key: string, body: T.PackCopyRequest, tenantId?: string | null): Promise<T.Pack> { return this.http.post(`${V1}/packs/${id(key)}/copy`, body, { query: this.scoped('packs', undefined, tenantId) }); }
  packArchive(key: string): Promise<Blob> { return this.http.blob(`${V1}/packs/${id(key)}/archive`); }
  createPackTask(key: string, body: T.PackTaskRequest): Promise<T.PackTaskDetail> { return this.http.post(`${V1}/packs/${id(key)}/tasks`, body); }
  updatePackTask(key: string, taskId: string, body: T.PackTaskRequest): Promise<T.PackTaskDetail> { return this.http.json('PUT', `${V1}/packs/${id(key)}/tasks/${id(taskId)}`, { body }); }
  copyPackTask(key: string, taskId: string, body: T.PackTaskCopyRequest): Promise<T.PackTaskDetail> { return this.http.post(`${V1}/packs/${id(key)}/tasks/${id(taskId)}/copy`, body); }
  removePackTask(key: string, taskId: string, packHash: string, deleteFiles: boolean): Promise<void> { return this.http.json('DELETE', `${V1}/packs/${id(key)}/tasks/${id(taskId)}`, { query: { packHash, deleteFiles } }); }
  /** Tries a pack or a task without storing it. No command is started. */
  checkPack(body: T.PackCheckRequest, signal?: AbortSignal): Promise<T.PackCheckResponse> { return this.http.json('POST', `${V1}/packs/check`, { body, signal }); }
  validateProfile(body: T.ProfileRequest): Promise<T.ValidationResponse> { return this.http.post(`${V1}/profiles/validate`, body); }
  resolveProfile(body: T.ProfileResolveRequest, signal?: AbortSignal): Promise<T.ProfileResolveResponse> { return this.http.post(`${V1}/profiles/resolve`, body, { signal }); }

  planRun(body: T.RunRequest, signal?: AbortSignal): Promise<T.RunPlanResponse> { return this.http.post(`${V1}/runs/plan`, body, { signal }); }
  startRun(body: T.RunRequest, tenantId?: string | null): Promise<T.Run> { return this.http.post(`${V1}/runs`, body, { query: this.scoped('runs', undefined, tenantId) }); }
  updateRun(key: string, body: T.RunUpdateRequest): Promise<T.Run> { return this.http.json('PATCH', `${V1}/runs/${id(key)}`, { body }); }
  /** What started a run, to change it before another one. */
  runRequest(key: string, signal?: AbortSignal): Promise<T.RunRequest> { return this.http.get(`${V1}/runs/${id(key)}/request`, undefined, signal); }
  runAction(key: string, action: RunAction): Promise<T.Run> { return this.http.post(`${V1}/runs/${id(key)}/${action}`); }
  cloneRun(key: string, body: T.RunCloneRequest): Promise<T.Run> { return this.http.post(`${V1}/runs/${id(key)}/clone`, body); }
  replayRun(key: string, body: T.RunReplayRequest): Promise<T.Run> { return this.http.post(`${V1}/runs/${id(key)}/replay`, body); }
  pinRun(key: string, pinned: boolean): Promise<T.Run> { return this.http.json(pinned ? 'POST' : 'DELETE', `${V1}/runs/${id(key)}/pin`); }
  publishingStatus(signal?: AbortSignal): Promise<T.PublishingStatusResponse> { return this.http.get(`${V1}/publishing/status`, undefined, signal); }
  publishRun(key: string, body: T.PublishRunToSaaSRequest = {}): Promise<T.PublishRunToSaaSResponse> { return this.http.post(`${V1}/runs/${id(key)}/publish`, body); }
  runList<K extends keyof RunLists>(key: string, kind: K, query?: Query, signal?: AbortSignal): Promise<T.Page<RunLists[K]>> { return this.http.get(`${V1}/runs/${id(key)}/${kind}`, query, signal); }
  runReport(key: string, signal?: AbortSignal): Promise<Record<string, unknown>> { return this.http.get(`${V1}/runs/${id(key)}/report`, undefined, signal); }
  runPerformance(key: string, signal?: AbortSignal): Promise<T.RunPerformance> { return this.http.get(`${V1}/runs/${id(key)}/performance/overview`, undefined, signal); }
  runUsage(key: string, signal?: AbortSignal): Promise<T.RunUsage> { return this.http.get(`${V1}/runs/${id(key)}/usage`, undefined, signal); }
  case(key: string, signal?: AbortSignal): Promise<T.RunCase> { return this.http.get(`${V1}/cases/${id(key)}`, undefined, signal); }
  trial(key: string, signal?: AbortSignal): Promise<T.Trial> { return this.http.get(`${V1}/trials/${id(key)}`, undefined, signal); }
  timeline(key: string, query?: Query, signal?: AbortSignal): Promise<T.Page<T.TimelineItem>> { return this.http.get(`${V1}/trials/${id(key)}/timeline`, query, signal); }
  payload(key: string, signal?: AbortSignal): Promise<T.Payload> { return this.http.get(`${V1}/payloads/${id(key)}`, undefined, signal); }
  payloadContent(key: string, signal?: AbortSignal): Promise<Blob> { return this.http.blob(`${V1}/payloads/${id(key)}/content`, { signal }); }

  importReport(file: Blob, name: string, tenantId?: string | null): Promise<T.Job> { return this.http.json('POST', `${V1}/imports`, { raw: new Blob([file], { type: 'application/json' }), query: this.scoped('imports', { name }, tenantId) }); }
  exportRuns(body: T.ExportRequest): Promise<T.Job> { return this.http.post(`${V1}/exports`, body); }
  exportContent(jobId: string): Promise<Blob> { return this.http.blob(`${V1}/exports/${id(jobId)}/content`); }
  comparisonContent(key: string, format: T.ExportFormat): Promise<Blob> { return this.http.blob(`${V1}/comparisons/${id(key)}/content`, { query: { format } }); }
  jobAction(key: string, action: 'cancel' | 'retry'): Promise<T.Job> { return this.http.post(`${V1}/jobs/${id(key)}/${action}`); }

  runnerEnrollments(query?: Query, signal?: AbortSignal): Promise<T.Page<T.RunnerEnrollment>> { return this.http.get(`${V1}/runner-enrollments`, { ...this.scoped('runners'), ...query }, signal); }
  runnerEvents(key: string, query?: Query, signal?: AbortSignal): Promise<T.Page<T.RunnerEvent>> { return this.http.get(`${V1}/runners/${id(key)}/events`, query, signal); }
  enrollRunner(body: T.RunnerEnrollmentRequest, tenantId?: string | null): Promise<T.RunnerEnrollmentResponse> { return this.http.post(`${V1}/runner-enrollments`, body, { query: this.scoped('runners', undefined, tenantId) }); }
  revokeRunner(key: string): Promise<T.Runner> { return this.http.post(`${V1}/runners/${id(key)}/revoke`); }

  historySummary(query: Query, signal?: AbortSignal): Promise<T.RequestHistorySummary> { return this.http.get(`${V1}/request-history/summary`, query, signal); }
  deleteHistory(query: Query): Promise<T.DeletedResponse> { return this.http.json('DELETE', `${V1}/request-history`, { query: this.scoped('request-history', query) }); }

  openApi(signal?: AbortSignal): Promise<Record<string, unknown>> { return this.http.get('/openapi.json', undefined, signal); }
  /** Links to Grafana and other tools, written by the container at start. */
  siteConfig(signal?: AbortSignal): Promise<unknown> { return this.http.get('/config.json', undefined, signal); }
}

/** Read every page of a list, up to `limit` records. For data a chart needs as a whole. */
export async function readAll<R>(load: (query: Query) => Promise<T.Page<R>>, limit: number): Promise<{ objects: R[]; total: number }> {
  const objects: R[] = [];
  let total = 0;
  for (let skip = 0; skip < limit; skip += 1000) {
    const page = await load({ maxResults: Math.min(1000, limit - skip), skip });
    objects.push(...page.objects);
    total = page.totalRecords;
    if (page.endOfResults || page.objects.length === 0) break;
  }
  return { objects, total };
}
