namespace Waffle.Journaling
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Keeps the progress of one run so that WaffleEvaluator.ResumeAsync can continue it. Waffle removes the request's
    /// secret values from every entry first. Implementations must be thread safe and must have stored an entry when
    /// AppendAsync returns.
    /// </summary>
    public interface IRunJournal
    {
        /// <summary>
        /// Add an entry. The Plan entry comes first.
        /// </summary>
        /// <param name="entry">Entry. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">A Plan entry was given to a journal that already
        /// holds a run.</exception>
        /// <exception cref="System.IO.IOException">The entry could not be stored.</exception>
        Task AppendAsync(RunJournalEntry entry, CancellationToken token);

        /// <summary>
        /// Read every entry in the order written.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Entries.</returns>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">The journal is missing or damaged.</exception>
        Task<List<RunJournalEntry>> ReadAsync(CancellationToken token);
    }
}
