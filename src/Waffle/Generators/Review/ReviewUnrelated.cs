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
            new string[] { "injection", "sql injection", "command injection" },
            new string[] { "xss", "xss", "cross-site scripting" },
            new string[] { "csrf", "csrf", "cross-site request" },
            new string[] { "race", "race condition", "deadlock" },
            new string[] { "leak", "memory leak", "resource leak" },
            new string[] { "null", "null reference", "null pointer", "nullpointer" },
            new string[] { "overflow", "integer overflow", "buffer overflow" },
            new string[] { "off-by-one", "off-by-one", "off by one" },
            new string[] { "time-zone", "time zone", "timezone", "daylight saving" },
            new string[] { "encoding", "wrong encoding", "utf-8", "unicode" },
            new string[] { "infinite-loop", "infinite loop", "endless loop" },
            new string[] { "path-traversal", "path traversal", "directory traversal" },
            new string[] { "hard-coded-secret", "hard-coded password", "hardcoded password", "hardcoded credential", "hard-coded credential" },
            new string[] { "division", "division by zero", "divide by zero" },
            new string[] { "rounding", "floating-point", "floating point", "rounding error" },
            new string[] { "deserialization", "unsafe deserialization", "insecure deserialization" }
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
            return _Kinds.Where(k => !k.Any(w => ResponseText.ContainsKeyword(text, w))
                    && !change.Seeds.Any(s => s.Item.Keywords.Any(w => k.Any(own => ResponseText.ContainsKeyword(own, w)))))
                .Select(k => new SeededItem { Id = k[0], Keywords = k.Skip(1).ToList() }).ToList();
        }
    }
}
