export type StepName = 'behavior' | 'judging' | 'performance' | 'packs';
export type ScopeName = 'run' | 'step' | 'dimension' | 'subDimension' | 'template' | 'probe' | 'pack' | 'task';
export interface RunSettingInfo {
  name: string;
  group: string;
  type: 'integer' | 'number' | 'boolean' | 'text' | 'integerList';
  min?: number;
  max?: number;
  initial?: string;
  unit?: string;
  /** A ratio that people read and write in percent. The server and stored profiles keep the ratio. */
  percent?: boolean;
  affectsResults?: boolean;
  steps: readonly StepName[];
  scopes: readonly ScopeName[];
  choices?: readonly string[];
}

/** The settings of a run, as in the library's RunSettingCatalog. A test compares this list with the library's source. */
export const RUN_SETTINGS: readonly RunSettingInfo[] = [
  { name: 'seed', group: 'run', type: 'integer', min: -2147483648, max: 2147483647, affectsResults: true, steps: ['behavior'], scopes: ['run'] },
  { name: 'trials', group: 'iterations', type: 'integer', min: 1, max: 50, initial: '3', unit: 'trials', affectsResults: true, steps: ['behavior', 'packs'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'pack', 'task'] },
  { name: 'warmupIterations', group: 'iterations', type: 'integer', min: 0, max: 100, initial: '1', unit: 'iterations', affectsResults: true, steps: ['performance'], scopes: ['run', 'step', 'probe'] },
  { name: 'repetitions', group: 'iterations', type: 'integer', min: 1, max: 10000, initial: '5', unit: 'iterations', affectsResults: true, steps: ['performance'], scopes: ['run', 'step', 'probe'] },
  { name: 'variants', group: 'cases', type: 'integer', min: 1, max: 50, unit: 'variants', affectsResults: true, steps: ['behavior'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template'] },
  { name: 'minCases', group: 'cases', type: 'integer', min: 1, max: 5000, initial: '60', unit: 'cases', affectsResults: true, steps: ['behavior'], scopes: ['run', 'step', 'dimension'] },
  { name: 'minCasesPerSubDimension', group: 'cases', type: 'integer', min: 0, max: 1000, initial: '0', unit: 'cases', affectsResults: true, steps: ['behavior'], scopes: ['run', 'step', 'dimension', 'subDimension'] },
  { name: 'maxVariantsPerTemplate', group: 'cases', type: 'integer', min: 1, max: 10000, initial: '500', unit: 'variants', affectsResults: true, steps: ['behavior'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template'] },
  { name: 'enabled', group: 'cases', type: 'boolean', initial: 'true', affectsResults: true, steps: ['behavior', 'performance', 'packs', 'judging'], scopes: ['step', 'dimension', 'subDimension', 'template', 'probe', 'pack', 'task'] },
  { name: 'attemptTimeoutSeconds', group: 'time', type: 'integer', min: 1, max: 7200, unit: 'seconds', affectsResults: true, steps: ['behavior', 'judging', 'performance', 'packs'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'probe', 'pack', 'task'] },
  { name: 'firstOutputTimeoutSeconds', group: 'time', type: 'integer', min: 1, max: 7200, unit: 'seconds', affectsResults: true, steps: ['behavior', 'judging', 'performance'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'probe'] },
  { name: 'idleTimeoutSeconds', group: 'time', type: 'integer', min: 1, max: 7200, unit: 'seconds', affectsResults: true, steps: ['behavior', 'judging', 'performance'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'probe'] },
  { name: 'trialTimeoutSeconds', group: 'time', type: 'integer', min: 1, max: 86400, unit: 'seconds', affectsResults: true, steps: ['behavior', 'packs'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'pack', 'task'] },
  { name: 'stepTimeoutSeconds', group: 'time', type: 'integer', min: 1, max: 604800, unit: 'seconds', steps: ['behavior', 'performance', 'packs'], scopes: ['run', 'step'] },
  { name: 'runTimeoutSeconds', group: 'time', type: 'integer', min: 1, max: 604800, unit: 'seconds', steps: ['behavior', 'performance', 'packs'], scopes: ['run'] },
  { name: 'onTrialTimeout', group: 'time', type: 'text', initial: 'error', affectsResults: true, steps: ['behavior', 'packs'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'pack', 'task'], choices: ['error', 'fail'] },
  { name: 'temperature', group: 'sampling', type: 'number', min: 0, max: 2, affectsResults: true, steps: ['behavior', 'judging', 'performance'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'probe'] },
  { name: 'topP', group: 'sampling', type: 'number', min: 0, max: 1, affectsResults: true, steps: ['behavior', 'judging', 'performance'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'probe'] },
  { name: 'maxTokens', group: 'sampling', type: 'integer', min: 1, max: 2147483647, unit: 'tokens', affectsResults: true, steps: ['behavior', 'judging', 'performance'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'probe'] },
  { name: 'reasoningEffort', group: 'sampling', type: 'text', affectsResults: true, steps: ['behavior', 'judging', 'performance'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'probe'] },
  { name: 'samplingSeed', group: 'sampling', type: 'integer', min: -2147483648, max: 2147483647, affectsResults: true, steps: ['behavior', 'judging', 'performance'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'probe'] },
  { name: 'toolMode', group: 'tools', type: 'text', initial: 'auto', affectsResults: true, steps: ['behavior'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template'], choices: ['auto', 'native', 'off'] },
  { name: 'maxToolIterations', group: 'tools', type: 'integer', min: 1, max: 100, initial: '12', unit: 'rounds', affectsResults: true, steps: ['behavior'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template'] },
  { name: 'maxContextTokens', group: 'context', type: 'integer', min: 1024, max: 2000000, initial: '32768', unit: 'tokens', affectsResults: true, steps: ['behavior', 'performance'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'probe'] },
  { name: 'maxRetries', group: 'reliability', type: 'integer', min: 0, max: 20, initial: '4', unit: 'retries', steps: ['behavior', 'judging', 'performance', 'packs'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'probe', 'pack', 'task'] },
  { name: 'retryBaseDelayMs', group: 'reliability', type: 'integer', min: 0, max: 60000, initial: '1000', unit: 'ms', steps: ['behavior', 'judging', 'performance', 'packs'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'probe', 'pack', 'task'] },
  { name: 'maxErrorRate', group: 'reliability', type: 'number', min: 0, max: 1, initial: '0.05', percent: true, steps: ['behavior'], scopes: ['run', 'step'] },
  { name: 'stopAfterIdenticalErrors', group: 'reliability', type: 'integer', min: 0, max: 1000, initial: '5', unit: 'errors', steps: ['behavior'], scopes: ['run', 'step'] },
  { name: 'concurrency', group: 'throughput', type: 'integer', min: 1, max: 64, initial: '4', unit: 'trials', steps: ['behavior', 'performance', 'packs'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'probe', 'pack', 'task'] },
  { name: 'requestsPerMinute', group: 'throughput', type: 'integer', min: 1, max: 100000, unit: 'requests', steps: ['behavior', 'judging', 'performance', 'packs'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'probe', 'pack', 'task'] },
  { name: 'pauseBetweenTrialsMs', group: 'throughput', type: 'integer', min: 0, max: 600000, initial: '0', unit: 'ms', steps: ['behavior', 'performance', 'packs'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'probe', 'pack', 'task'] },
  { name: 'judge', group: 'judging', type: 'text', affectsResults: true, steps: ['judging'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template'] },
  { name: 'votes', group: 'judging', type: 'integer', min: 1, max: 15, initial: '1', unit: 'votes', affectsResults: true, steps: ['judging'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template'] },
  { name: 'votePolicy', group: 'judging', type: 'text', initial: 'majority', affectsResults: true, steps: ['judging'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template'], choices: ['majority', 'unanimous'] },
  { name: 'inputTokens', group: 'performance', type: 'integerList', min: 1, max: 2000000, initial: '4000, 32000', unit: 'tokens', affectsResults: true, steps: ['performance'], scopes: ['run', 'step', 'probe'] },
  { name: 'outputTokens', group: 'performance', type: 'integer', min: 1, max: 100000, initial: '256', unit: 'tokens', affectsResults: true, steps: ['performance'], scopes: ['run', 'step', 'probe'] },
  { name: 'concurrencyLevels', group: 'performance', type: 'integerList', min: 1, max: 1024, initial: '1, 2, 4', unit: 'requests', affectsResults: true, steps: ['performance'], scopes: ['run', 'step', 'probe'] },
  { name: 'telemetryLevel', group: 'capture', type: 'text', initial: 'standard', steps: ['behavior', 'judging', 'performance', 'packs'], scopes: ['run', 'step'], choices: ['summary', 'standard', 'full'] },
  { name: 'captureContent', group: 'capture', type: 'boolean', steps: ['behavior', 'judging', 'performance', 'packs'], scopes: ['run', 'step', 'dimension'] },
  { name: 'streaming', group: 'capture', type: 'text', initial: 'off', affectsResults: true, steps: ['behavior', 'judging', 'performance'], scopes: ['run', 'step', 'dimension', 'subDimension', 'template', 'probe'], choices: ['off', 'auto', 'on'] },
  { name: 'limits.maxTokens', group: 'limits', type: 'integer', min: 1, max: 9000000000000000, unit: 'tokens', steps: ['behavior', 'performance', 'packs'], scopes: ['run', 'step'] },
  { name: 'limits.maxCostUsd', group: 'limits', type: 'number', min: 0, max: 1000000000, unit: 'USD', steps: ['behavior', 'performance', 'packs'], scopes: ['run', 'step'] },
  { name: 'limits.maxRequests', group: 'limits', type: 'integer', min: 1, max: 9000000000000000, unit: 'requests', steps: ['behavior', 'performance', 'packs'], scopes: ['run', 'step'] },
  { name: 'limits.includeJudge', group: 'limits', type: 'boolean', initial: 'true', steps: ['behavior', 'packs'], scopes: ['run', 'step'] },
];
