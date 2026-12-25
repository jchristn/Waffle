import type { RecordKind } from '../api/records.ts';

/** Kinds the telemetry catalog uses, and the record of the contract each one describes. */
export const CATALOG_KINDS: Readonly<Record<string, RecordKind>> = {
  run: 'Run', phase: 'RunPhase', case: 'RunCase', trial: 'Trial', session: 'TrialSession', turn: 'Turn', request: 'ModelRequest', attempt: 'RequestAttempt', toolCall: 'ToolCallRecord',
  workspaceCommand: 'WorkspaceCommand', fileChange: 'FileChange', harnessEvent: 'HarnessEvent', check: 'Check', judgeVote: 'JudgeVote', performanceSample: 'PerformanceSample', event: 'RunEvent',
};
