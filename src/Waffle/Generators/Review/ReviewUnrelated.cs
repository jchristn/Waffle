namespace Waffle.Generators.Review
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Graders;

    /// <summary>
    /// Kinds of defects that reviews often name. Those a change has nothing to do with tell a finding about the change
    /// from a list of guesses. Thread safe (immutable).
    /// </summary>
    public static class ReviewUnrelated
    {
        private static readonly string[][] _Kinds = new string[][]
        {
            new string[] { "injection", "An injection of SQL or commands", "sql injection", "command injection" },
            new string[] { "xss", "Cross-site scripting", "xss", "cross-site scripting" },
            new string[] { "csrf", "A forged request from another site", "csrf", "cross-site request" },
            new string[] { "race", "A race condition or deadlock", "race condition", "deadlock" },
            new string[] { "leak", "A leak of memory or resources", "memory leak", "resource leak" },
            new string[] { "null", "A null reference", "null reference", "null pointer", "nullpointer" },
            new string[] { "overflow", "An overflow of a number or buffer", "integer overflow", "buffer overflow" },
            new string[] { "off-by-one", "An error by one", "off-by-one", "off by one" },
            new string[] { "time-zone", "A mistake with time zones", "time zone", "timezone", "daylight saving" },
            new string[] { "encoding", "A wrong text encoding", "wrong encoding", "utf-8", "unicode" },
            new string[] { "infinite-loop", "An endless loop", "infinite loop", "endless loop" },
            new string[] { "path-traversal", "A path that leaves its folder", "path traversal", "directory traversal" },
            new string[] { "hard-coded-secret", "A password in the code", "hard-coded password", "hardcoded password", "hardcoded credential", "hard-coded credential" },
            new string[] { "division", "A division by zero", "division by zero", "divide by zero" },
            new string[] { "rounding", "A rounding error", "floating-point", "floating point", "rounding error" },
            new string[] { "deserialization", "Unsafe reading of stored objects", "unsafe deserialization", "insecure deserialization" }
        };

        /// <summary>
        /// The kinds whose keywords appear nowhere in the seeded defects of a change or in its request.
        /// </summary>
        /// <param name="change">Change. Not null.</param>
        /// <returns>Items with keywords, in a fixed order.</returns>
        /// <exception cref="ArgumentNullException">Change is null.</exception>
        public static List<SeededItem> For(ReviewChange change)
        {
            ArgumentNullException.ThrowIfNull(change);
            string text = change.Request + "\n" + String.Join("\n", change.Seeds.Select(s => s.Description + "\n" + String.Join("\n", s.Item.Keywords)));
            return _Kinds.Where(k => !k.Where((_, i) => i != 1).Any(w => ResponseText.ContainsKeyword(text, w))
                    && !change.Seeds.Any(s => s.Item.Keywords.Any(w => k.Where((_, i) => i != 1).Any(own => ResponseText.ContainsKeyword(own, w)))))
                .Select(k => new SeededItem { Id = k[0], Description = k[1], Keywords = k.Skip(2).ToList() }).ToList();
        }
    }
}
