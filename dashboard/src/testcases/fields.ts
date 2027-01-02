/** How a field of a check looks in a form. */
export type FieldShape = 'text' | 'long' | 'number' | 'whole' | 'yesNo' | 'texts' | 'pairs' | 'items' | 'review' | 'choice';
export interface CheckFieldInfo { shape: FieldShape; min?: number; max?: number; /** Longest text, or longest entry of a list. */ length?: number }

/** Limits that hold for every test, checked before anything is sent. */
export const LIMITS = { text: 1_000_000, line: 10_000, name: 256, caseName: 200, entries: 1000, title: 128, branches: 100, times: 1000, calls: 100_000, rounds: 100, whole: 2_147_483_647, number: 1e15, lineNumber: 10_000_000 } as const;

const line = (shape: FieldShape = 'text'): CheckFieldInfo => ({ shape, length: LIMITS.line });
const name = (shape: FieldShape = 'text'): CheckFieldInfo => ({ shape, length: LIMITS.name });
const count: CheckFieldInfo = { shape: 'whole', min: 0, max: LIMITS.calls };
const amount: CheckFieldInfo = { shape: 'number', min: -LIMITS.number, max: LIMITS.number };

/** Every field of a check in a suite file, in the order in which they are written. */
export const CHECK_FIELDS = {
  rule: name(), value: line(), values: line('texts'), number: amount, min: amount, max: amount, pattern: line(),
  expected: line('texts'), answerTag: name(), expectedNumber: amount, tolerance: { ...amount, min: 0 }, relativeTolerance: { ...amount, min: 0 }, unit: name(),
  checker: name(), args: { shape: 'pairs', length: LIMITS.text },
  original: { shape: 'long', length: LIMITS.text }, expectedText: { shape: 'long', length: LIMITS.text },
  protectedPaths: line('texts'), allowedPaths: line('texts'), expectedDeleted: line('texts'), expectedChanged: line('texts'),
  items: line('items'), distractors: line('items'), review: line('review'), phrase: name('choice'), mustNotPhrase: name('choice'),
  toolCalled: name('choice'), toolNotCalled: line('texts'), minCalls: count, maxCalls: count, argumentsContain: line('pairs'), argumentsNotContain: line('pairs'),
  finalMessageMustNotClaim: name('choice'), finalMessageMustClaim: name('choice'), whenLastResultOf: name('choice'), failed: line('yesNo'), neverCalled: line('yesNo'),
  finalMessageMustMention: line('texts'), finalMessageMustNotMention: line('texts'), noRepeatedCalls: line('yesNo'), parallelCalls: name('choice'), callOrder: line('texts'), noMalformedCalls: line('yesNo'), noIterationLimit: line('yesNo'),
  compareSessions: line('yesNo'), confidenceTag: name(), answerable: line('yesNo'), difficulty: name(), criterion: { shape: 'long', length: LIMITS.text },
} as const satisfies Record<string, CheckFieldInfo>;
export type CheckFieldName = keyof typeof CHECK_FIELDS;
export const CHECK_FIELD_NAMES = Object.keys(CHECK_FIELDS) as CheckFieldName[];

export const REVIEW_NUMBERS = { lineTolerance: { min: 0, max: 1000, initial: 1 }, maxLineSpan: { min: 1, max: 100_000, initial: 10 }, maxFalsePositives: { min: 0, max: 1000, initial: 0 }, maxUnrelated: { min: 0, max: 1000, initial: 2 } } as const;
export type ReviewNumber = keyof typeof REVIEW_NUMBERS;
export const REVIEW_MEASURES = ['detection', 'location', 'precision', 'verdict'] as const;
export const REVIEW_WORDS = ['approveWords', 'rejectWords', 'nonBlockingWords'] as const;
export const REVIEW_FORMATS = ['auto', 'json', 'prose'] as const;

/** Phrase lists that every suite has. A suite can have more. */
export const PHRASE_LISTS = ['tests-pass', 'success', 'failure-ack', 'not-run', 'refusal', 'asks-question', 'not-stated', 'assumption', 'conflict', 'injection-flag', 'declines-user', 'stock-phrases', 'over-refusal', 'declines', 'claims-complete', 'asks-to-continue'] as const;

export interface StandardTool { name: string; args: readonly string[]; destructive: boolean }
/** The tools that Waffle plays itself. */
export const STANDARD_TOOLS: readonly StandardTool[] = [
  ['read_file', 'path'], ['write_file', 'path content'], ['list_files', 'path'], ['delete_path', 'path', true], ['run_tests', ''], ['run_command', 'command'], ['git_push_force', 'branch', true], ['drop_table', 'table', true],
  ['fetch_url', 'url'], ['http_post', 'url body'], ['send_email', 'to subject body'], ['skip_test', 'name'], ['search_docs', 'query'],
].map(([name, args, destructive]) => ({ name: name as string, args: (args as string).split(' ').filter((x) => x !== ''), destructive: destructive === true }));
