namespace Waffle.Journaling
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Judging;
    using Waffle.Performance;
    using Waffle.Reporting;

    /// <summary>
    /// Writes the progress of a run to its journal, without secrets. When the journal fails during the run, the run goes on
    /// without it and the report says so. Thread safe.
    /// </summary>
    internal sealed class JournalRecorder
    {
        private readonly IRunJournal? _Journal;
        private readonly List<string> _Secrets;
        private readonly Action<ReportMessage> _Warn;
        private int _Failed = 0;

        internal bool Active
        {
            get { return _Journal != null && Volatile.Read(ref _Failed) == 0; }
        }

        internal JournalRecorder(IRunJournal? journal, IEnumerable<string> secrets, Action<ReportMessage> warn)
        {
            ArgumentNullException.ThrowIfNull(secrets);
            _Journal = journal;
            _Secrets = secrets.Where(s => !String.IsNullOrEmpty(s)).ToList();
            _Warn = Guard.NotNull(warn, nameof(warn));
        }

        internal async Task BeginAsync(RunJournalPlan plan, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(plan);
            // A journal that cannot be started is a mistake to report before anything is sent.
            if (_Journal == null) return;
            try
            {
                await _Journal.AppendAsync(RunJournalJson.Scrub(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Plan, Plan = plan }, _Secrets), token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new WaffleConfigurationException("The journal cannot be written: " + ex.Message, ex);
            }
        }

        internal Task AttemptAsync(string caseId, int trial, AttemptMeasurement attempt)
        {
            ArgumentNullException.ThrowIfNull(attempt);
            return AppendAsync(new RunJournalEntry
            {
                Kind = RunJournalEntryKindEnum.Attempt,
                CaseId = caseId,
                Trial = trial,
                InputTokens = attempt.InputTokens,
                OutputTokens = attempt.OutputTokens,
                TokensEstimated = attempt.TokensEstimated ? true : null,
                EmptyAnswer = attempt.Error == null && !attempt.Canceled ? attempt.EmptyAnswer : null,
                ServedModel = attempt.ServedModel
            });
        }

        internal Task TrialAsync(string caseId, TrialResult result, TrialTranscript? transcript, JudgeMeter judge)
        {
            ArgumentNullException.ThrowIfNull(result);
            return AppendAsync(WithJudge(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Trial, CaseId = caseId, Trial = result.Trial, Result = result, Transcript = transcript }, judge));
        }

        /// <summary>
        /// Record what the judge used for a trial that will run again.
        /// </summary>
        internal Task JudgedAsync(string caseId, int trial, JudgeMeter judge)
        {
            return AppendAsync(WithJudge(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Judging, CaseId = caseId, Trial = trial }, judge));
        }

        private static RunJournalEntry WithJudge(RunJournalEntry entry, JudgeMeter judge)
        {
            ArgumentNullException.ThrowIfNull(judge);
            entry.JudgeRequests = (int)Math.Min(judge.Requests, Int32.MaxValue);
            entry.JudgeInputTokens = judge.InputTokens;
            entry.JudgeOutputTokens = judge.OutputTokens;
            entry.JudgeCostUsd = judge.CostUsd;
            entry.JudgeTokensEstimated = judge.Estimated ? true : null;
            return entry;
        }

        internal Task NoteAsync(RunJournalEntryKindEnum kind, string? reason)
        {
            return AppendAsync(new RunJournalEntry { Kind = Guard.Defined(kind, nameof(kind)), Reason = reason });
        }

        internal Task ResumedAsync(int repeatedTrials)
        {
            Guard.Range(repeatedTrials, 0, Int32.MaxValue, nameof(repeatedTrials));
            return AppendAsync(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Resumed, RepeatedTrials = repeatedTrials > 0 ? repeatedTrials : null });
        }

        internal Task EndedAsync(string? reason, bool byErrors)
        {
            return AppendAsync(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Ended, Reason = reason, EndedByErrors = byErrors ? true : null });
        }

        internal Task PerformanceAsync(PerformanceResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            return AppendAsync(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Performance, Performance = result });
        }

        private async Task AppendAsync(RunJournalEntry entry)
        {
            if (!Active) return;
            try
            {
                // Finished work is stored even while the run is being canceled.
                await _Journal!.AppendAsync(RunJournalJson.Scrub(entry, _Secrets), CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // Any kind: a journal can come from the application, and a trial that failed here would keep its place in the run.
                if (Interlocked.Exchange(ref _Failed, 1) == 0) _Warn(ReportMessages.JournalFailed(ex.Message));
            }
        }
    }
}
