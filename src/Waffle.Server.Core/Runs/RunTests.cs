namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Services;
    using Waffle.Suites;

    /// <summary>
    /// The tests of a run as they are when it is created: its own suites, and the changes of tests that ship with Waffle.
    /// </summary>
    internal sealed class RunTests
    {
        internal List<TestSet> Sets { get; } = new List<TestSet>();

        internal string? ChangesHash { get; private set; } = null;

        internal List<ChangedTest> Changed { get; private set; } = new List<ChangedTest>();

        internal FactoryTestsEnum FactoryTests
        {
            get { return ChangesHash == null ? FactoryTestsEnum.Original : FactoryTestsEnum.Changed; }
        }

        // Of an earlier run, whatever happened to its suites and changes since.
        internal static RunTests Of(Run run, IEnumerable<TestSet> sets)
        {
            Require.NotNull(run, nameof(run));
            RunTests ret = new RunTests { ChangesHash = run.ChangesHash, Changed = run.ChangedTests };
            ret.Sets.AddRange(Require.NotNull(sets, nameof(sets)).Select(s => new TestSet { TenantId = run.TenantId, Hash = s.Hash, Name = s.Name, Files = s.Files }));
            return ret;
        }

        /// <summary>
        /// Take the tests as they are now.
        /// </summary>
        /// <param name="catalog">Suites.</param>
        /// <param name="caller">Caller in the tenant of the run.</param>
        /// <param name="suiteIds">Own suites.</param>
        /// <param name="wanted">Version of the tests that ship with Waffle, or null for that of the tenant.</param>
        /// <param name="selection">What runs, or null when no cases run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Tests.</returns>
        internal static async Task<RunTests> ReadAsync(CatalogService catalog, Caller caller, IReadOnlyList<string> suiteIds, FactoryTestsEnum? wanted, IReadOnlyList<string>? selection, CancellationToken token)
        {
            Require.NotNull(catalog, nameof(catalog));
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteIds, nameof(suiteIds));
            string tenantId = caller.Scope.TenantId ?? caller.Tenant.Id;
            RunTests ret = new RunTests();
            ret.Sets.AddRange(await catalog.SetsAsync(caller.Scope, tenantId, suiteIds, token).ConfigureAwait(false));
            if (wanted == FactoryTestsEnum.Original || selection == null) return ret;
            FactoryLayer layer = await catalog.Factory.ReadAsync(tenantId, token).ConfigureAwait(false);
            if (layer.Changes.Count < 1) return ret;
            HashSet<string>? selected = await SelectedAsync(catalog, ret.Sets, selection, token).ConfigureAwait(false);
            // Changes of tests that do not take part would only keep the scores apart from others with the same tests.
            List<StoredTestChange> used = layer.Changes.Values.Where(c => selected == null || selected.Contains(c.TestId) || layer.Problems.ContainsKey(c.TestId)).OrderBy(c => c.TestId, StringComparer.Ordinal).ToList();
            if (used.Count < 1) return ret;
            StoredTestChange? broken = used.FirstOrDefault(c => layer.Problems.ContainsKey(c.TestId));
            if (broken != null) throw ServerException.Invalid("factoryTests", "invalid", "Your change of the test " + broken.TestId + " cannot be used any more. Restore the original, or start the run with the original tests. " + layer.Problems[broken.TestId], "test", broken.TestId);
            TestSet set = TestSets.Create(tenantId, TestSets.ChangesName, TestSets.Files(used));
            ret.ChangesHash = (await catalog.Factory.BuildAsync(used, token).ConfigureAwait(false)).Hash;
            ret.Changed = used.Select(c => new ChangedTest { Id = c.TestId, Enabled = layer.Loaded.Suites.SelectMany(s => s.Suite.Templates).First(t => t.Id == c.TestId).IsEnabled }).ToList();
            ret.Sets.Add(set);
            return ret;
        }

        // Decided by the originals, in which every test is on. Null when the selection cannot be read, which the plan explains.
        private static async Task<HashSet<string>?> SelectedAsync(CatalogService catalog, List<TestSet> own, IReadOnlyList<string> selection, CancellationToken token)
        {
            try
            {
                LoadedSuites originals = own.Count < 1 ? await catalog.BuiltInAsync(token).ConfigureAwait(false) : await catalog.Evaluator.LoadSuitesAsync(new EvaluationRequest { SuiteSources = TestSets.Sources(own) }, token).ConfigureAwait(false);
                return WaffleEvaluator.Select(originals, selection.Select(i => i == "all" ? "full" : i)).Templates.ToHashSet(StringComparer.Ordinal);
            }
            catch (WaffleException)
            {
                return null;
            }
        }
    }
}
