namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A source of suite documents (embedded resources, a folder, or anything implemented in code).
    /// </summary>
    public interface ISuiteSource
    {
        /// <summary>
        /// Source name recorded in the report, for example embedded or a folder path.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Read every document of the source: suite files, fixtures and phrases.json.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Documents.</returns>
        /// <exception cref="Waffle.Exceptions.SuiteValidationException">The source cannot be read.</exception>
        Task<List<SuiteDocument>> ReadAllAsync(CancellationToken token);
    }
}
