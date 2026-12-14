namespace Test.Shared.Core
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Suites;

    /// <summary>
    /// A suite source backed by in-memory documents.
    /// </summary>
    public sealed class InMemorySuiteSource : ISuiteSource
    {
        private readonly List<SuiteDocument> _Docs = new List<SuiteDocument>();

        /// <inheritdoc />
        public string Name
        {
            get { return "memory"; }
        }

        /// <summary>
        /// Add a document.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <param name="content">Content.</param>
        /// <returns>This source.</returns>
        public InMemorySuiteSource Add(string path, string content)
        {
            _Docs.Add(new SuiteDocument { Path = path, Content = content, Source = Name });
            return this;
        }

        /// <inheritdoc />
        public Task<List<SuiteDocument>> ReadAllAsync(CancellationToken token)
        {
            return Task.FromResult(new List<SuiteDocument>(_Docs));
        }
    }
}
