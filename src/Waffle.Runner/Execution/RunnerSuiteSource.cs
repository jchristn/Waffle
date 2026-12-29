namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;
    using Waffle.Suites;

    /// <summary>
    /// Suite files that came with an offer. Thread safe.
    /// </summary>
    public class RunnerSuiteSource : ISuiteSource
    {
        private readonly List<RunnerSuiteFile> _Files;
        private readonly List<SuiteDocument> _Sent = new List<SuiteDocument>();

        /// <inheritdoc />
        public string Name
        {
            get { return "server"; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="files">Files. Not null.</param>
        /// <exception cref="ArgumentNullException">Files is null.</exception>
        public RunnerSuiteSource(IEnumerable<RunnerSuiteFile> files)
        {
            files = RunnerGuard.NoNulls(files, nameof(files));
            _Files = files.ToList();
        }

        /// <summary>
        /// Instantiate with files that came in parts ahead of the offer.
        /// </summary>
        /// <param name="files">Files of the offer. Not null.</param>
        /// <param name="sent">Files that came in parts. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public RunnerSuiteSource(IEnumerable<RunnerSuiteFile> files, IEnumerable<SuiteDocument> sent) : this(files)
        {
            _Sent = RunnerGuard.NoNulls(sent, nameof(sent)).ToList();
        }

        /// <inheritdoc />
        public Task<List<SuiteDocument>> ReadAllAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(_Files.Select(f => new SuiteDocument { Path = f.Name, Content = f.Content, Source = Name })
                .Concat(_Sent.Select(f => new SuiteDocument { Path = f.Path, Content = f.Content, Source = Name })).ToList());
        }
    }
}
