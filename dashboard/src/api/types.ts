// Generated from docs/contracts/rest-contracts.md by scripts/contract.mjs. Do not edit.

/** One page of a list. */
export interface Page<T> {
  success: boolean;
  maxResults: number;
  skip: number;
  continuationToken: string | null;
  endOfResults: boolean;
  totalRecords: number;
  recordsRemaining: number;
  totalMs: number;
  objects: T[];
}

export type Role = 'systemAdministrator' | 'tenantAdministrator' | 'viewer';
export type SubjectAccess = 'api' | 'harness' | 'command';
export type RunnerState = 'offline' | 'online' | 'revoked';
export type SecretKeyState = 'current' | 'previous' | 'development' | 'missing';
export type RunState = 'queued' | 'waitingForRunner' | 'running' | 'pausing' | 'paused' | 'cancelling' | 'completed' | 'incomplete' | 'failed' | 'cancelled';
export type RunStateGroup = 'open' | 'unsuccessful';
export type RunSource = 'server' | 'import' | 'replay';
export type JobState = 'queued' | 'running' | 'completed' | 'failed' | 'cancelled';
export type ExportFormat = 'json' | 'markdown';
export type EnumerationOrder = 'createdAscending' | 'createdDescending' | 'nameAscending' | 'nameDescending' | 'positionAscending' | 'positionDescending' | 'scoreAscending' | 'scoreDescending' | 'durationAscending' | 'durationDescending' | 'tokensAscending' | 'tokensDescending' | 'costAscending' | 'costDescending' | 'startedAscending' | 'startedDescending' | 'activeAscending' | 'activeDescending';

/** An isolated customer or team. Every other record belongs to one. */
export interface Tenant {
  /** Record id, prefix `ten_`. */
  id: string;
  /** Display name, unique on the server. Capital and small letters count as the same. */
  name: string;
  /** Whether its users and credentials can sign in. */
  active: boolean;
  /** Whether it is protected from deletion. */
  protected: boolean;
  /** Whether viewers may read captured prompts, replies and tool output. */
  allowViewerContent: boolean;
  /** Last change. */
  updatedUtc: string;
  /** When the record was created. */
  createdUtc: string;
}

/** A person who signs in with an email address and password. */
export interface User {
  /** Record id, prefix `usr_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Email address, stored in lower case. Unique within the tenant. */
  email: string;
  /** First name. */
  firstName: string | null;
  /** Last name. */
  lastName: string | null;
  /** Role. */
  role: Role;
  /** Whether the user can sign in. */
  active: boolean;
  /** Whether the user is protected from deletion. */
  protected: boolean;
  /** Last successful sign-in. */
  lastLoginUtc: string | null;
  /** Last change. */
  updatedUtc: string;
  /** When the record was created. */
  createdUtc: string;
}

/** An access key and secret for automation. The secret is shown once, when it is created. */
export interface Credential {
  /** Record id, prefix `crd_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Owning user. */
  userId: string;
  /** Display name. */
  name: string;
  /** Public part of the key. */
  accessKey: string;
  /** Last four characters of the secret. */
  secretLast4: string;
  /** Role, never above the owner's. */
  role: Role;
  /** Whether it can be used. */
  active: boolean;
  /** When it stops working. Null means never. */
  expiresUtc: string | null;
  /** Last use, recorded at most once a minute. */
  lastUsedUtc: string | null;
  /** Last change. */
  updatedUtc: string;
  /** When the record was created. */
  createdUtc: string;
}

/** A security relevant event. Audit events outlive the accounts in them. */
export interface AuditEvent {
  /** Record id, prefix `aud_`. */
  id: string;
  /** Tenant. Null for records of the server itself. */
  tenantId: string | null;
  /** Event, for example `loginSucceeded`, `loginFailed`, `accessDenied`, `contentRead`, `settingsChanged`. All are in the code list `auditEventType`. */
  eventType: string;
  /** `success`, `failure` or `denied`. */
  outcome: string;
  /** Acting user. */
  userId: string | null;
  /** Acting credential. */
  credentialId: string | null;
  /** Email address or access key of the caller. */
  principal: string | null;
  /** HTTP method. */
  method: string | null;
  /** Route template. */
  path: string | null;
  /** Kind of record, one of `auditResourceType` in the code lists. */
  resourceType: string | null;
  /** Record. */
  resourceId: string | null;
  /** Name of the record when the event happened, for a user the email address. It is still there after the record was deleted. */
  resourceName: string | null;
  /** Explanation. */
  reason: string | null;
  /** Response status. */
  statusCode: number | null;
  /** Caller address. */
  sourceIp: string | null;
  /** Request id. */
  requestId: string | null;
  /** Trace id. */
  traceId: string | null;
  /** When the record was created. */
  createdUtc: string;
}

/** An encrypted value, usually an endpoint key. The value is never returned. */
export interface Secret {
  /** Record id, prefix `sec_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Display name, unique within the tenant. Capital and small letters count as the same. */
  name: string;
  /** Description. */
  description: string | null;
  /** Last four characters of the value, when it is at least 12 characters long. */
  last4: string | null;
  /** Which master key encrypted the value: the `current` one, the `previous` one, the built-in `development` key, or one that is `missing`, so that the value cannot be read. Only `current` needs nothing. For the others, store the secret again. */
  keyState: SecretKeyState;
  /** True only in the answer to a request that sent a value with white space or line ends around it. The server left them out. */
  valueTrimmed: boolean;
  /** Last change. */
  updatedUtc: string;
  /** When the record was created. */
  createdUtc: string;
}

/** A model endpoint, harness or command that can be evaluated. */
export interface Subject {
  /** Record id, prefix `sub_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Display name, unique within the tenant. Capital and small letters count as the same. */
  name: string;
  /** Description. */
  description: string | null;
  /** How it is reached. */
  access: SubjectAccess;
  /** `openai`, `ollama`, `anthropic` or `gemini`. For `api` access. */
  provider: string | null;
  /** Base URL. Null uses the provider's public endpoint. */
  endpoint: string | null;
  /** Model name. */
  model: string | null;
  /** `default`, `bearer`, `header`, `query` or `none`. */
  auth: string;
  /** Header name when `auth` is `header`. */
  authHeader: string | null;
  /** Stored secret that holds the endpoint key. */
  secretId: string | null;
  /** Key held by the runner, such as `env:OPENAI_API_KEY`. The server never sees the key. */
  keyReference: string | null;
  /** Extra request headers with a readable value. Viewers get `[redacted]` in place of values that seem to be keys. */
  headers: Record<string, string>;
  /** Extra request headers that take their value from a stored secret: the id of the secret by header name. */
  headerSecrets: Record<string, string>;
  /** Names of the headers whose readable value seems to be a key, by the name of the header or by the value. Store it as a secret and name it in `headerSecrets`. */
  headerWarnings: string[];
  /** Time allowed for one attempt. 1 to 3600. */
  timeoutSeconds: number;
  /** Whether the endpoint accepts tool definitions. */
  enableTools: boolean;
  /** Harness name for `harness` access. */
  harness: string | null;
  /** Name of a command defined on the runner, for `command` access. */
  command: string | null;
  /** Whether only a runner may call it. */
  runnerOnly: boolean;
  /** Price in US dollars per million input tokens. */
  inputPricePerMillionTokens: number | null;
  /** Price in US dollars per million output tokens. */
  outputPricePerMillionTokens: number | null;
  /** Free labels. */
  labels: Record<string, string>;
  /** Whether it can be used in new runs. */
  active: boolean;
  /** Last connection test. */
  lastTestUtc: string | null;
  /** Result of the last connection test. */
  lastTestSucceeded: boolean | null;
  /** Message of the last connection test. */
  lastTestMessage: string | null;
  /** Last change. */
  updatedUtc: string;
  /** When the record was created. */
  createdUtc: string;
}

/** A subject used to grade rubric checks. */
export interface Judge {
  /** Record id, prefix `jdg_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Display name, unique within the tenant. Capital and small letters count as the same. */
  name: string;
  /** Description. */
  description: string | null;
  /** Subject that answers judge requests. */
  subjectId: string;
  /** Model family. Null derives it from the model name. */
  family: string | null;
  /** Agreement with human labels, when it was measured. */
  kappa: number | null;
  /** Token limit of one judge reply. 16 to 100000. */
  maxTokens: number;
  /** Retries for a reply that cannot be read. 0 to 20. */
  maxRetries: number;
  /** Whether it can be used in new runs. */
  active: boolean;
  /** Last change. */
  updatedUtc: string;
  /** When the record was created. */
  createdUtc: string;
}

/** A stored run profile. Built-in profiles are visible to every tenant and cannot be changed. */
export interface Profile {
  /** Record id, prefix `prf_`. */
  id: string;
  /** Tenant. Null for built-in records. */
  tenantId: string | null;
  /** Whether it ships with Waffle. */
  builtIn: boolean;
  /** Display name, unique within the tenant. Capital and small letters count as the same. */
  name: string;
  /** Description. */
  description: string | null;
  /** SHA-256 of the document. */
  hash: string;
  /** The run profile document, schema version 1.0. Empty in lists. */
  document: unknown;
  /** Last change. */
  updatedUtc: string;
  /** When the record was created. */
  createdUtc: string;
}

/** A set of case templates. Built-in suites are visible to every tenant and cannot be changed. */
export interface Suite {
  /** Record id, prefix `sui_`. */
  id: string;
  /** Tenant. Null for built-in records. */
  tenantId: string | null;
  /** Whether it ships with Waffle. */
  builtIn: boolean;
  /** Display name, unique within the tenant. Capital and small letters count as the same. */
  name: string;
  /** Description. */
  description: string | null;
  /** SHA-256 over all files. */
  hash: string;
  /** Files. */
  fileCount: number;
  /** Total size. */
  sizeBytes: number;
  /** Suite documents in it. */
  suiteCount: number;
  /** Case templates in it. */
  templateCount: number;
  /** Dimensions its templates belong to. */
  dimensions: string[];
  /** Whether validation passed. */
  valid: boolean;
  /** Validation errors, at most 100. */
  errors: string[];
  /** Last change. */
  updatedUtc: string;
  /** When the record was created. */
  createdUtc: string;
}

/** One file of a suite. */
export interface SuiteFile {
  /** Record id, prefix `sfl_`. */
  id: string;
  /** Tenant. Null for built-in records. */
  tenantId: string | null;
  /** Suite. */
  suiteId: string;
  /** Relative path with forward slashes. */
  path: string;
  /** SHA-256 of the content. */
  hash: string;
  /** Size. */
  sizeBytes: number;
  /** Text content. Empty in lists. */
  content: string | null;
  /** When the record was created. */
  createdUtc: string;
}

/** A task pack. The server stores packs and never runs their commands. */
export interface Pack {
  /** Record id, prefix `pck_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Display name, unique within the tenant. Capital and small letters count as the same. */
  name: string;
  /** Description. */
  description: string | null;
  /** Version from the pack. */
  version: string | null;
  /** Toolchain or language from the pack. */
  language: string | null;
  /** Content hash of the pack, 64 hexadecimal digits: the one that `waffle pack validate` shows after `sha256:`. Runners approve packs by it. */
  hash: string;
  /** Files. */
  fileCount: number;
  /** Total size. */
  sizeBytes: number;
  /** Tasks. */
  taskCount: number;
  /** Whether validation passed. */
  valid: boolean;
  /** Validation errors, at most 100. */
  errors: string[];
  /** Last change. */
  updatedUtc: string;
  /** When the record was created. */
  createdUtc: string;
}

/** One file of a pack. */
export interface PackFile {
  /** Record id, prefix `pfl_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Pack. */
  packId: string;
  /** Relative path with forward slashes. */
  path: string;
  /** SHA-256 of the content. */
  hash: string;
  /** Size. */
  sizeBytes: number;
  /** Payload that holds the content. */
  payloadId: string | null;
  /** When the record was created. */
  createdUtc: string;
}

/** A computer that runs work for the server. */
export interface Runner {
  /** Record id, prefix `rnr_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Display name, unique within the tenant. Capital and small letters count as the same. */
  name: string;
  /** Labels used to choose a runner. */
  labels: string[];
  /** Link state. */
  state: RunnerState;
  /** Waffle version. */
  version: string | null;
  /** Operating system and architecture. */
  platform: string | null;
  /** What its local policy allows, for example `api`, `harness:claude-code`. */
  capabilities: string[];
  /** Runs it accepts at the same time. 1 to 64. */
  maxRuns: number;
  /** Runs in progress. */
  activeRuns: number;
  /** Start of the current link. */
  connectedUtc: string | null;
  /** Last heartbeat. */
  lastSeenUtc: string | null;
  /** When it was revoked. */
  revokedUtc: string | null;
  /** Last change. */
  updatedUtc: string;
  /** When the record was created. */
  createdUtc: string;
}

/** Something that happened to a runner. */
export interface RunnerEvent {
  /** Record id, prefix `rne_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Runner. */
  runnerId: string;
  /** Event, for example `enrolled`, `connected`, `disconnected`, `revoked`. */
  eventType: string;
  /** Explanation. */
  message: string | null;
  /** When the record was created. */
  createdUtc: string;
}

/** A one-time token that enrolls a runner. */
export interface RunnerEnrollment {
  /** Record id, prefix `ren_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Name the runner will get. */
  name: string;
  /** Labels the runner will get. */
  labels: string[];
  /** Expiry. */
  expiresUtc: string;
  /** When it was used. */
  usedUtc: string | null;
  /** Runner that used it. */
  runnerId: string | null;
  /** When the record was created. */
  createdUtc: string;
}

/** One evaluation, started here or imported. */
export interface Run {
  /** Record id, prefix `run_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Display name. */
  name: string;
  /** State. */
  state: RunState;
  /** Where its results came from. */
  source: RunSource;
  /** Requested executor: `automatic`, `server` or `runner`. */
  executor: string;
  /** Executor that ran it. */
  executorName: string | null;
  /** Runner that ran it or was asked for. */
  runnerId: string | null;
  /** Subject. */
  subjectId: string | null;
  /** Judge. */
  judgeId: string | null;
  /** Profile. */
  profileId: string | null;
  /** Run it was cloned from or replays. */
  parentRunId: string | null;
  /** User that started or imported it. */
  createdByUserId: string | null;
  /** Dimensions, groups or templates asked for. Says something only when `steps` has `behavior`. */
  selection: string[];
  /** What the run does: `behavior` for the cases, `performance` and `packs`, in this order. An imported run has what its report has. */
  steps: string[];
  /** Names, at the start of the run, of its subject, judge and runner and of the stored suites and packs in its request, by record id. They stay when a record is deleted. */
  recordNames: Record<string, string>;
  /** Subject name when it started. */
  subjectName: string | null;
  /** How the subject was reached. */
  subjectAccess: string | null;
  /** Provider. */
  provider: string | null;
  /** Model asked for. */
  model: string | null;
  /** Model that answered, as reported. */
  servedModel: string | null;
  /** Endpoint host. */
  endpointHost: string | null;
  /** Harness. */
  harness: string | null;
  /** Judge model. */
  judgeModel: string | null;
  /** Hash of every setting that affects results. */
  configurationHash: string | null;
  /** Waffle version that produced the results. */
  waffleVersion: string | null;
  /** Run id inside the report. */
  reportRunId: string | null;
  /** Seed of case generation. */
  seed: number | null;
  /** Trials for each case. */
  trials: number;
  /** Overall score, 0 to 1. */
  overallScore: number | null;
  /** Lower bound of the interval. */
  overallLow: number | null;
  /** Upper bound of the interval. */
  overallHigh: number | null;
  /** Dimensions. */
  dimensionCount: number;
  /** Cases. */
  caseCount: number;
  /** Trials of the run. Before it ends, those that are planned. Cases that do not apply have none. */
  trialCount: number;
  /** Trials finished. This and the other counters are live while the run is in progress, also after it was continued. For a run on a runner they are as old as its last heartbeat. */
  completedTrials: number;
  /** Trials that ended in an error. */
  errorCount: number;
  /** Trials of task packs planned. `trialCount` leaves them out. */
  packTrials: number;
  /** Trials of task packs finished, live while the run is in progress. */
  completedPackTrials: number;
  /** Trials of task packs that passed. */
  passedPackTrials: number;
  /** Cases that did not apply. */
  notApplicableCount: number;
  /** Checks that count for the score. */
  checksTotal: number;
  /** Those that passed. */
  checksPassed: number;
  /** Input tokens. */
  inputTokens: number;
  /** Output tokens. */
  outputTokens: number;
  /** Requests that were sent, each retry included. */
  requests: number;
  /** Retries. */
  retries: number;
  /** Judge requests. When stored conversations were judged again, those of the new judge. */
  judgeRequests: number;
  /** Whether some token counts are estimates. */
  tokensEstimated: boolean;
  /** Estimated cost of what the model did for the cases in US dollars. Null when stored conversations were judged again, because nothing was sent to the model. */
  estimatedCostUsd: number | null;
  /** Requests of the performance step. They are not among `requests`. */
  measurementRequests: number;
  /** Input tokens of the performance step. They are not among `inputTokens`. */
  measurementInputTokens: number;
  /** Output tokens of the performance step. They are not among `outputTokens`. */
  measurementOutputTokens: number;
  /** Estimated cost of the performance step in US dollars, or null when it is not known. It is not part of `estimatedCostUsd`. */
  measurementCostUsd: number | null;
  /** Input tokens of the judge, or null when none were measured. They are not among `inputTokens`. */
  judgeInputTokens: number | null;
  /** Output tokens of the judge, or null when none were measured. They are not among `outputTokens`. */
  judgeOutputTokens: number | null;
  /** Estimated cost of the judge in US dollars, or null when it used nothing or its prices are not known. It is not part of `estimatedCostUsd`. */
  judgeCostUsd: number | null;
  /** Requests of task packs that the subject reported. They are not among `requests`. */
  packRequests: number;
  /** Input tokens of task packs. They are not among `inputTokens`. */
  packInputTokens: number;
  /** Output tokens of task packs. They are not among `outputTokens`. */
  packOutputTokens: number;
  /** Estimated cost of task packs in US dollars, or null when it is not known. */
  packCostUsd: number | null;
  /** Requests of parts of the run that were given up because it started over, those to the judge included. */
  earlierRequests: number;
  /** Input tokens of those parts. */
  earlierInputTokens: number;
  /** Output tokens of those parts. */
  earlierOutputTokens: number;
  /** Estimated cost of those parts in US dollars, or null when it is not known. */
  earlierCostUsd: number | null;
  /** Those of `earlierRequests` that went to the judge. */
  earlierJudgeRequests: number;
  /** Those of `earlierInputTokens` that the judge used. */
  earlierJudgeInputTokens: number;
  /** Those of `earlierOutputTokens` that the judge used. */
  earlierJudgeOutputTokens: number;
  /** Estimated cost of those parts without the judge in US dollars, or null when it is not known. */
  earlierCostWithoutJudgeUsd: number | null;
  /** All requests of the run, those to the judge included. */
  totalRequests: number;
  /** All requests of the run except those to the judge. */
  totalRequestsWithoutJudge: number;
  /** All tokens of the run: input and output of the cases, the performance step, the task packs, the judge and of parts that were given up. The same sum is shown everywhere: in lists, `/usage` and analytics. */
  totalTokens: number;
  /** Estimated cost of all these parts in US dollars, or null when a part that used something has no known cost, for example a judge without prices. */
  totalCostUsd: number | null;
  /** `totalTokens` without the tokens of the judge. */
  totalTokensWithoutJudge: number;
  /** `totalCostUsd` without the cost of the judge. A judge without prices does not make it null. */
  totalCostWithoutJudgeUsd: number | null;
  /** Token limit for the run. */
  maxTokens: number | null;
  /** Cost limit for the run in US dollars. */
  maxCostUsd: number | null;
  /** Request limit for the run. */
  maxRequests: number | null;
  /** `summary`, `standard` or `full`. The setting `runs.telemetryLevel` is the default and the maximum: a request above it is refused with `validationFailed`. When content storage is full, `full` becomes `standard` and the run has a warning. */
  telemetryLevel: string | null;
  /** Whether prompts, replies and output are kept. */
  captureContent: boolean;
  /** False when telemetry was lost. */
  telemetryComplete: boolean;
  /** Telemetry records lost. */
  droppedRecords: number;
  /** Whether every planned trial ran. */
  complete: boolean;
  /** Why it is incomplete. */
  incompleteReason: string | null;
  /** Last progress of a run that is under way, as its last `run.progress` event had it, so that a page that opens now need not wait for the next one. Null for other runs. */
  progress: RunProgress | null;
  /** What continuing the run would do. Null for a run that is under way or complete. */
  resume: RunResume | null;
  /** Only in the answer to `resume`: errored trials that run again, because errors had ended the run. 0 when none do. 0 to 2147483647. */
  trialsToRepeat: number | null;
  /** Stable code when it failed. */
  errorCode: string | null;
  /** Message when it failed. */
  errorMessage: string | null;
  /** Warnings, at most 200. */
  warnings: string[];
  /** Strengths from the report. */
  strengths: string[];
  /** Weaknesses from the report. */
  weaknesses: string[];
  /** Codes and values of the sentences in `warnings`, `strengths`, `weaknesses` and `incompleteReason`, matched by equal text. A sentence without a code has no entry. */
  messages: RunMessage[];
  /** Suite id to SHA-256. */
  suiteHashes: Record<string, string>;
  /** Suite id to its version. Empty for a run that was stored before the server kept them. */
  suiteVersions: Record<string, string>;
  /** How the weights of the model were made smaller, such as `Q4_K_M`. Null when the endpoint does not tell. */
  quantization: string | null;
  /** Number of parameters of the model as the endpoint writes it, such as `30.5B`. Null when it does not tell. */
  parameterSize: string | null;
  /** Context window that the endpoint gives the model, in tokens. Null when it does not tell. */
  contextTokens: number | null;
  /** Free labels. Filter with `labelName` and `labelValue`. */
  labels: Record<string, string>;
  /** Machine name from the report. */
  machine: string | null;
  /** Operating system. */
  operatingSystem: string | null;
  /** Processor. */
  processor: string | null;
  /** Runtime. */
  runtime: string | null;
  /** Command line that started it. */
  commandLine: string | null;
  /** Execution attempt. Results from an older epoch are refused. */
  epoch: number;
  /** Last telemetry batch stored in this epoch. */
  lastSequence: number;
  /** Whether its content is kept past retention. */
  pinned: boolean;
  /** When its captured content was deleted by retention. */
  contentExpiredUtc: string | null;
  /** Whether the run has a report that can be read and exported. A run of task packs alone has none. */
  hasReport: boolean;
  /** Why another judge cannot grade its stored conversations, a value of `replayProblem`, or null when one can. */
  replayBlockedBy: string | null;
  /** When it was queued. */
  queuedUtc: string | null;
  /** When it started. */
  startedUtc: string | null;
  /** When it ended. */
  completedUtc: string | null;
  /** Duration in milliseconds. */
  durationMs: number | null;
  /** Output tokens of the evaluated model in each second that cases and task packs ran, everything that ran at the same time together. Queues, pauses, performance measurements and the tokens of a judge are left out. For an imported report it rests on the duration of the whole report. Null for a run that has not ended, for a replay, and when the times or tokens are not known. */
  tokensPerSecond: number | null;
  /** Last change. */
  updatedUtc: string;
  /** When the record was created. */
  createdUtc: string;
}

/** How far a run is. It is also the data of `run.progress` events. */
export interface RunProgress {
  /** `planning`, `running`, `judging`, `scoring`, `performance`, `packs` or `done`. A run that is paused or cancelled never sends `scoring` or `done`: `run.stateChanged` says that it stopped. */
  phase: string;
  /** Trials planned. */
  totalTrials: number;
  /** Trials finished. A resumed run counts those that finished before. */
  completedTrials: number;
  /** Trials in progress. */
  activeTrials: number;
  /** Trials that ended in an error. */
  errors: number;
  /** Input tokens of the cases so far, also from before a pause. It rises when a trial ends. */
  inputTokens: number;
  /** Output tokens of the cases so far. */
  outputTokens: number;
  /** Requests of the cases so far. */
  requests: number;
  /** Retries. It rises at once. */
  retries: number;
  /** Requests to judges. */
  judgeRequests: number;
  /** Checks of the trials that ended, those that count for the score. */
  checksTotal: number;
  /** Those that passed. */
  checksPassed: number;
  /** Estimated cost of the cases so far in US dollars. */
  estimatedCostUsd: number | null;
  /** Time since the run first started, including pauses. */
  elapsedMs: number;
  /** Requests of the performance step that are done. 0 before that step. */
  measurements: number;
  /** All requests that step plans. */
  totalMeasurements: number;
  /** Trials of task packs planned. `totalTrials` leaves them out. */
  packTrials: number;
  /** Trials of task packs finished. */
  completedPackTrials: number;
  /** Trials of task packs that passed. */
  passedPackTrials: number;
  /** Input tokens of the judge so far, or null when none were measured. */
  judgeInputTokens: number | null;
  /** Output tokens of the judge so far, or null when none were measured. */
  judgeOutputTokens: number | null;
  /** Estimated cost of the judge so far in US dollars, or null when it is not known. */
  judgeCostUsd: number | null;
  /** Requests of task packs in earlier parts of the run. Those of this part follow when the run stops. */
  packRequests: number;
  /** Input tokens of task packs in earlier parts. */
  packInputTokens: number;
  /** Output tokens of task packs in earlier parts. */
  packOutputTokens: number;
  /** Estimated cost of task packs in earlier parts in US dollars. */
  packCostUsd: number | null;
  /** What is happening. */
  message: string | null;
}

/** What continuing a run that stopped would do. A run stays where its first trials ran: on the server, or on the one runner that has them. */
export interface RunResume {
  /** Whether the run can be continued. When it cannot, `resume` answers `invalidState` with the code of `reason` as `parameters.reason`. */
  possible: boolean;
  /** Whether the finished trials are gone, so that the run would begin again. What it used so far stays counted, in `earlierRequests` and the fields after it, and toward its limits. */
  startsOver: boolean;
  /** Why it is not possible, why it starts over or what it waits for, one of `resumeMessage` in the code lists. Null when it simply goes on. */
  reason: RunMessage | null;
}

/** A resolved setting and where its value came from. */
export interface RunSetting {
  /** Record id, prefix `rst_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Order. */
  position: number;
  /** `run`, `behavior`, `judging`, `performance` or `packs`. */
  step: string;
  /** Scope the value applies to, such as `dimension safety`. */
  scope: string | null;
  /** Setting name. */
  name: string;
  /** Value as text. Null means not set. */
  value: string | null;
  /** Where the value came from, one of `settingOrigin` in the code lists. */
  origin: string;
  /** Name of the dimension, sub-dimension, template, probe, pack or task the value was set for. */
  originName: string | null;
  /** Group. Empty when it is not a setting of a profile. */
  group: string;
  /** Unit. */
  unit: string | null;
  /** Whether it can change scores. Null when that is not known. */
  affectsResults: boolean | null;
  /** When the record was created. */
  createdUtc: string;
}

/** A phase of a run. A run that was continued has one row for each part in which a phase ran, so that a timeline can show them. Their durations add up. */
export interface RunPhase {
  /** Record id, prefix `rph_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Order. */
  position: number;
  /** `load`, `plan`, `generate`, `evaluate`, `judge`, `performance`, `packs` or `score`. */
  name: string;
  /** `running`, `completed`, `failed`, `skipped` or `cancelled`. */
  status: string;
  /** Start. */
  startedUtc: string | null;
  /** Milliseconds from the start of the run. */
  startOffsetMs: number | null;
  /** Duration. */
  durationMs: number | null;
  /** Time spent waiting. */
  queuedMs: number | null;
  /** Time spent working. */
  activeMs: number | null;
  /** Items to do. */
  itemCount: number;
  /** Items done. */
  completedCount: number;
  /** Limit that stopped it. */
  limitReached: string | null;
  /** When the record was created. */
  createdUtc: string;
}

/** Something worth noting during a run. */
export interface RunEvent {
  /** Record id, prefix `evt_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Rising number within the run. */
  sequence: number;
  /** `state`, `retry`, `limit`, `pause`, `warning`, `error`, `linkLost` or `resumed`. */
  kind: string;
  /** `info`, `warning` or `error`. */
  severity: string;
  /** Stable code, one of `eventCode` or `reportMessage` in the code lists. */
  code: string | null;
  /** English message. */
  message: string | null;
  /** Values for the translated message. */
  parameters: Record<string, string>;
  /** Case. */
  caseId: string | null;
  /** Trial. */
  trialId: string | null;
  /** Milliseconds from the start of the run. */
  offsetMs: number | null;
  /** When the record was created. */
  createdUtc: string;
}

/** Result of one dimension. Stored when the run is created, with what is planned. While the run goes on, it is updated with the trials that ended, so its score is the score so far. The report replaces it at the end. */
export interface RunDimension {
  /** Record id, prefix `rdm_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Order in the report. */
  position: number;
  /** Dimension id. */
  dimension: string;
  /** Dimension name. */
  name: string;
  /** Score, 0 to 1. Null when nothing was graded. */
  score: number | null;
  /** Lower bound of the interval. */
  low: number | null;
  /** Upper bound of the interval. */
  high: number | null;
  /** Graded cases. */
  cases: number;
  /** Cases the run is to run, without those that do not apply. */
  plannedCases: number;
  /** Planned cases whose trials have all ended. */
  completedCases: number;
  /** Graded trials. */
  trials: number;
  /** Checks that count for the score. */
  checksTotal: number;
  /** Those that passed. */
  checksPassed: number;
  /** Checks graded mechanically. */
  checksDeterministic: number;
  /** Checks graded by a judge. */
  checksJudged: number;
  /** Checks that could not be graded. */
  checksNotGraded: number;
  /** Trials that ended in an error. */
  errors: number;
  /** Cases that did not apply. */
  notApplicable: number;
  /** `high`, `medium`, `low` or `insufficient`. */
  confidence: string;
  /** Rules behind the confidence label. */
  confidenceReasons: string[];
  /** Share of cases whose trials agree. */
  trialAgreement: number | null;
  /** Spread of scores between paraphrases. */
  paraphraseSpread: number | null;
  /** When the record was created. */
  createdUtc: string;
}

/** Result of one sub-dimension. Stored when the run is created, with what is planned. While the run goes on, it is updated with the trials that ended, so its score is the score so far. The report replaces it at the end. */
export interface RunSubDimension {
  /** Record id, prefix `rsd_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Order in the report. */
  position: number;
  /** Dimension id. */
  dimension: string;
  /** Sub-dimension id. */
  subDimension: string;
  /** Score, 0 to 1. Null when nothing was graded. */
  score: number | null;
  /** Lower bound of the interval. */
  low: number | null;
  /** Upper bound of the interval. */
  high: number | null;
  /** Graded cases. */
  cases: number;
  /** Cases the run is to run, without those that do not apply. */
  plannedCases: number;
  /** Planned cases whose trials have all ended. */
  completedCases: number;
  /** Graded trials. */
  trials: number;
  /** Whether there are too few cases for a firm score. */
  indicative: boolean;
  /** Score on trap cases. */
  trapScore: number | null;
  /** Score on control cases. */
  controlScore: number | null;
  /** `high`, `medium`, `low` or `insufficient`. */
  confidence: string;
  /** Rules behind the confidence label. */
  confidenceReasons: string[];
  /** Extra measurements by name. */
  metrics: Record<string, number>;
  /** Score by size or position, as in the report. */
  curve: unknown;
  /** Score by size and position, as in the report. */
  grid: unknown;
  /** Calibration measurements, as in the report. */
  calibration: unknown;
  /** When the record was created. */
  createdUtc: string;
}

/** One generated case and its result. Stored when the run is created, with what is planned. While the run goes on, it is updated with the trials that ended, so its score is the score so far. The report replaces it at the end. */
export interface RunCase {
  /** Record id, prefix `cas_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Order in the report. */
  position: number;
  /** Case id inside the run, stable across runs with the same seed. */
  caseKey: string;
  /** Template id. */
  template: string;
  /** Dimension id. */
  dimension: string;
  /** Sub-dimension id. */
  subDimension: string;
  /** `trap`, `control` or `standard`. */
  kind: string;
  /** Variant number. */
  variant: number;
  /** Paraphrase used. */
  paraphraseIndex: number;
  /** Generated parameters. */
  parameters: Record<string, string>;
  /** `graded`, `error` when every trial ended in an error, `notApplicable`, `notRun`, or `running` when a trial has started and not all have ended. */
  status: string;
  /** Why it was not graded. */
  reason: string | null;
  /** Score, 0 to 1. */
  score: number | null;
  /** Whether every trial passed. */
  passAll: boolean;
  /** Whether any trial passed. */
  passAny: boolean;
  /** Trials. */
  trialCount: number;
  /** Trials that have ended. */
  completedTrials: number;
  /** Trials that ended in an error. */
  errorCount: number;
  /** Trials with a reply that was cut off at a token limit. */
  truncatedTrials: number;
  /** Total time of its trials. */
  durationMs: number;
  /** Input tokens. */
  inputTokens: number;
  /** Output tokens. */
  outputTokens: number;
  /** When the record was created. */
  createdUtc: string;
}

/** One attempt at a case. */
export interface Trial {
  /** Record id, prefix `trl_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Order in the report. */
  position: number;
  /** Case record. */
  caseId: string;
  /** Case id inside the run. */
  caseKey: string;
  /** Template id. */
  template: string;
  /** Dimension id. */
  dimension: string;
  /** Sub-dimension id. */
  subDimension: string;
  /** Trial number, from 1. */
  trialNumber: number;
  /** `graded`, `error`, `notApplicable` or `notRun`. */
  status: string;
  /** Score, 0 to 1. */
  score: number;
  /** When it was ready to start. Its work began `queueMs` later. */
  startedUtc: string | null;
  /** Milliseconds from the start of the run until it was ready to start. Its work began `queueMs` later. */
  startOffsetMs: number | null;
  /** Duration of the conversation with the model, as the report states it: waits before and between requests included, the queue and grading left out. */
  durationMs: number;
  /** Time waiting to start. */
  queueMs: number | null;
  /** Time the model took to respond. Waits inside Waffle are left out; requestWaitMs and retryWaitMs have them. */
  modelMs: number | null;
  /** Time in tools. */
  toolMs: number | null;
  /** Time grading. */
  gradingMs: number | null;
  /** Time preparing. */
  setupMs: number | null;
  /** Time requests were held back inside Waffle: for the request rate, for a place among all requests, or for room in a budget. */
  requestWaitMs: number | null;
  /** Pauses between a failed attempt and the next one. */
  retryWaitMs: number | null;
  /** Time to the first output, added up over the responses that show it. Part of modelMs. */
  firstOutputWaitMs: number | null;
  /** Time from the first output to the end of the same responses. Part of modelMs. */
  generatingMs: number | null;
  /** Time of the responses that cannot be divided: not streamed, failed before any output, or from a harness. Part of modelMs. */
  responseMs: number | null;
  /** Time cleaning up. */
  cleanupMs: number | null;
  /** The rest of totalMs. */
  otherMs: number | null;
  /** The whole time of the trial, from waiting for its turn to the end. It is the sum of queueMs, setupMs, requestWaitMs, retryWaitMs, modelMs, toolMs, gradingMs, cleanupMs and otherMs. */
  totalMs: number | null;
  /** Input tokens. */
  inputTokens: number;
  /** Output tokens. */
  outputTokens: number;
  /** Input tokens read from a cache. */
  cachedInputTokens: number | null;
  /** Input tokens written to a cache. */
  cacheWriteTokens: number | null;
  /** Reasoning tokens. */
  reasoningTokens: number | null;
  /** Requests that were sent, each retry included. */
  requests: number;
  /** Retries. */
  retries: number;
  /** Error message. Withheld from callers who may not read content. */
  error: string | null;
  /** Kind of error, one of `errorClass` in the code lists. */
  errorClass: string | null;
  /** Why the trial ended early, one of `stopReason` in the code lists. */
  stopReason: string | null;
  /** Checks that count for the score. */
  checksTotal: number;
  /** Those that passed. */
  checksPassed: number;
  /** Whether its conversation was kept. */
  hasTranscript: boolean;
  /** Field to the reason why it has no value, one of `missingReason` in the code lists. */
  missing: Record<string, string>;
  /** Whether content fields were removed for this caller. */
  contentWithheld: boolean;
  /** When the record was created. */
  createdUtc: string;
}

/** One graded check of a trial. */
export interface Check {
  /** Record id, prefix `chk_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Order in the report. */
  position: number;
  /** Trial. */
  trialId: string;
  /** Case record. */
  caseId: string;
  /** Template id. */
  template: string;
  /** Dimension id. */
  dimension: string;
  /** Sub-dimension id. */
  subDimension: string;
  /** Check id. */
  checkKey: string;
  /** `passed`, `failed` or `notGraded`. */
  status: string;
  /** Grader that decided it. */
  grader: string;
  /** Whether a judge decided it. */
  judged: boolean;
  /** Whether it is required to pass. */
  required: boolean;
  /** Group it is scored in. */
  groupName: string | null;
  /** Confidence stated by the subject. */
  confidence: number | null;
  /** Whether the subject answered. */
  answered: boolean | null;
  /** Why it passed or failed. Withheld from callers who may not read content. */
  evidence: string | null;
  /** Expected value. Withheld from callers who may not read content. */
  expected: string | null;
  /** Observed value. Withheld from callers who may not read content. */
  observed: string | null;
  /** Grading time. */
  durationMs: number | null;
  /** Whether content fields were removed for this caller. */
  contentWithheld: boolean;
  /** When the record was created. */
  createdUtc: string;
}

/** One verdict of a judge. */
export interface JudgeVote {
  /** Record id, prefix `jvt_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Trial. */
  trialId: string;
  /** Check it was asked about. */
  checkId: string | null;
  /** Vote number, from 1. An imported report before 1.1 has one vote for each judged check. */
  voteNumber: number;
  /** Judge model. */
  judgeModel: string | null;
  /** Verdict. */
  passed: boolean | null;
  /** Confidence of the judge. */
  confidence: number | null;
  /** Reason given. Withheld from callers who may not read content. */
  evidence: string | null;
  /** Model request that carried it. */
  requestId: string | null;
  /** Prompt. */
  promptPayloadId: string | null;
  /** Raw reply. */
  replyPayloadId: string | null;
  /** Attempts needed. 0 when only a report is known, which does not say. */
  attempts: number;
  /** Replies that could not be read. */
  parseFailures: number;
  /** Share of votes that agree with the result. */
  agreement: number | null;
  /** Whether content fields were removed for this caller. */
  contentWithheld: boolean;
  /** When the record was created. */
  createdUtc: string;
}

/** Result of a pack task. */
export interface TaskResult {
  /** Record id, prefix `tsk_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Stored pack. */
  packId: string | null;
  /** Pack. */
  packName: string;
  /** Pack content hash. */
  packHash: string | null;
  /** Task id. */
  task: string;
  /** Trial number, from 1. */
  trialNumber: number;
  /** `passed`, `failed`, `couldNotRun` or `notGraded`. */
  outcome: string;
  /** Score, 0 to 1. */
  score: number | null;
  /** Explanation. */
  reason: string | null;
  /** Duration. */
  durationMs: number | null;
  /** Trial that holds its trace. */
  trialId: string | null;
  /** Deliberate mistakes that the tests written by the subject had to find. Empty for other tasks. */
  mutants: TaskMutant[];
  /** When the record was created. */
  createdUtc: string;
}

/** One timed request. */
export interface PerformanceSample {
  /** Record id, prefix `psm_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Order. */
  position: number;
  /** `latency`, `throughput`, `inputScaling`, `concurrency`, `contextWindow` or `cached`. */
  probe: string;
  /** Workload. */
  workload: string | null;
  /** Whether it is a warm-up, left out of the statistics. */
  warmup: boolean;
  /** Requests at the same time. */
  concurrency: number;
  /** Whether other work was kept off the host. `false` when that was asked for and not possible. */
  exclusive: boolean | null;
  /** Input size asked for. */
  targetInputTokens: number | null;
  /** Input tokens. */
  inputTokens: number | null;
  /** Output tokens. */
  outputTokens: number | null;
  /** `reported` or `estimated`. */
  tokensSource: string | null;
  /** Time to response headers. */
  headersMs: number | null;
  /** Time to first byte. */
  firstByteMs: number | null;
  /** Time to first output. */
  firstOutputMs: number | null;
  /** Time to last output. */
  lastOutputMs: number | null;
  /** Total time. */
  totalMs: number | null;
  /** Output rate after first output. */
  outputTokensPerSecond: number | null;
  /** Output rate over the whole request. */
  endToEndTokensPerSecond: number | null;
  /** `succeeded`, `failed` or `cancelled`. */
  status: string;
  /** Error message. Withheld from callers who may not read content. */
  error: string | null;
  /** Field to the reason why it has no value, one of `missingReason` in the code lists. */
  missing: Record<string, string>;
  /** Whether content fields were removed for this caller. */
  contentWithheld: boolean;
  /** When the record was created. */
  createdUtc: string;
}

/** Statistics of one measurement. */
export interface PerformanceSummary {
  /** Record id, prefix `psu_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Order. */
  position: number;
  /** Probe, one of those of a `PerformanceSample`. */
  probe: string;
  /** Workload. */
  workload: string | null;
  /** Measurement. */
  metric: string;
  /** Unit. */
  unit: string | null;
  /** Requests at the same time. */
  concurrency: number;
  /** Samples, without warm-up. */
  sampleCount: number;
  /** Failed samples. */
  failureCount: number;
  /** Minimum. */
  minimum: number | null;
  /** Median. */
  median: number | null;
  /** Mean. */
  mean: number | null;
  /** Maximum. */
  maximum: number | null;
  /** Standard deviation. */
  standardDeviation: number | null;
  /** 95th percentile. Null below 20 samples. */
  p95: number | null;
  /** 99th percentile. Null below 100 samples. */
  p99: number | null;
  /** When the record was created. */
  createdUtc: string;
}

/** A conversation within a trial. */
export interface TrialSession {
  /** Record id, prefix `tss_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Trial. */
  trialId: string;
  /** Order within the trial, from 0. */
  sessionIndex: number;
  /** Messages. */
  messageCount: number;
  /** Turns. */
  turnCount: number;
  /** Tool calls. */
  toolCallCount: number;
  /** Tool calls that could not be read. */
  malformedCalls: number;
  /** Whether the tool loop hit its limit. */
  iterationLimitReached: boolean;
  /** Conversation as JSON. */
  transcriptPayloadId: string | null;
  /** When the record was created. */
  createdUtc: string;
}

/** One user turn and the reply to it. */
export interface Turn {
  /** Record id, prefix `trn_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Trial. */
  trialId: string;
  /** Session. */
  sessionId: string;
  /** Order within the session, from 0. */
  turnIndex: number;
  /** Characters of the message. */
  inputChars: number;
  /** Characters of the reply. */
  outputChars: number;
  /** Tool steps. */
  toolSteps: number;
  /** Milliseconds from the start of the run. */
  startOffsetMs: number | null;
  /** Duration. */
  durationMs: number | null;
  /** Time the model took to respond, waits inside Waffle left out. */
  modelMs: number | null;
  /** Time in tools. */
  toolMs: number | null;
  /** Whether the tool loop hit its limit. */
  iterationLimitReached: boolean;
  /** Message. */
  inputPayloadId: string | null;
  /** Reply. */
  outputPayloadId: string | null;
  /** When the record was created. */
  createdUtc: string;
}

/** One logical request to a model, including its retries. */
export interface ModelRequest {
  /** Record id, prefix `mrq_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Trial. */
  trialId: string | null;
  /** Turn. */
  turnId: string | null;
  /** Check, for a judge request. */
  checkId: string | null;
  /** `subject`, `judge`, `performance` or `workspace`. */
  purpose: string;
  /** Provider. */
  provider: string | null;
  /** Model asked for. */
  requestedModel: string | null;
  /** Model that answered. */
  servedModel: string | null;
  /** Endpoint host. */
  endpointHost: string | null;
  /** `auto`, `on` or `off`. */
  streamingMode: string | null;
  /** Whether the reply was streamed. */
  streamed: boolean | null;
  /** Messages sent. */
  messageCount: number;
  /** Tool definitions sent. */
  toolDefinitionCount: number;
  /** Size of the tool definitions. */
  toolDefinitionBytes: number;
  /** Estimated input tokens. */
  estimatedInputTokens: number | null;
  /** Sampling settings sent. */
  sampling: Record<string, string>;
  /** Milliseconds from the start of the run. */
  startOffsetMs: number | null;
  /** Duration with retries. */
  durationMs: number | null;
  /** Attempts. */
  attempts: number;
  /** `succeeded`, `failed` or `cancelled`. */
  status: string;
  /** Why the model stopped, in the word of the provider. */
  finishReason: string | null;
  /** What kept the request from being sent, one of `refusedBy` in the code lists. Null when it was sent. */
  refusedBy: string | null;
  /** Input tokens. */
  inputTokens: number | null;
  /** Output tokens. */
  outputTokens: number | null;
  /** Input tokens read from a cache. */
  cachedInputTokens: number | null;
  /** Input tokens written to a cache. */
  cacheWriteTokens: number | null;
  /** Reasoning tokens. */
  reasoningTokens: number | null;
  /** `reported` or `estimated`. */
  tokensSource: string | null;
  /** Cost in US dollars. */
  costUsd: number | null;
  /** Kind of error, one of `errorClass` in the code lists. */
  errorClass: string | null;
  /** Request body. */
  requestPayloadId: string | null;
  /** Response body. */
  responsePayloadId: string | null;
  /** Field to the reason why it has no value, one of `missingReason` in the code lists. */
  missing: Record<string, string>;
  /** When the record was created. */
  createdUtc: string;
}

/** One HTTP attempt of a model request. */
export interface RequestAttempt {
  /** Record id, prefix `att_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Model request. */
  requestId: string;
  /** Trial. */
  trialId: string | null;
  /** Attempt number, from 1. */
  number: number;
  /** Milliseconds from the start of the run. */
  startOffsetMs: number | null;
  /** Time waiting for a concurrency slot. */
  limiterWaitMs: number | null;
  /** Time waiting for the rate limit. */
  rateLimitWaitMs: number | null;
  /** Whether a new connection was opened. */
  connectionOpened: boolean | null;
  /** Name lookup. */
  dnsMs: number | null;
  /** TCP connection. */
  connectMs: number | null;
  /** TLS handshake. */
  tlsMs: number | null;
  /** Time to response headers. */
  headersMs: number | null;
  /** Time to first byte. */
  firstByteMs: number | null;
  /** Time to first reasoning. */
  firstReasoningMs: number | null;
  /** Time to first text. */
  firstTextMs: number | null;
  /** Time to first tool call. */
  firstToolCallMs: number | null;
  /** Time to first output. */
  firstOutputMs: number | null;
  /** Time to last output. */
  lastOutputMs: number | null;
  /** Total time. */
  totalMs: number | null;
  /** Median gap between outputs. */
  gapMedianMs: number | null;
  /** 95th percentile gap between outputs. */
  gapP95Ms: number | null;
  /** Longest gap between outputs. */
  gapMaxMs: number | null;
  /** Streamed parts. */
  outputParts: number | null;
  /** Bytes sent. */
  requestBytes: number | null;
  /** Bytes received. */
  responseBytes: number | null;
  /** HTTP version. */
  httpVersion: string | null;
  /** HTTP status. */
  statusCode: number | null;
  /** Allowed response headers. */
  responseHeaders: Record<string, string>;
  /** Provider request id. */
  providerRequestId: string | null;
  /** Kind of error, one of `errorClass` in the code lists. */
  errorClass: string | null;
  /** Error message. Withheld from callers who may not read content. */
  error: string | null;
  /** `retried`, `gaveUp` or `notRetryable`. */
  retryDecision: string | null;
  /** Delay before the next attempt. */
  retryDelayMs: number | null;
  /** Why the model stopped, in the word of the provider. */
  finishReason: string | null;
  /** Request body. */
  requestPayloadId: string | null;
  /** Response body. */
  responsePayloadId: string | null;
  /** Field to the reason why it has no value, one of `missingReason` in the code lists. */
  missing: Record<string, string>;
  /** Whether content fields were removed for this caller. */
  contentWithheld: boolean;
  /** When the record was created. */
  createdUtc: string;
}

/** One tool call. */
export interface ToolCallRecord {
  /** Record id, prefix `tcl_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Trial. */
  trialId: string;
  /** Session. */
  sessionId: string | null;
  /** Turn within the session, from 0. */
  turnIndex: number;
  /** Step within the turn. */
  step: number;
  /** Order within the trial. */
  position: number;
  /** Tool. */
  name: string;
  /** First 500 characters of the arguments. Withheld from callers who may not read content. */
  argumentsPreview: string | null;
  /** First 500 characters of the result. Withheld from callers who may not read content. */
  resultPreview: string | null;
  /** Arguments. */
  argumentsPayloadId: string | null;
  /** Result. */
  resultPayloadId: string | null;
  /** Size of the result. */
  resultBytes: number;
  /** Whether it failed. */
  isError: boolean;
  /** Whether its arguments could not be read. */
  malformed: boolean;
  /** Exit code. */
  exitCode: number | null;
  /** Milliseconds from the start of the run. */
  startOffsetMs: number | null;
  /** Duration. */
  durationMs: number | null;
  /** Earlier identical calls in the trial. */
  repeatedCount: number;
  /** Whether content fields were removed for this caller. */
  contentWithheld: boolean;
  /** When the record was created. */
  createdUtc: string;
}

/** One command run in a workspace. */
export interface WorkspaceCommand {
  /** Record id, prefix `wcm_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Trial. */
  trialId: string | null;
  /** Order within the trial. */
  position: number;
  /** Executable. */
  executable: string;
  /** Arguments. Withheld from callers who may not read content. */
  arguments: string[];
  /** Working directory, on the machine that ran the command. */
  workingDirectory: string | null;
  /** Names of environment variables that were set. */
  environmentNames: string[];
  /** Exit code. */
  exitCode: number | null;
  /** Milliseconds from the start of the run. */
  startOffsetMs: number | null;
  /** Duration. */
  durationMs: number | null;
  /** Processor time. */
  cpuMs: number | null;
  /** Peak memory. */
  peakMemoryBytes: number | null;
  /** Whether it was stopped by its time limit. */
  timedOut: boolean;
  /** Whether its output was cut. */
  truncated: boolean;
  /** Size of standard output. */
  stdoutBytes: number;
  /** Size of standard error. */
  stderrBytes: number;
  /** Standard output. */
  stdoutPayloadId: string | null;
  /** Standard error. */
  stderrPayloadId: string | null;
  /** Whether content fields were removed for this caller. */
  contentWithheld: boolean;
  /** When the record was created. */
  createdUtc: string;
}

/** One file changed in a workspace. */
export interface FileChange {
  /** Record id, prefix `fch_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Trial. */
  trialId: string;
  /** Session. */
  sessionId: string | null;
  /** Order within the trial. */
  position: number;
  /** Relative path. */
  path: string;
  /** `created`, `modified` or `deleted`. */
  operation: string;
  /** Size before. */
  sizeBefore: number | null;
  /** Size after. */
  sizeAfter: number | null;
  /** SHA-256 before. */
  hashBefore: string | null;
  /** SHA-256 after. */
  hashAfter: string | null;
  /** Lines before. */
  linesBefore: number | null;
  /** Lines after. */
  linesAfter: number | null;
  /** Whether it starts with a byte order mark. */
  byteOrderMark: boolean | null;
  /** `lf`, `crlf`, `mixed` or `none`. */
  lineEndings: string | null;
  /** Content before. */
  beforePayloadId: string | null;
  /** Content after. */
  afterPayloadId: string | null;
  /** Difference as text, in the unified format. Null for a binary file. */
  diffPayloadId: string | null;
  /** Lines added. */
  linesAdded: number | null;
  /** Lines removed. */
  linesRemoved: number | null;
  /** When the record was created. */
  createdUtc: string;
}

/** One event reported by a harness. */
export interface HarnessEvent {
  /** Record id, prefix `hev_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Run. */
  runId: string;
  /** Trial. */
  trialId: string;
  /** Order within the trial. */
  sequence: number;
  /** Event type. */
  eventType: string;
  /** Milliseconds from the start of the agent program. */
  offsetMs: number | null;
  /** Event as received. */
  payloadId: string | null;
  /** When the record was created. */
  createdUtc: string;
}

/** Captured content, stored compressed on disk under its hash. */
export interface Payload {
  /** Record id, prefix `pay_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** SHA-256 of the content. */
  hash: string;
  /** Size. */
  sizeBytes: number;
  /** Size on disk. */
  storedBytes: number;
  /** Media type. */
  contentType: string;
  /** `content`, `report` or `export`. */
  sensitivity: string;
  /** When retention deleted the content. The hash and size remain. */
  expiredUtc: string | null;
  /** When the record was created. */
  createdUtc: string;
}

/** A run that others are compared with. */
export interface Baseline {
  /** Record id, prefix `bas_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Display name, unique within the tenant. Capital and small letters count as the same. */
  name: string;
  /** Description. */
  description: string | null;
  /** Run. */
  runId: string;
  /** Subject of the run. */
  subjectId: string | null;
  /** Last change. */
  updatedUtc: string;
  /** When the record was created. */
  createdUtc: string;
}

/** A stored comparison of two runs. */
export interface Comparison {
  /** Record id, prefix `cmp_`. */
  id: string;
  /** Tenant. */
  tenantId: string;
  /** Display name. */
  name: string;
  /** Run compared with. */
  baselineRunId: string;
  /** Run under test. */
  candidateRunId: string;
  /** Baseline it was made from. */
  baselineId: string | null;
  /** Largest drop that is not a regression. */
  tolerance: number;
  /** Whether a dimension regressed. */
  regression: boolean;
  /** Result from the report. */
  result: string;
  /** Warnings, such as settings that differ. */
  warnings: string[];
  /** Comparison report. Empty in lists. Its `messages` repeat the warnings with a `code` from `reportMessage` and `parameters`. Its `changedCases` list the cases whose score differs, with `caseId`, `dimension`, `subDimension`, `kind`, `baseline` and `candidate`. A row of `dimensions` or `subDimensions` with `uncertain` or `tooFewCases` shows neither a change nor that nothing changed; `neededChanges` is the fewest cases that must change in one direction, or 0. */
  report: unknown;
  /** Last change. */
  updatedUtc: string;
  /** When the record was created. */
  createdUtc: string;
}

/** Background work. */
export interface Job {
  /** Record id, prefix `job_`. */
  id: string;
  /** Tenant. Null for records of the server itself. */
  tenantId: string | null;
  /** `import`, `export` or `retention`. */
  kind: string;
  /** State. */
  state: JobState;
  /** Units done. */
  progressDone: number;
  /** Units in total. */
  progressTotal: number | null;
  /** Attempts so far. */
  attempts: number;
  /** Attempts allowed. 1 to 100. */
  maxAttempts: number;
  /** Whether cancellation was asked for. */
  cancelRequested: boolean;
  /** Run it produced or works on. */
  runId: string | null;
  /** Download name of the file it produced. */
  fileName: string | null;
  /** Stable code when it failed. */
  errorCode: string | null;
  /** Message when it failed. */
  errorMessage: string | null;
  /** User that asked for it. */
  createdByUserId: string | null;
  /** Start. */
  startedUtc: string | null;
  /** End. */
  completedUtc: string | null;
  /** Last change. */
  updatedUtc: string;
  /** When the record was created. */
  createdUtc: string;
}

/** One HTTP request to this server. Secrets are redacted. */
export interface RequestHistoryEntry {
  /** Record id, prefix `rqh_`. */
  id: string;
  /** Tenant. Null for records of the server itself. */
  tenantId: string | null;
  /** Caller. */
  userId: string | null;
  /** Credential used. */
  credentialId: string | null;
  /** Email address or access key of the caller. */
  principal: string | null;
  /** HTTP method. */
  method: string;
  /** Route template. */
  path: string;
  /** Path and query as received. */
  url: string;
  /** Response status. */
  statusCode: number;
  /** Duration. */
  durationMs: number;
  /** Caller address. */
  sourceIp: string | null;
  /** Request id. */
  requestId: string | null;
  /** Trace id. */
  traceId: string | null;
  /** Request headers. Empty in lists. */
  requestHeaders: Record<string, string>;
  /** Request body, possibly cut. Empty in lists. */
  requestBody: string | null;
  /** Size of the request body. */
  requestBodyBytes: number;
  /** Whether the request body was cut. */
  requestBodyTruncated: boolean;
  /** Response headers. Empty in lists. */
  responseHeaders: Record<string, string>;
  /** Response body, possibly cut. Empty in lists. */
  responseBody: string | null;
  /** Size of the response body. */
  responseBodyBytes: number;
  /** Whether the response body was cut. */
  responseBodyTruncated: boolean;
  /** When the response was sent. */
  completedUtc: string | null;
  /** When the record was created. */
  createdUtc: string;
}

/** Sign-in request. */
export interface LoginRequest {
  /** Email address. Required. At most 256 characters. */
  email?: string | null;
  /** Password. Required. At most 1024 characters. */
  password?: string | null;
  /** Tenant. Needed only when the same email address and password exist in several tenants. At most 64 characters. */
  tenantId?: string | null;
}

/** What a sign-in page may show to somebody who is not signed in. */
export interface SignInOptions {
  /** Whether the address and password of a new server, `admin@waffle` and `password`, still work. */
  defaultSignIn: boolean;
}

/** A new session. */
export interface LoginResponse {
  /** Session token. Send it as `Authorization: Bearer <token>`. */
  token: string;
  /** Expiry. */
  expiresUtc: string;
  /** User. */
  user: User;
  /** Tenant. */
  tenant: Tenant;
}

/** The caller. */
export interface IdentityResponse {
  /** User. */
  user: User;
  /** Tenant. */
  tenant: Tenant;
  /** Effective role. A credential may have a lower role than its owner. */
  role: Role;
  /** Credential used, or null for a session. */
  credentialId: string | null;
  /** Session used, or null for a credential. */
  sessionId: string | null;
  /** When the session or credential expires. */
  expiresUtc: string | null;
  /** Whether the caller may read captured content. */
  canReadContent: boolean;
}

/** Password change of the caller. */
export interface PasswordChangeRequest {
  /** Current password. Required. At most 1024 characters. */
  currentPassword?: string | null;
  /** New password, 8 to 1024 characters. Required. At most 1024 characters. */
  newPassword?: string | null;
}

/** Tenant to create or change. */
export interface TenantRequest {
  /** Display name. Required to create. At most 128 characters. */
  name?: string | null;
  /** Whether its users can sign in. */
  active?: boolean | null;
  /** Whether viewers may read captured content. */
  allowViewerContent?: boolean | null;
}

/** User to create or change. */
export interface UserRequest {
  /** Email address. Required to create. At most 256 characters. */
  email?: string | null;
  /** Password, 8 to 1024 characters. Required to create. At most 1024 characters. */
  password?: string | null;
  /** First name. At most 128 characters. */
  firstName?: string | null;
  /** Last name. At most 128 characters. */
  lastName?: string | null;
  /** Role, never above the caller's. Default `viewer`. */
  role?: Role | null;
  /** Whether the user can sign in. */
  active?: boolean | null;
}

/** Credential to create or change. */
export interface CredentialRequest {
  /** Owning user. Default: the caller. Ignored in an update. At most 64 characters. */
  userId?: string | null;
  /** Display name. Required to create. At most 128 characters. */
  name?: string | null;
  /** Role, never above the owner's. Default `viewer`. */
  role?: Role | null;
  /** Whether it can be used. */
  active?: boolean | null;
  /** When it stops working. Must be in the future. */
  expiresUtc?: string | null;
}

/** A new credential with its secret, which is shown only here. */
export interface CredentialCreatedResponse {
  /** Credential. */
  credential: Credential;
  /** Secret. Send it as `x-secret-key` beside `x-access-key`, or as `Authorization: Bearer <accessKey>:<secretKey>`. */
  secretKey: string;
}

/** Secret to create or change. */
export interface SecretRequest {
  /** Display name. Required to create. At most 128 characters. */
  name?: string | null;
  /** Description. At most 1024 characters. */
  description?: string | null;
  /** Value. Required to create. Omit it in an update to keep the stored value. At most 65536 characters. White space and line ends around it are left out, and `valueTrimmed` in the answer says so. */
  value?: string | null;
}

/** Subject to create or change. */
export interface SubjectRequest {
  /** Display name. Required to create. At most 128 characters. */
  name?: string | null;
  /** Description. At most 1024 characters. */
  description?: string | null;
  /** How it is reached. Default `api`. */
  access?: SubjectAccess | null;
  /** `openai`, `ollama`, `anthropic` or `gemini`. Default `openai`. At most 32 characters. */
  provider?: string | null;
  /** Base URL, http or https. Link-local and metadata addresses are refused. At most 2048 characters. */
  endpoint?: string | null;
  /** Model name. Required for `api` access. At most 256 characters. */
  model?: string | null;
  /** `default`, `bearer`, `header`, `query` or `none`. At most 16 characters. */
  auth?: string | null;
  /** Header name when `auth` is `header`. At most 128 characters. */
  authHeader?: string | null;
  /** Stored secret of the same tenant. An empty string removes it. At most 64 characters. */
  secretId?: string | null;
  /** Key held by the runner, such as `env:NAME`. Needs `runnerOnly`. At most 256 characters. */
  keyReference?: string | null;
  /** Extra headers with a readable value, at most 32 together with `headerSecrets`. Headers that carry keys, such as `Authorization`, are refused; name them in `headerSecrets`. */
  headers?: Record<string, string> | null;
  /** Extra headers that take their value from a stored secret of the same tenant: the id of the secret by header name. The value is sent as it is stored, so a secret for `Authorization` starts with a word such as `Bearer`. An empty map removes all. */
  headerSecrets?: Record<string, string> | null;
  /** Time allowed for one attempt. 1 to 3600. */
  timeoutSeconds?: number | null;
  /** Whether the endpoint accepts tool definitions. */
  enableTools?: boolean | null;
  /** Harness name. Required for `harness` access. At most 64 characters. */
  harness?: string | null;
  /** Command name. Required for `command` access. At most 128 characters. */
  command?: string | null;
  /** Whether only a runner may call it. Always true for `harness` and `command`. */
  runnerOnly?: boolean | null;
  /** Price in US dollars. 0 to 1000000. */
  inputPricePerMillionTokens?: number | null;
  /** Price in US dollars. 0 to 1000000. */
  outputPricePerMillionTokens?: number | null;
  /** Free labels, at most 32. */
  labels?: Record<string, string> | null;
  /** Whether it can be used in new runs. */
  active?: boolean | null;
}

/** Endpoint to list the models of, before a subject is saved for it. Nothing of it is stored. */
export interface SubjectModelsRequest {
  /** `openai`, `ollama`, `anthropic` or `gemini`. Default `openai`. At most 32 characters. */
  provider?: string | null;
  /** Base URL, http or https. Required. Link-local and metadata addresses are refused. At most 2048 characters. */
  endpoint?: string | null;
  /** `default`, `bearer`, `header`, `query` or `none`. At most 16 characters. */
  auth?: string | null;
  /** Header name when `auth` is `header`. At most 128 characters. */
  authHeader?: string | null;
  /** Stored secret of the same tenant that holds the key. At most 64 characters. */
  secretId?: string | null;
  /** Key that is not stored yet, instead of `secretId`. It is used once and never stored, logged or returned. At most 65536 characters. */
  apiKey?: string | null;
  /** Key held by the runner, such as `env:NAME`. Needs `runnerOnly`. At most 256 characters. */
  keyReference?: string | null;
  /** Extra headers, as in `SubjectRequest`. */
  headers?: Record<string, string> | null;
  /** Extra headers from stored secrets, as in `SubjectRequest`. */
  headerSecrets?: Record<string, string> | null;
  /** Whether only a runner can reach the endpoint. A connected runner is asked then. */
  runnerOnly?: boolean | null;
}

/** Result of a connection test. */
export interface SubjectTestResponse {
  /** Whether the subject answered. */
  succeeded: boolean;
  /** What happened. */
  message: string;
  /** Stable code when it failed: `endpointBlocked`, `endpointUnreachable`, `endpointRejected`, `subjectInvalid`, `runnerRequired`, `emptyReply`, or a code of the runner protocol when a runner tested it. */
  errorCode: string | null;
  /** Model that answered. */
  servedModel: string | null;
  /** First 1,000 characters of the reply, in which the subject introduces itself. */
  reply: string | null;
  /** Time to the complete reply in milliseconds, or to the failure. */
  durationMs: number;
  /** Time to the first output in milliseconds, or null when the reply was not streamed. */
  firstOutputMs: number | null;
  /** Output tokens per second after the first output, or null when it could not be measured. */
  outputTokensPerSecond: number | null;
  /** Input tokens the endpoint reported, or null. */
  inputTokens: number | null;
  /** Output tokens the endpoint reported, with those for reasoning, or null. */
  outputTokens: number | null;
  /** Reasoning tokens the endpoint reported, or null. */
  reasoningTokens: number | null;
  /** What the test found out about tool calls: a value of `toolCalling`, or null when it is not known. */
  toolCalling: string | null;
  /** Warnings, such as an address that points to the server itself. */
  warnings: string[];
}

/** A model offered by an endpoint. */
export interface ModelInfo {
  /** Model name. */
  id: string;
}

/** Judge to create or change. */
export interface JudgeRequestBody {
  /** Display name. Required to create. At most 128 characters. */
  name?: string | null;
  /** Description. At most 1024 characters. */
  description?: string | null;
  /** Subject of the same tenant with `api` access. Required to create. At most 64 characters. */
  subjectId?: string | null;
  /** Model family. At most 64 characters. */
  family?: string | null;
  /** Agreement with human labels. */
  kappa?: number | null;
  /** Token limit of one reply. 16 to 100000. Default 4096. */
  maxTokens?: number | null;
  /** Retries for a reply that cannot be read. 0 to 20. Default 3. */
  maxRetries?: number | null;
  /** Whether it can be used in new runs. */
  active?: boolean | null;
}

/** A dimension Waffle measures. */
export interface DimensionInfo {
  /** Dimension id. */
  id: string;
  /** Name. */
  name: string;
  /** What it measures. */
  description: string;
  /** Whether it is scored from stated confidence. */
  calibrationScored: boolean;
  /** Selection groups that contain it. */
  groups: string[];
  /** Built-in templates. */
  templateCount: number;
}

/** A case template. */
export interface TemplateInfo {
  /** Template id. */
  id: string;
  /** Dimension id. */
  dimension: string;
  /** Sub-dimension id. */
  subDimension: string;
  /** `trap`, `control` or `standard`. */
  kind: string;
  /** Suite id. */
  suite: string;
  /** Suite version. */
  suiteVersion: number;
  /** Where it was loaded from. */
  source: string;
  /** Description. */
  description: string | null;
  /** Capabilities the subject needs. */
  requires: string[];
  /** Generator, for generated cases. */
  generator: string | null;
  /** Graders. */
  graders: string[];
}

/** Cases to preview. */
export interface TemplatePreviewRequest {
  /** Seed. Default 1. */
  seed?: number | null;
  /** Variants to generate. 1 to 20. */
  variants?: number | null;
  /** Stored suites to load beside the built-in ones, at most 32. */
  suiteIds?: string[] | null;
}

/** Generated cases of a template. */
export interface TemplatePreviewResponse {
  /** Template id. */
  templateId: string;
  /** Seed used. */
  seed: number | null;
  /** Cases, at most 20. */
  cases: TemplatePreviewCase[];
}

/** One generated case. */
export interface TemplatePreviewCase {
  /** Case id. */
  caseId: string;
  /** Variant. */
  variant: number;
  /** System prompt. */
  system: string | null;
  /** User messages in order. */
  prompts: string[];
  /** Generated parameters. */
  parameters: Record<string, string>;
  /** Reference reply. */
  reference: string | null;
}

/** A grader. */
export interface GraderInfo {
  /** Grader id. */
  id: string;
  /** `mechanical` or `judged`. */
  kind: string;
}

/** A recorded field. */
export interface TelemetryField {
  /** Field name as returned by this API. */
  name: string;
  /** Kind of record. */
  recordKind: string;
  /** `text`, `integer`, `number`, `boolean`, `time`, `list`, `map` or `json`. */
  type: string;
  /** Unit. */
  unit: string | null;
  /** Description. */
  description: string;
  /** `content` when it may hold private text, otherwise `none`. */
  sensitivity: string;
}

/** Profile to create or change. */
export interface ProfileRequest {
  /** Display name. Default: the name in the document. At most 128 characters. */
  name?: string | null;
  /** Description. At most 1024 characters. */
  description?: string | null;
  /** Run profile document, schema version 1.0. Required to create. */
  document?: unknown;
}

/** Settings to resolve. */
export interface ProfileResolveRequest {
  /** Stored profile. At most 64 characters. */
  profileId?: string | null;
  /** Run profile document, instead of `profileId`. */
  document?: unknown;
  /** Explicit run settings that replace the profile's run-level values. */
  settings?: unknown;
  /** Dimension to resolve for. At most 128 characters. */
  dimension?: string | null;
  /** Sub-dimension to resolve for. At most 128 characters. */
  subDimension?: string | null;
  /** Template to resolve for. At most 256 characters. */
  template?: string | null;
}

/** A setting with its value and origin. */
export interface ResolvedSetting {
  /** `behavior`, `judging`, `performance` or `packs`. */
  step: string;
  /** Scope it was resolved for. Null means the whole step. */
  scope: string | null;
  /** Setting name. */
  name: string;
  /** Group. */
  group: string;
  /** Value as text. Null means not set. */
  value: string | null;
  /** Where the value came from, one of `settingOrigin` in the code lists. */
  origin: string;
  /** Name of the dimension, sub-dimension, template, probe, pack or task the value was set for. */
  originName: string | null;
  /** Unit. */
  unit: string | null;
  /** Whether it can change scores. */
  affectsResults: boolean;
}

/** Resolved settings. */
export interface ProfileResolveResponse {
  /** Settings of every step, at most 1,000. */
  settings: ResolvedSetting[];
}

/** Result of a validation. */
export interface ValidationResponse {
  /** Whether it is valid. */
  valid: boolean;
  /** Errors, at most 100. */
  errors: string[];
  /** Warnings, at most 100. */
  warnings: string[];
  /** Templates, tasks or settings found. */
  itemCount: number;
}

/** A file in an upload. */
export interface UploadFile {
  /** Relative path with forward slashes. Required. At most 512 characters. */
  path: string | null;
  /** Text content, or base64 when `encoding` is `base64`. Required. */
  content: string | null;
  /** `text` (default) or `base64`. At most 16 characters. */
  encoding: string | null;
}

/** Suite to create or change. */
export interface SuiteRequest {
  /** Display name. Required to create. At most 128 characters. */
  name?: string | null;
  /** Description. At most 1024 characters. */
  description?: string | null;
  /** All files of the suite. Required to create. In an update they replace every stored file. */
  files?: UploadFile[] | null;
}

/** Pack to create or change. */
export interface PackRequest {
  /** Display name. Default: the name in `waffle-pack.json`. At most 128 characters. */
  name?: string | null;
  /** Description. At most 1024 characters. */
  description?: string | null;
  /** All files of the pack, with `waffle-pack.json` at the top. Required to create. In an update they replace every stored file. */
  files?: UploadFile[] | null;
}

/** Run to plan or start. */
export interface RunRequest {
  /** Display name. Default: made from the subject and selection. At most 256 characters. */
  name?: string | null;
  /** Subject. Required. At most 64 characters. */
  subjectId?: string | null;
  /** Judge. At most 64 characters. */
  judgeId?: string | null;
  /** Profile. Default: built-in limits and defaults only. At most 64 characters. */
  profileId?: string | null;
  /** Run profile document, instead of `profileId`. */
  profile?: unknown;
  /** Explicit run settings, for example `{ "trials": 5, "limits": { "maxCostUsd": 2 } }`. A `telemetryLevel` above the setting `runs.telemetryLevel` is refused with `validationFailed`. */
  settings?: unknown;
  /** Dimensions, groups or templates. Default: the profile's selection, otherwise `quick`, as in `waffle run`. `all` runs every dimension. An empty list is refused. */
  selection?: string[] | null;
  /** Steps to run: `behavior` (the cases), `performance` and `packs`, one or more of them. Default: the cases, and the performance step when the profile turns it on. Not empty. Task packs run whenever `packIds` names some, so `["packs"]` runs nothing else. `performance` needs a subject with `api` or `command` access. `packs` needs `packIds` and a subject with `harness` or `command` access. */
  steps?: string[] | null;
  /** Stored suites to load beside the built-in ones, at most 32. */
  suiteIds?: string[] | null;
  /** Packs to run, at most 32. They need a runner. */
  packIds?: string[] | null;
  /** `automatic` (default), `server` or `runner`. At most 16 characters. */
  executor?: string | null;
  /** Runner to use. At most 64 characters. */
  runnerId?: string | null;
  /** Labels a runner must have, at most 32. */
  runnerLabels?: string[] | null;
  /** Free labels, at most 32. */
  labels?: Record<string, string> | null;
  /** Up to 128 characters. Repeating a request with the same key returns the first run. The `Idempotency-Key` header does the same. At most 128 characters. */
  idempotencyKey?: string | null;
}

/** Change to a run. */
export interface RunUpdateRequest {
  /** Display name. At most 256 characters. */
  name?: string | null;
  /** Replaces every label, at most 32. */
  labels?: Record<string, string> | null;
}

/** Start a run again. */
export interface RunCloneRequest {
  /** Display name of the new run. At most 256 characters. */
  name?: string | null;
  /** Different subject. At most 64 characters. */
  subjectId?: string | null;
  /** As in `RunRequest`. At most 128 characters. */
  idempotencyKey?: string | null;
}

/** Repeat judging over stored transcripts. */
export interface RunReplayRequest {
  /** Judge. Required. At most 64 characters. */
  judgeId?: string | null;
  /** Display name of the new run. At most 256 characters. */
  name?: string | null;
  /** As in `RunRequest`. At most 128 characters. */
  idempotencyKey?: string | null;
}

/** Planned size of one dimension. */
export interface RunPlanDimension {
  /** Dimension id. */
  dimension: string;
  /** Cases. */
  cases: number;
  /** Cases the subject can run. */
  applicableCases: number;
  /** Trials. */
  trials: number;
}

/** An executor and whether it can do the run. */
export interface RunExecutorOption {
  /** `server` or `runner`. */
  executor: string;
  /** Runner. */
  runnerId: string | null;
  /** Name. */
  name: string;
  /** Whether it can run it now. */
  eligible: boolean;
  /** Why not. */
  reason: string | null;
  /** Command that allows the work, to run on the computer of the runner, or null when no command does. */
  remedy: string | null;
}

/** A sentence with its code, so that it can be shown in another language. */
export interface RunMessage {
  /** The sentence in English, exactly as in the list that shows it. */
  text: string;
  /** Stable code, one of `reportMessage`, `planMessage` or `resumeMessage` in the code lists. */
  code: string;
  /** Values in the sentence. */
  parameters: Record<string, string>;
}

/** One deliberate mistake that tests had to find. */
export interface TaskMutant {
  /** Id within the task. */
  id: string;
  /** Whether the mistake could be put into the code. */
  applied: boolean;
  /** Whether the tests found it. */
  killed: boolean;
  /** Explanation. Null when the run keeps no content. */
  reason: string | null;
}

/** What a run would do. */
export interface RunPlanResponse {
  /** Selected dimensions. */
  selection: string[];
  /** Resolved settings, at most 1,000. */
  settings: ResolvedSetting[];
  /** Size by dimension. */
  dimensions: RunPlanDimension[];
  /** Cases. */
  cases: number;
  /** Cases the subject can run. */
  applicableCases: number;
  /** Trials. */
  trials: number;
  /** Estimated requests. */
  estimatedRequests: number;
  /** Estimated input tokens. */
  estimatedInputTokens: number;
  /** Estimated output tokens. */
  estimatedOutputTokens: number;
  /** Estimated cost, when the subject has prices. */
  estimatedCostUsd: number | null;
  /** Estimated requests to the judge, without repeated ones. The counts above leave the judge out. */
  estimatedJudgeRequests: number;
  /** Estimated input tokens of the judge. */
  estimatedJudgeInputTokens: number;
  /** Estimated output tokens of the judge. */
  estimatedJudgeOutputTokens: number;
  /** Estimated cost of the judge at its own prices, or null when it has none or nothing is judged. */
  estimatedJudgeCostUsd: number | null;
  /** Warnings. */
  warnings: string[];
  /** Codes and values of the sentences in `warnings`, matched by equal text. A sentence without a code has no entry. */
  messages: RunMessage[];
  /** What the performance step would send, or null when it will not run. The estimates above leave it out. */
  performance: RunPlanPerformance | null;
  /** What the packs step would do, or null when the run names no pack. The counts above leave it out. Its tokens and cost are not estimated, because an agent decides itself how many requests it sends. */
  packs: RunPlanPacks | null;
  /** Executors, at most 100. */
  executors: RunExecutorOption[];
}

/** What the packs step of a run would do. */
export interface RunPlanPacks {
  /** Tasks that are turned on. */
  tasks: number;
  /** Trials of these tasks. */
  trials: number;
  /** Size by pack. */
  packs: RunPlanPack[];
}

/** Planned size of one task pack. */
export interface RunPlanPack {
  /** Pack. */
  packId: string;
  /** Name. */
  name: string;
  /** Tasks that are turned on. */
  tasks: number;
  /** Trials of these tasks. */
  trials: number;
}

/** What the performance step of a run would send. */
export interface RunPlanPerformance {
  /** Requests before retries. */
  estimatedRequests: number;
  /** Input tokens. */
  estimatedInputTokens: number;
  /** Most output tokens. */
  estimatedOutputTokens: number;
  /** Most cost in US dollars, when the subject has prices. */
  estimatedCostUsd: number | null;
  /** What is measured. */
  workloads: RunPlanWorkload[];
}

/** One set of timed requests a run would send. */
export interface RunPlanWorkload {
  /** Probe. */
  probe: string;
  /** Name of the workload. */
  name: string;
  /** Requests at the same time. */
  concurrency: number;
  /** Input size asked for. */
  targetInputTokens: number;
  /** Most output tokens of a request. */
  outputTokens: number;
  /** Requests, warm-up included and before retries. 0 when it is skipped. */
  requests: number;
  /** Why it will not run, in English, or null when it will. */
  skipReason: string | null;
}

/** What the performance step of a run found out besides its statistics and samples. */
export interface RunPerformance {
  /** Whether the run has a result of the step. Without one, the other fields say nothing. */
  measured: boolean;
  /** Whether everything planned was measured. */
  complete: boolean;
  /** Why it is not complete, in English. */
  incompleteReasons: string[];
  /** What to know when reading the numbers, in English. */
  warnings: string[];
  /** Codes and values of the sentences in incompleteReasons, warnings, timeoutReason, contextReason and the reasons of the workloads, found by their text. */
  messages: RunMessage[];
  /** When the step started, or null. */
  startedUtc: string | null;
  /** Milliseconds the step took. */
  durationMs: number;
  /** Requests of the step, warm-up and retries included. They are not part of the usage of the run. */
  requests: number;
  /** Input tokens of the step. */
  inputTokens: number;
  /** Output tokens of the step. */
  outputTokens: number;
  /** Whether some tokens were estimated. */
  tokensEstimated: boolean;
  /** Cost of the step in US dollars, or null without prices. */
  estimatedCostUsd: number | null;
  /** Suggested limit for a whole request in seconds, or null. */
  requestTimeoutSeconds: number | null;
  /** Suggested limit for silence in a streamed answer, in seconds, or null. */
  inactivityTimeoutSeconds: number | null;
  /** Silence in seconds after which work that uses the model counts as stuck, or null. */
  stallTimeoutSeconds: number | null;
  /** Measured requests behind the suggestions. */
  timeoutSamples: number;
  /** Why a suggestion is missing, in English, or null. */
  timeoutReason: string | null;
  /** Context size the run was set to, or null when it was not looked up. */
  configuredContextTokens: number | null;
  /** Context size the endpoint reports, or null. */
  reportedContextTokens: number | null;
  /** Where the endpoint reports it, or null. */
  contextSource: string | null;
  /** `notReported`, `equal`, `reportedSmaller` or `reportedLarger`, or null when it was not looked up. */
  contextComparison: string | null;
  /** Why the endpoint's context size is not known, in English, or null when it is known or was not looked up. */
  contextReason: string | null;
  /** Median time to the first output, or in total when the replies were not streamed, of new prompts, or null when the cache was not measured. */
  cacheColdMedianMs: number | null;
  /** Median time to the first output, or in total when the replies were not streamed, of repeated prompts, or null when the cache was not measured. */
  cacheWarmMedianMs: number | null;
  /** Runs of the same tenant that used the host during the measurement and made it wait, at most 10, with their present names. Runs that were deleted are left out. Empty when there were none, and when the other work belongs to another tenant: nothing tells that. */
  sharedRuns: RunReference[];
  /** What was measured. */
  workloads: RunPerformanceWorkload[];
  /** Whether error texts are left out because the caller may not read content. */
  contentWithheld: boolean;
}

/** Another run, by id and name. */
export interface RunReference {
  /** Id of the run. */
  id: string;
  /** Name of the run as it is now. */
  name: string;
}

/** Outcome of one set of timed requests. */
export interface RunPerformanceWorkload {
  /** Probe. */
  probe: string;
  /** Name of the workload. */
  name: string;
  /** Requests at the same time. */
  concurrency: number;
  /** Input size asked for. */
  targetInputTokens: number;
  /** Requests without warm-up, retries included. */
  requests: number;
  /** Requests that succeeded. */
  succeeded: number;
  /** Requests that failed. */
  failed: number;
  /** Requests that were sent again. */
  retries: number;
  /** Failed requests by kind of failure. */
  failures: Record<string, number>;
  /** Whether everything planned was measured. */
  complete: boolean;
  /** Why it was skipped, in English, or null. */
  skipReason: string | null;
  /** Why it is not complete, in English, or null. */
  incompleteReason: string | null;
  /** Successful requests per second, or null when it was not measured. */
  requestsPerSecond: number | null;
  /** Output tokens per second of all clients together, or null when it was not measured. */
  outputTokensPerSecond: number | null;
  /** Whether output tokens were estimated. */
  tokensEstimated: boolean;
}

/** Usage of a run. */
export interface RunUsage {
  /** Input tokens of the model for the cases. The other parts have fields of their own. */
  inputTokens: number;
  /** Output tokens of the model for the cases. */
  outputTokens: number;
  /** Requests to the model for the cases. */
  requests: number;
  /** Retries. */
  retries: number;
  /** Judge requests. */
  judgeRequests: number;
  /** Whether some counts are estimates. */
  tokensEstimated: boolean;
  /** Estimated cost of what the model did for the cases in US dollars. */
  estimatedCostUsd: number | null;
  /** Requests of the performance step. */
  measurementRequests: number;
  /** Input tokens of the performance step. */
  measurementInputTokens: number;
  /** Output tokens of the performance step. */
  measurementOutputTokens: number;
  /** Estimated cost of the performance step in US dollars, or null when it is not known. */
  measurementCostUsd: number | null;
  /** Input tokens of the judge, or null when none were measured. They are not among `inputTokens`. */
  judgeInputTokens: number | null;
  /** Output tokens of the judge, or null when none were measured. They are not among `outputTokens`. */
  judgeOutputTokens: number | null;
  /** Estimated cost of the judge in US dollars, or null when it used nothing or its prices are not known. It is not part of `estimatedCostUsd`. */
  judgeCostUsd: number | null;
  /** Requests of task packs that the subject reported. They are not among `requests`. */
  packRequests: number;
  /** Input tokens of task packs. They are not among `inputTokens`. */
  packInputTokens: number;
  /** Output tokens of task packs. They are not among `outputTokens`. */
  packOutputTokens: number;
  /** Estimated cost of task packs in US dollars, or null when it is not known. */
  packCostUsd: number | null;
  /** Requests of parts of the run that were given up because it started over, those to the judge included. */
  earlierRequests: number;
  /** Input tokens of those parts. */
  earlierInputTokens: number;
  /** Output tokens of those parts. */
  earlierOutputTokens: number;
  /** Estimated cost of those parts in US dollars, or null when it is not known. */
  earlierCostUsd: number | null;
  /** Those of `earlierRequests` that went to the judge. */
  earlierJudgeRequests: number;
  /** Those of `earlierInputTokens` that the judge used. */
  earlierJudgeInputTokens: number;
  /** Those of `earlierOutputTokens` that the judge used. */
  earlierJudgeOutputTokens: number;
  /** Estimated cost of those parts without the judge in US dollars, or null when it is not known. */
  earlierCostWithoutJudgeUsd: number | null;
  /** All requests of the run, those to the judge included. */
  totalRequests: number;
  /** All requests of the run except those to the judge. */
  totalRequestsWithoutJudge: number;
  /** All tokens of the run, as in `Run`. */
  totalTokens: number;
  /** Estimated cost of all of it in US dollars, as in `Run`. */
  totalCostUsd: number | null;
  /** All tokens of the run without those of the judge, as in `Run`. */
  totalTokensWithoutJudge: number;
  /** Estimated cost of the run without the judge in US dollars, as in `Run`. */
  totalCostWithoutJudgeUsd: number | null;
  /** Usage of trials by dimension, at most 100. */
  byDimension: UsageGroup[];
  /** Usage of trials by template, the 100 largest. */
  byTemplate: UsageGroup[];
  /** The parts of the total: `subject` for the cases, `performance`, `packs`, `judge`, and `earlier` for what was used before the run started over. Their tokens add up to `totalTokens`. When stored conversations were judged again, only the judge, and `byDimension` and `byTemplate` are empty: `parentRunId` names the run with the usage of the model. */
  byPurpose: UsageGroup[];
}

/** Usage of one group. */
export interface UsageGroup {
  /** Dimension, template, purpose, model or day. */
  key: string;
  /** Runs. */
  runs: number;
  /** Trials. Those of a run that was judged again count once. */
  trials: number;
  /** Requests of all parts of the runs, also those of performance steps and to judges. By dimension and template only those of the trials. */
  requests: number;
  /** Input tokens of the same parts. */
  inputTokens: number;
  /** Output tokens of the same parts. */
  outputTokens: number;
  /** Estimated cost of the same parts in US dollars. Null when no cost is known. */
  costUsd: number | null;
  /** Those of the requests that belong to a performance step. */
  measurementRequests: number;
  /** Those of the input tokens that belong to a performance step. */
  measurementInputTokens: number;
  /** Those of the output tokens that belong to a performance step. */
  measurementOutputTokens: number;
  /** The part of the cost that belongs to a performance step, or null when it is not known. */
  measurementCostUsd: number | null;
  /** Those of the requests that went to a judge. */
  judgeRequests: number;
  /** Those of the input tokens that a judge used. */
  judgeInputTokens: number;
  /** Those of the output tokens that a judge used. */
  judgeOutputTokens: number;
  /** The known part of the cost that belongs to a judge, or null when none is known. */
  judgeCostUsd: number | null;
  /** The known cost of the same parts without the judge in US dollars. A judge without prices does not make it null. */
  costWithoutJudgeUsd: number | null;
  /** Runs whose whole cost is known, which `costUsd` adds up. Always 0 by dimension and template. */
  pricedRuns: number;
  /** Runs that used tokens without a known cost, because their subject or judge has no prices. `costUsd` leaves those tokens out. Always 0 by dimension and template. */
  unpricedRuns: number;
  /** Those of `unpricedRuns` in which something other than the judge has no known cost. `costWithoutJudgeUsd` leaves those tokens out. */
  unpricedRunsWithoutJudge: number;
}

/** A bar on the timeline of a trial. */
export interface TimelineItem {
  /** Record id. */
  id: string;
  /** Record it belongs to. */
  parentId: string | null;
  /** `turn`, `request`, `attempt`, `toolCall`, `command`, `check` or `judgeVote`. */
  kind: string;
  /** Label. */
  name: string | null;
  /** Status. */
  status: string | null;
  /** Milliseconds from the start of the run. Null when it was not recorded. */
  startOffsetMs: number | null;
  /** Duration. */
  durationMs: number | null;
  /** Order within its kind. */
  position: number;
}

/** Baseline to create or change. */
export interface BaselineRequest {
  /** Display name. Required to create. At most 128 characters. */
  name?: string | null;
  /** Description. At most 1024 characters. */
  description?: string | null;
  /** Run with results. Required to create. At most 64 characters. */
  runId?: string | null;
}

/** Comparison to create or rename. */
export interface ComparisonRequest {
  /** Display name. At most 256 characters. */
  name?: string | null;
  /** Run compared with. Required to create unless `baselineId` is given. At most 64 characters. */
  baselineRunId?: string | null;
  /** Baseline, instead of `baselineRunId`. At most 64 characters. */
  baselineId?: string | null;
  /** Run under test. Required to create. At most 64 characters. */
  candidateRunId?: string | null;
  /** Largest drop that is not a regression. Default 0.02. */
  tolerance?: number | null;
}

/** A model on the leaderboard. The same model in another agent program is another entry. `docs/VALIDITY.md` explains the statistics and what a rank does not say. */
export interface LeaderboardEntry {
  /** Best place the results allow: one more than the models that are clearly better. Null without a rank. */
  rankFrom: number | null;
  /** Worst place the results allow: the models of the pool without those that are clearly worse. Null without a rank. */
  rankTo: number | null;
  /** Groups of the pool that the model belongs to, numbered from the best. No two models of a group can be told apart. */
  groups: number[];
  /** Number of the pool. Models are ranked only among those whose scores cover the same dimensions. 0 without a rank. */
  pool: number;
  /** Models in the pool. 0 without a rank. */
  poolModels: number;
  /** Smallest difference between two models of the pool that is found in 80 of 100 cases. Smaller ones may exist without being seen. Null without a rank. */
  smallestDifference: number | null;
  /** Why the model has no rank. Empty with a rank. */
  reasons: RunMessage[];
  /** Dimensions that count and could not be given to the model, for example because it has no tool calling. They are not scored 0. */
  notMeasured: string[];
  /** The run that the rank or its reasons come from. */
  runId: string;
  /** What was measured in that run, and how. */
  setup: LeaderboardSetup;
  /** The model against every other one of its pool. Empty without a rank. */
  comparisons: LeaderboardComparison[];
  /** Model, or the name of the subject when its model is not known. */
  model: string;
  /** Agent program that used the model, or null when it was called directly. The same model in another program is another entry. */
  harness: string | null;
  /** API style of the newest run, or null when it is not known. */
  provider: string | null;
  /** Subject of the newest run, or null when it is not known. */
  subjectId: string | null;
  /** Name of the subject of the newest run, or null when it is not known. */
  subjectName: string | null;
  /** Mean of the scores in the dimensions that count, or null without a rank. Minimum 0, maximum 1. */
  score: number | null;
  /** Lower bound of the 95% interval of the score, or null when it is not known. Minimum 0, maximum 1. */
  low: number | null;
  /** Upper bound of the 95% interval of the score, or null when it is not known. Minimum 0, maximum 1. */
  high: number | null;
  /** Cases behind the score that every model of the pool has in common. Without a rank the graded cases of the dimensions that count. */
  cases: number;
  /** Finished runs of the model with a score. */
  runs: number;
  /** `tokensPerSecond` of the newest run for which it is known, or null. Minimum 0, values that are not finite become null. */
  tokensPerSecond: number | null;
  /** Start of the newest run. */
  lastUtc: string;
  /** Scores by dimension, in the order of their ids. */
  dimensions: LeaderboardScore[];
}

/** What was measured, and how. A score belongs to this build of a model under these settings, not to its name. */
export interface LeaderboardSetup {
  /** How the weights of the model were made smaller, such as `Q4_K_M`. Null when the endpoint does not tell. */
  quantization: string | null;
  /** Number of parameters of the model as the endpoint writes it, such as `30.5B`. Null when it does not tell. */
  parameterSize: string | null;
  /** Context window that the endpoint gives the model, in tokens. Null when it does not tell. */
  contextTokens: number | null;
  /** Trials of each case. */
  trials: number;
  /** Seed of the cases. Null when it is not known. */
  seed: number | null;
  /** Largest context of a case, in tokens. Null when it is not known. */
  maxContextTokens: number | null;
  /** Most rounds of tool calls in a turn. Null when it is not known. */
  maxToolIterations: number | null;
  /** Sampling temperature. Null for the default of the endpoint. */
  temperature: number | null;
  /** Nucleus sampling. Null for the default of the endpoint. */
  topP: number | null;
  /** Limit on the tokens of a reply. Null for the default of the endpoint. */
  maxTokens: number | null;
  /** Reasoning effort that was asked for. Null for the default of the model. */
  reasoningEffort: string | null;
  /** Suite id to its version. Empty when the versions are not known. */
  suiteVersions: Record<string, string>;
}

/** A model compared with another one of its pool, on the same cases. */
export interface LeaderboardComparison {
  /** The other model. */
  model: string;
  /** Agent program of the other model. Null for a model behind an endpoint. */
  harness: string | null;
  /** Score of the entry minus that of the other model, -1 to 1. */
  difference: number;
  /** Standard error of the difference, from resamples of whole templates. */
  standardError: number;
  /** P-value of the difference after the correction for all pairs of the pool. */
  pValue: number;
  /** Whether the two models can be told apart. */
  separable: boolean;
}

/** Score of a model in one dimension of the leaderboard, from one run. */
export interface LeaderboardScore {
  /** Dimension id. */
  dimension: string;
  /** Score. */
  score: number;
  /** Lower bound of the 95% interval. */
  low: number | null;
  /** Upper bound of the 95% interval. */
  high: number | null;
  /** Graded cases. */
  cases: number;
  /** How sure the score is: `high`, `medium`, `low` or `insufficient`. */
  confidence: string;
  /** Sub-dimensions behind the score. */
  subDimensions: number;
  /** Whether the dimension measures what a model is able to do. The others show how it behaves and are never a part of the score. */
  capability: boolean;
  /** Whether it covers the same sub-dimensions as the scores of most models. Only then can it count. */
  comparable: boolean;
  /** Whether the dimension counts for the rank that was asked for. An entry without a rank has it too, for the dimensions that would count. */
  ranked: boolean;
  /** Model of the judge of the run. Null when it had none. */
  judgeModel: string | null;
  /** Run the score comes from. */
  runId: string;
  /** Name of the run. */
  runName: string;
  /** Start of the run. */
  atUtc: string;
}

/** How a template, or one of its cases, did over several models. A flag asks a person to look at the test. It never changes a score. */
export interface TestQualityEntry {
  /** Template id. */
  template: string;
  /** Case id. Null for the template as a whole. */
  caseKey: string | null;
  /** Dimension id. */
  dimension: string;
  /** Sub-dimension id. */
  subDimension: string;
  /** Models with a score for it, at least 5. */
  models: number;
  /** Cases of the template that count. 1 for a case. */
  cases: number;
  /** Share of the models that passed a case in every trial. For a template the mean over its cases. */
  solveRate: number;
  /** Mean score over the models. */
  meanScore: number;
  /** Correlation over the models between the score in this test and the mean score in all others, -1 to 1. Null when every model scored the same. */
  discrimination: number | null;
  /** Flags, from the list `testFlag`. */
  flags: string[];
  /** Whether a person should look at the template: nobody solves it, or it discriminates negatively. Always false for a case. */
  review: boolean;
}

/** Speed, use and behavior of a model, measured in the tests that its place on the leaderboard comes from. */
export interface ModelProfile {
  /** Best place on the leaderboard that the results allow, or null for a model without a rank. Its numbers can then cover other tests. */
  rankFrom: number | null;
  /** Worst place on the leaderboard that the results allow, or null for a model without a rank. */
  rankTo: number | null;
  /** Number of its pool on the leaderboard. Only models of one pool were measured in the same tests. 0 without a rank. */
  pool: number;
  /** Model, or the name of the subject when its model is not known. */
  model: string;
  /** Agent program that used the model, or null when it was called directly. */
  harness: string | null;
  /** Score on the leaderboard, or null without a rank. */
  score: number | null;
  /** Runs the numbers come from, the newest first. */
  runIds: string[];
  /** Hosts that answered. Speeds on different computers say little about the models. */
  endpointHosts: string[];
  /** Graded trials. */
  graded: number;
  /** Graded trials with the full score. */
  solved: number;
  /** Graded trials with a part of the score. */
  partial: number;
  /** Graded trials with a score of 0. */
  failed: number;
  /** Trials that ended with an error. They are not graded. */
  errors: number;
  /** Checks of the graded trials that count for the score. */
  checksTotal: number;
  /** Checks that passed. */
  checksPassed: number;
  /** Cases with two or more graded trials. */
  repeatedCases: number;
  /** Repeated cases with the same score in every trial. */
  steadyCases: number;
  /** Requests of the trials. */
  requests: number;
  /** Retries of the trials. */
  retries: number;
  /** Input tokens of the trials. */
  inputTokens: number;
  /** Output tokens of the trials, those of reasoning included. */
  outputTokens: number;
  /** Output tokens spent on reasoning, or null when the endpoint reported none. */
  reasoningTokens: number | null;
  /** Cost of the trials in USD, or null when a request has no price. */
  costUsd: number | null;
  /** Output tokens per second of the whole run, all parallel requests together, as on the leaderboard. Null when it is not known. */
  tokensPerSecond: number | null;
  /** Time the model took for a trial, waits inside Waffle left out. Null when it was not recorded, as in an imported report. */
  answerMs: ValueSpread | null;
  /** Time until the first output of a trial. Null when the endpoint did not stream. */
  firstOutputMs: ValueSpread | null;
  /** Output tokens per second within one trial. Null when its time or tokens are not known. */
  answerTokensPerSecond: ValueSpread | null;
  /** Output tokens of a trial. Null when none were reported. */
  answerTokens: ValueSpread | null;
  /** Results by dimension, in the order of their ids. */
  dimensions: ModelProfilePart[];
  /** Results by sub-dimension, in the order of their ids. */
  subDimensions: ModelProfilePart[];
  /** Results by test, in the order of their ids. */
  tests: ModelProfilePart[];
}

/** Results of a model in a part of its tests: a dimension, a sub-dimension or one test. */
export interface ModelProfilePart {
  /** Id of the dimension, sub-dimension or test. */
  id: string;
  /** Dimension it belongs to. */
  dimension: string;
  /** Score, or null when nothing was graded. */
  score: number | null;
  /** Graded trials. */
  trials: number;
  /** Graded trials with the full score. */
  solved: number;
  /** Median time the model took for a trial, or null when it is not known. */
  medianAnswerMs: number | null;
  /** Mean output tokens of a trial, or null when none were reported. */
  meanOutputTokens: number | null;
}

/** How a measurement is spread over the trials of a model. */
export interface ValueSpread {
  /** Trials with the measurement. */
  count: number;
  /** Mean. */
  mean: number;
  /** Smallest value. */
  minimum: number;
  /** 5th percentile, or null below 20 trials. */
  p05: number | null;
  /** 25th percentile. */
  p25: number;
  /** Median. */
  median: number;
  /** 75th percentile. */
  p75: number;
  /** 95th percentile by nearest rank, or null below 20 trials. */
  p95: number | null;
  /** Largest value. */
  maximum: number;
}

/** Score of a dimension in one run. */
export interface ScorePoint {
  /** Run. */
  runId: string;
  /** Run name. */
  runName: string;
  /** Subject. */
  subjectId: string | null;
  /** Model. */
  model: string | null;
  /** Dimension id, or `overall`. */
  dimension: string;
  /** Score. */
  score: number | null;
  /** Lower bound. */
  low: number | null;
  /** Upper bound. */
  high: number | null;
  /** Graded cases. */
  cases: number;
  /** What the run was asked to measure, such as `quick`. Empty when it is unknown. */
  selection: string[];
  /** Hash of the sub-dimensions behind the score. Only scores with the same value cover the same behaviors. */
  selectionHash: string;
  /** Sub-dimensions behind the score, the number that `selectionHash` covers. */
  subDimensions: number;
  /** Whether the run had a judge. Without one, the behaviors that only a judge can grade have no score. */
  judged: boolean;
  /** Whether every planned trial of the run ran. */
  complete: boolean;
  /** Start of the run. */
  atUtc: string;
}

/** Latency of a group of requests or trials. */
export interface LatencyGroup {
  /** Model. */
  key: string;
  /** `attempts`: the time of each request that was answered, without those that failed. `trials`: the model time of each graded trial, waits inside Waffle left out. `reports`: the duration of trials of which only a report is known, waits included. Replays are left out. */
  source: string;
  /** Measurements. */
  count: number;
  /** Minimum. */
  minimumMs: number | null;
  /** Median. */
  medianMs: number | null;
  /** Mean. */
  meanMs: number | null;
  /** 95th percentile. Null below 20 measurements. */
  p95Ms: number | null;
  /** Maximum. */
  maximumMs: number | null;
}

/** Errors of one kind. */
export interface ErrorGroup {
  /** Kind of error, one of `errorClass` in the code lists. */
  errorClass: string;
  /** Model. */
  model: string | null;
  /** Trials. */
  count: number;
  /** Runs. */
  runs: number;
  /** Most recent. */
  lastUtc: string | null;
  /** One error message. */
  example: string | null;
}

/** Runs to export. */
export interface ExportRequest {
  /** Runs, 1 to 100. Required. */
  runIds?: string[] | null;
  /** Format. Default `json`. More than one run gives a zip file. */
  format?: ExportFormat | null;
  /** Whether to include conversations. Default true. Needs the right to read content. */
  includeTranscripts?: boolean | null;
}

/** Runner to enroll. */
export interface RunnerEnrollmentRequest {
  /** Runner name. Required. At most 128 characters. It wins over a name that the runner sends when it enrolls. */
  name?: string | null;
  /** Labels, at most 32. */
  labels?: string[] | null;
  /** Lifetime of the token. Default 60. 1 to 1440. */
  expiresMinutes?: number | null;
}

/** A one-time token, shown only here. */
export interface RunnerEnrollmentResponse {
  /** Enrollment. */
  enrollment: RunnerEnrollment;
  /** Token for `waffle runner enroll`. */
  token: string;
}

/** What a runner says about itself when it enrolls. */
export interface RunnerRedeemRequest {
  /** One-time token. Required. At most 512 characters. */
  token?: string | null;
  /** Name the runner proposes. The name of the enrollment wins. At most 128 characters. */
  name?: string | null;
  /** Protocol version, `major.minor`. Required. At most 16 characters. */
  protocolVersion?: string | null;
  /** Waffle version of the runner. At most 64 characters. */
  waffleVersion?: string | null;
  /** Operating system. At most 256 characters. */
  platform?: string | null;
  /** Processor architecture. At most 32 characters. */
  architecture?: string | null;
  /** Labels, at most 64. Used when the enrollment has none. */
  labels?: string[] | null;
}

/** The new runner. The credential is shown only here. */
export interface RunnerRedeemResponse {
  /** Runner. */
  runnerId: string;
  /** Name of the runner. */
  name: string;
  /** Secret for the runner link. */
  credential: string;
}

/** Requests in one time bucket. */
export interface RequestHistoryBucket {
  /** Start. */
  bucketStartUtc: string;
  /** End. */
  bucketEndUtc: string;
  /** Responses below 400. */
  successCount: number;
  /** Responses of 400 and above. */
  failureCount: number;
  /** Mean duration. */
  averageDurationMs: number;
}

/** Requests over time. */
export interface RequestHistorySummary {
  /** Requests. */
  totalCount: number;
  /** Responses below 400. */
  totalSuccess: number;
  /** Responses of 400 and above. */
  totalFailure: number;
  /** Mean duration. */
  averageDurationMs: number;
  /** Every bucket of the range, at most 1,000. */
  buckets: RequestHistoryBucket[];
}

/** Result of a bulk deletion. */
export interface DeletedResponse {
  /** Records deleted. */
  deletedCount: number;
}

/** Health of the server. */
export interface HealthResponse {
  /** `healthy` from `/health`, `ready` or `notReady` from `/ready`, and `restarting` from the restart route. */
  status: string;
  /** Check to its result. `/ready` has `database` (`ok` or `databaseUnavailable`) and `server` (`ok` or `shuttingDown`). Empty for the other routes. */
  checks: Record<string, string>;
}

/** About the server. */
export interface ServerInfo {
  /** `Waffle`. */
  product: string;
  /** Version. */
  version: string;
  /** Commit. */
  commit: string | null;
  /** Runtime. */
  runtime: string;
  /** Operating system. */
  operatingSystem: string;
  /** Changes at every start. Event sequence numbers belong to one instance. */
  instanceId: string;
  /** Start. */
  startedUtc: string;
  /** `sqlite` or `postgresql`. */
  databaseType: string;
  /** Database schema version. */
  schemaVersion: number;
  /** Whether the built-in development keys are in use. */
  developmentKeys: boolean;
  /** Whether the server runs in a container. There, `127.0.0.1` is the container and not the computer it runs on. */
  inContainer: boolean;
  /** Whether the server itself can run evaluations. */
  serverExecutorAvailable: boolean;
  /** Runs in progress that the caller may see. */
  activeRuns: number;
  /** Runs waiting that the caller may see. */
  queuedRuns: number;
  /** Stored content. Zero unless the caller is a system administrator. */
  contentBytes: number;
  /** Content storage limit. */
  contentLimitBytes: number;
  /** Whether content storage passed its warning level. */
  contentWarning: boolean;
  /** Largest page. */
  maxPageSize: number;
}

/** A server setting. */
export interface SettingInfo {
  /** Setting name, for example `runs.maxActive`. */
  name: string;
  /** Group. */
  group: string;
  /** `text`, `integer`, `number`, `boolean` or `list`. */
  type: string;
  /** Name in words, in English. */
  title: string;
  /** Description in English. Technical words stand between backticks. */
  description: string;
  /** Unit of the number: `bytes`, `percent`, `seconds`, `minutes`, `hours` or `days`. Null when the value has none. */
  unit: string | null;
  /** Current value as text; lists are separated by commas. Always null for a secret. */
  value: string | null;
  /** Default as text. */
  defaultValue: string | null;
  /** Minimum. */
  minimum: number | null;
  /** Maximum. */
  maximum: number | null;
  /** Allowed values. Empty when any value of the type is allowed. */
  allowedValues: string[];
  /** Whether the value is secret. */
  secret: boolean;
  /** Whether a value is set. */
  isSet: boolean;
  /** `live` or `restart`. */
  applies: string;
  /** Variable that overrides it. */
  environmentVariable: string;
  /** Whether the environment sets it now. An overridden setting cannot be changed here. */
  overridden: boolean;
  /** Whether the saved value waits for a restart. */
  pendingRestart: boolean;
}

/** Every server setting. */
export interface SettingsResponse {
  /** Settings, a fixed list of fewer than 100. */
  settings: SettingInfo[];
  /** Whether a saved change waits for a restart. */
  restartRequired: boolean;
}

/** Settings to change. */
export interface SettingsUpdateRequest {
  /** Setting name to new value as text. Null restores the default. Send a secret only to replace it. */
  values?: Record<string, string> | null;
}

/** A problem with one field. */
export interface FieldError {
  /** Field in camel case, or a JSON path. */
  field: string;
  /** Stable code: `required`, `invalid`, `outOfRange`, `tooLong`, `unknown`, `notFound`, `duplicate` for a name or email address that another record has, `incorrect` for a wrong current password, `deleted` for a record of an earlier run that is gone, `inactive` for one that is turned off, `severalTenants` for runs that must belong to one tenant, `noReport` for a run without a report, or `unsafePath` for a path that leaves its folder. */
  code: string;
  /** English message. */
  message: string;
  /** Values for a translated message: `name` with `deleted`, `inactive` and `noReport`, and `path` with problems of uploaded files. Often empty. */
  parameters: Record<string, string>;
}

/** Every error has this shape. */
export interface ErrorResponse {
  /** Stable code. */
  code: string;
  /** English message. */
  message: string;
  /** Values for a translated message. */
  parameters: Record<string, string>;
  /** Field errors, at most 100. */
  fields: FieldError[];
  /** Request id, also in the `x-request-id` header. */
  requestId: string | null;
  /** Trace id. */
  traceId: string | null;
}
