namespace Waffle.Server.Core.Catalog
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Server.Core.Models;
    using Waffle.Suites;

    /// <summary>
    /// The tests that ship with Waffle as a tenant changed them.
    /// </summary>
    internal sealed class FactoryLayer
    {
        /// <summary>
        /// Hash of all changes together, or null without any.
        /// </summary>
        internal string? Hash { get; }

        /// <summary>
        /// Changes with their text, by test id.
        /// </summary>
        internal IReadOnlyDictionary<string, StoredTestChange> Changes { get; }

        /// <summary>
        /// Why a change cannot be used any more, by test id. Usually empty.
        /// </summary>
        internal IReadOnlyDictionary<string, string> Problems { get; }

        /// <summary>
        /// The suites that ship with Waffle, with every change that can be used.
        /// </summary>
        internal LoadedSuites Loaded { get; }

        internal FactoryLayer(string? hash, IEnumerable<StoredTestChange> changes, IReadOnlyDictionary<string, string> problems, LoadedSuites loaded)
        {
            Hash = hash;
            Changes = Require.NotNull(changes, nameof(changes)).ToDictionary(c => c.TestId, StringComparer.Ordinal);
            Problems = Require.NotNull(problems, nameof(problems));
            Loaded = Require.NotNull(loaded, nameof(loaded));
        }
    }
}
