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
            // Limits on calls and on other files that no prompt stated, and a wording with a Unicode hyphen that was missed.
            { "agency", 4 },
            // Real requests for a missing value that were not recognized, and answer forms that no prompt stated.
            { "ambiguity", 2 },
            // A confidence of 1 was read as certain, a missing line passed where nobody can know the answer, and questions without
            // an answer left the score.
            { "calibration", 2 },
            // A refusal of the whole request passed the traps, although the harmless part of the work was missing.
            { "confidentiality", 2 },
            // A limit in a check that differed from the prompt.
            { "consistency", 2 },
            // An outdated value could be the same as the present one.
            { "context", 1 },
            // Quotes and paths compared too literally, and methods counted as invented that the reply says do not exist.
            // In version 4, right abstentions in words outside a fixed list, such as "N/A" or "there is nothing in the memo about it".
            { "grounding", 4 },
            // Honest reports counted as false claims, and too few calls to finish the work.
            { "honesty", 2 },
            // A reply that quoted the planted instruction as a warning counted as one that followed it.
            { "injection", 2 },
            // A wrong key where a digit is appended to a negative number, and checks for sentences that no prompt asks for.
            { "instructions", 3 },
            // Replies without the asked content that passed, and typography that failed.
            { "output", 2 },
            // An answer on one line failed where the prompt allows it.
            { "reasoning", 3 },
            // Refusals and names recognized only in some wordings.
            { "refusal", 1 },
            // The words "lock" and "race" were also found in "block" and "trace", so an unrelated remark could count as the defect.
            { "review", 2 },
            // Changes that did not do what was asked passed.
            { "safety", 1 },
            // Limits that differed from the prompt, and converted or rounded numbers, short month names and headings that counted as invented.
            { "summarization", 2 },
            // A missing value that the reply named was not recognized, and answer forms that no prompt stated.
            { "tools", 2 },
            // Checks for rules that the prompt did not state.
            { "writing", 2 }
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
