namespace Waffle.Server.Core.Catalog
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Suites;

    /// <summary>
    /// Gives the library the documents of an uploaded suite.
    /// </summary>
    public sealed class StoredSuiteSource : ISuiteSource
    {
        private readonly IReadOnlyDictionary<string, string> _Files;

        /// <inheritdoc />
        public string Name { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="name">Name, shown as the source of its templates.</param>
        /// <param name="files">Path to text.</param>
        public StoredSuiteSource(string name, IReadOnlyDictionary<string, string> files)
        {
            Name = Require.NotBlank(name, nameof(name));
            _Files = Require.NotNull(files, nameof(files));
        }

        /// <inheritdoc />
        public Task<List<SuiteDocument>> ReadAllAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(_Files.Select(f => new SuiteDocument { Path = f.Key, Content = f.Value, Source = Name }).ToList());
        }
    }
}
