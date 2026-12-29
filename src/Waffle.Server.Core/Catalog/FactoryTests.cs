namespace Waffle.Server.Core.Catalog
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Services;
    using Waffle.Suites;

    /// <summary>
    /// Reads the changes of a tenant to the tests that ship with Waffle and puts them on top of the originals.
    /// </summary>
    internal sealed class FactoryTests
    {
        private const int _Kept = 8;
        private const long _KeptChars = 16L * 1024 * 1024;
        private readonly SemaphoreSlim _Reading = new SemaphoreSlim(1, 1);
        private IReadOnlyList<SuiteText>? _Documents = null;
        private readonly IDatabase _Database;
        private readonly CatalogService _Catalog;
        private readonly ConcurrentDictionary<string, FactoryLayer> _Layers = new ConcurrentDictionary<string, FactoryLayer>();

        internal FactoryTests(IDatabase database, CatalogService catalog)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Catalog = Require.NotNull(catalog, nameof(catalog));
        }

        internal async Task<FactoryLayer> ReadAsync(string tenantId, CancellationToken token)
        {
            Require.NotBlank(tenantId, nameof(tenantId));
            List<StoredTestChange> stored = await ListAsync(tenantId, false, token).ConfigureAwait(false);
            if (stored.Count < 1) return new FactoryLayer(null, stored, new Dictionary<string, string>(), await _Catalog.BuiltInAsync(token).ConfigureAwait(false));
            // The hash of a change covers its text, so equal lists mean equal tests.
            if (_Layers.TryGetValue(KeyOf(tenantId, stored), out FactoryLayer? known)) return known;
            stored = await ListAsync(tenantId, true, token).ConfigureAwait(false);
            FactoryLayer ret = await BuildAsync(stored, token).ConfigureAwait(false);
            if (stored.Sum(c => c.SizeChars) > _KeptChars) return ret;
            if (_Layers.Count >= _Kept) _Layers.Clear();
            _Layers[KeyOf(tenantId, stored)] = ret;
            return ret;
        }

        /// <summary>
        /// Put changes on top of the originals. One that cannot be used is left out and named.
        /// </summary>
        /// <param name="changes">Changes with their text.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Layer.</returns>
        internal async Task<FactoryLayer> BuildAsync(List<StoredTestChange> changes, CancellationToken token)
        {
            Require.NotNull(changes, nameof(changes));
            Dictionary<string, string> problems = new Dictionary<string, string>(StringComparer.Ordinal);
            if (changes.Count < 1) return new FactoryLayer(null, changes, problems, await _Catalog.BuiltInAsync(token).ConfigureAwait(false));
            LoadedSuites loaded;
            try
            {
                loaded = await LoadAsync(changes, token).ConfigureAwait(false);
            }
            catch (SuiteValidationException)
            {
                foreach (StoredTestChange change in changes)
                {
                    try
                    {
                        await LoadAsync(new List<StoredTestChange> { change }, token).ConfigureAwait(false);
                    }
                    catch (SuiteValidationException e)
                    {
                        problems[change.TestId] = e.Message;
                    }
                }
                List<StoredTestChange> usable = changes.Where(c => !problems.ContainsKey(c.TestId)).ToList();
                loaded = usable.Count < 1 ? await _Catalog.BuiltInAsync(token).ConfigureAwait(false) : await LoadAsync(usable, token).ConfigureAwait(false);
            }
            // With a change that cannot be loaded, the hash of the library does not cover all of them.
            string hash = problems.Count < 1 ? loaded.ChangesHash! : FileSet.HashOf(Encoding.UTF8.GetBytes(String.Join("\n", changes.OrderBy(c => c.TestId, StringComparer.Ordinal).Select(c => c.TestId + " " + c.Hash))));
            return new FactoryLayer(hash, changes, problems, loaded);
        }

        internal async Task<List<StoredTestChange>> ListAsync(string tenantId, bool texts, CancellationToken token)
        {
            Require.NotBlank(tenantId, nameof(tenantId));
            List<StoredTestChange> ret = new List<StoredTestChange>();
            // A page of texts is small, because a single one can have millions of characters.
            EnumerationQuery query = new EnumerationQuery { Ordering = Enums.EnumerationOrderEnum.NameAscending, MaxResults = texts ? 20 : EnumerationQuery.MaxPageSize };
            do
            {
                EnumerationResult<StoredTestChange> page = await _Database.TestChanges.EnumerateAsync(TenantScope.For(tenantId), query, texts, token).ConfigureAwait(false);
                ret.AddRange(page.Objects);
                query.ContinuationToken = page.ContinuationToken;
            }
            while (query.ContinuationToken != null);
            return ret;
        }

        /// <summary>
        /// The documents that ship with Waffle, as text.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Documents.</returns>
        internal async Task<IReadOnlyList<SuiteText>> DocumentsAsync(CancellationToken token)
        {
            if (_Documents != null) return _Documents;
            await _Reading.WaitAsync(token).ConfigureAwait(false);
            try
            {
                return _Documents ??= (await new EmbeddedSuiteSource().ReadAllAsync(token).ConfigureAwait(false)).Where(d => SuiteText.IsDocument(d.Path)).Select(d => SuiteText.Parse(d.Path, d.Content)).Where(d => d != null).Select(d => d!).ToList();
            }
            finally
            {
                _Reading.Release();
            }
        }

        private static string KeyOf(string tenantId, IEnumerable<StoredTestChange> changes)
        {
            return tenantId + "\n" + String.Join("\n", changes.Select(c => c.TestId + " " + c.Hash + " " + c.BaseVersion + " " + c.UpdatedUtc.Ticks).Order(StringComparer.Ordinal));
        }

        private Task<LoadedSuites> LoadAsync(List<StoredTestChange> changes, CancellationToken token)
        {
            return _Catalog.Evaluator.LoadSuitesAsync(new EvaluationRequest { SuiteSources = new List<ISuiteSource> { new StoredSuiteSource(TestSets.ChangesName, TestSets.Files(changes)) } }, token);
        }
    }
}
