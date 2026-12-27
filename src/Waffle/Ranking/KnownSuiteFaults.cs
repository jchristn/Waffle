namespace Waffle.Ranking
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Versions of the built-in suites with tests that are known to grade correct replies as wrong or wrong ones as correct. Their scores
    /// stay readable, but a ranking never uses them. Add a suite here when a fault in a released version is confirmed.
    /// Thread safe (immutable).
    /// </summary>
    public static class KnownSuiteFaults
    {
        private static readonly Dictionary<string, int> _LastFaulty = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            // Quotes and paths compared too literally, and methods counted as invented that the reply says do not exist.
            { "grounding", 3 },
            // A wrong key where a digit is appended to a negative number, and checks for sentences that no prompt asks for.
            { "instructions", 3 },
            // An answer on one line failed where the prompt allows it.
            { "reasoning", 3 }
        };

        /// <summary>
        /// The last faulty version of each suite, by suite id. A copy on each access.
        /// </summary>
        public static Dictionary<string, int> LastFaulty
        {
            get { return new Dictionary<string, int>(_LastFaulty, StringComparer.Ordinal); }
        }

        /// <summary>
        /// Whether a version of a suite has known faults.
        /// </summary>
        /// <param name="suite">Suite id. Not null.</param>
        /// <param name="version">Version. Any value is valid.</param>
        /// <returns>True when it has.</returns>
        public static bool Has(string suite, int version)
        {
            ArgumentNullException.ThrowIfNull(suite);
            return _LastFaulty.TryGetValue(suite, out int last) && version <= last;
        }
    }
}
