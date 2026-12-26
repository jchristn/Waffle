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

        /// <inheritdoc />
        public Task<List<SuiteDocument>> ReadAllAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(_Files.Select(f => new SuiteDocument { Path = f.Name, Content = f.Content, Source = Name }).ToList());
        }
    }
}
