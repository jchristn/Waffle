namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using Waffle.Server.Core.Database.Tables;
    using Waffle.Server.Core.Models;

    internal static class TableRegistry
    {
        private static readonly Dictionary<Type, object> _Tables = new Dictionary<Type, object>
        {
            { typeof(Tenant), TenantTable.Map },
            { typeof(User), UserTable.Map },
            { typeof(Credential), CredentialTable.Map },
            { typeof(Session), SessionTable.Map },
            { typeof(AuditEvent), AuditEventTable.Map },
            { typeof(Secret), SecretTable.Map },
            { typeof(Subject), SubjectTable.Map },
            { typeof(Judge), JudgeTable.Map },
            { typeof(Profile), ProfileTable.Map },
            { typeof(Suite), SuiteTable.Map },
            { typeof(SuiteFile), SuiteFileTable.Map },
            { typeof(StoredTestChange), StoredTestChangeTable.Map },
            { typeof(TestSet), TestSetTable.Map },
            { typeof(Pack), PackTable.Map },
            { typeof(PackFile), PackFileTable.Map },
            { typeof(Runner), RunnerTable.Map },
            { typeof(RunnerEvent), RunnerEventTable.Map },
            { typeof(RunnerEnrollment), RunnerEnrollmentTable.Map },
            { typeof(Run), RunTable.Map },
            { typeof(RunSetting), RunSettingTable.Map },
            { typeof(RunPhase), RunPhaseTable.Map },
            { typeof(RunEvent), RunEventTable.Map },
            { typeof(RunJournalEntry), RunJournalEntryTable.Map },
            { typeof(RunLabel), RunLabelTable.Map },
            { typeof(RunDimension), RunDimensionTable.Map },
            { typeof(RunSubDimension), RunSubDimensionTable.Map },
            { typeof(RunCase), RunCaseTable.Map },
            { typeof(Trial), TrialTable.Map },
            { typeof(Check), CheckTable.Map },
            { typeof(JudgeVote), JudgeVoteTable.Map },
            { typeof(TaskResult), TaskResultTable.Map },
            { typeof(PerformanceSample), PerformanceSampleTable.Map },
            { typeof(PerformanceSummary), PerformanceSummaryTable.Map },
            { typeof(TrialSession), TrialSessionTable.Map },
            { typeof(Turn), TurnTable.Map },
            { typeof(ModelRequest), ModelRequestTable.Map },
            { typeof(RequestAttempt), RequestAttemptTable.Map },
            { typeof(ToolCallRecord), ToolCallRecordTable.Map },
            { typeof(WorkspaceCommand), WorkspaceCommandTable.Map },
            { typeof(FileChange), FileChangeTable.Map },
            { typeof(HarnessEvent), HarnessEventTable.Map },
            { typeof(Payload), PayloadTable.Map },
            { typeof(PayloadReference), PayloadReferenceTable.Map },
            { typeof(Baseline), BaselineTable.Map },
            { typeof(Comparison), ComparisonTable.Map },
            { typeof(Job), JobTable.Map },
            { typeof(RequestHistoryEntry), RequestHistoryEntryTable.Map }
        };

        internal static Table<T> For<T>() where T : class
        {
            return (Table<T>)_Tables[typeof(T)];
        }
    }
}
