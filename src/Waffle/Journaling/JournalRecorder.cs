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
                ServedModel = attempt.ServedModel
            });
        }

        internal Task TrialAsync(string caseId, TrialResult result, TrialTranscript? transcript, int judgeRequests)
        {
            ArgumentNullException.ThrowIfNull(result);
            return AppendAsync(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Trial, CaseId = caseId, Trial = result.Trial, Result = result, Transcript = transcript, JudgeRequests = judgeRequests });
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
            // What an incomplete step measured is measured again, but it was paid for.
            PerformanceResult kept = result.Complete ? result : new PerformanceResult { RunId = result.RunId, StartedUtc = result.StartedUtc, DurationMs = result.DurationMs, Model = result.Model, Seed = result.Seed, Usage = result.Usage };
            return AppendAsync(new RunJournalEntry { Kind = RunJournalEntryKindEnum.Performance, Performance = kept });
        }

        private async Task AppendAsync(RunJournalEntry entry)
        {
            if (!Active) return;
            try
            {
                // Finished work is stored even while the run is being canceled.
                await _Journal!.AppendAsync(RunJournalJson.Scrub(entry, _Secrets), CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ObjectDisposedException)
            {
                if (Interlocked.Exchange(ref _Failed, 1) == 0) _Warn(ReportMessages.JournalFailed(ex.Message));
            }
        }
    }
}
