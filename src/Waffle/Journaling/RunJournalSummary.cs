namespace Waffle.Journaling
{
    using System.Collections.Generic;

    /// <summary>
    /// What a host needs to know about an unfinished run before it resumes it.
    /// </summary>
    public sealed class RunJournalSummary
    {
        /// <summary>
        /// Plan of the run.
        /// </summary>
        public RunJournalPlan Plan { get; }

        /// <summary>
        /// Trials that ended and would not run again.
        /// </summary>
        public int FinishedTrials { get; }

        /// <summary>
        /// Whether errors ended the run: it stopped after identical errors, or passed its maximum error rate. False when
        /// something else ended it, and after it was resumed.
        /// </summary>
        public bool EndedByErrors { get; }

        /// <summary>
        /// Errored trials that EvaluationRequest.RetryErroredTrials would run again. Trials that ran out of their own time do
        /// not count.
        /// </summary>
        public int RepeatableTrials { get; }

        /// <summary>
        /// Trials that earlier resumes ran again.
        /// </summary>
        public int RepeatedTrials { get; }

        /// <summary>
        /// Summarize a journal.
        /// </summary>
        /// <param name="entries">Entries, oldest first. Not null.</param>
        /// <exception cref="System.ArgumentNullException">entries is null.</exception>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">The entries are not the journal of one run.</exception>
        public RunJournalSummary(IReadOnlyList<RunJournalEntry> entries)
        {
            Guard.NoNulls(entries, nameof(entries));
            JournalHistory history = new JournalHistory(entries);
            Plan = history.Plan;
            FinishedTrials = history.Finished.Count;
            EndedByErrors = history.EndedByErrors;
            RepeatableTrials = history.RepeatableTrials;
            RepeatedTrials = history.RepeatedTrials;
        }
    }
}
