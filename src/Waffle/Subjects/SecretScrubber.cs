namespace Waffle.Subjects
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Replaces secret values with *** in text before it reaches an exception message. Thread safe (stateless).
    /// </summary>
    public static class SecretScrubber
    {
        /// <summary>
        /// Replace every secret value (at least four characters long) with ***.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="secrets">Secret values; nulls and short values are ignored.</param>
        /// <returns>Scrubbed text, never null.</returns>
        public static string Scrub(string? text, IEnumerable<string?>? secrets)
        {
            if (String.IsNullOrEmpty(text)) return "";
            if (secrets == null) return text;
            string ret = text;
            foreach (string? s in secrets)
            {
                if (String.IsNullOrEmpty(s) || s.Length < 4) continue;
                ret = ret.Replace(s, "***", StringComparison.Ordinal);
            }
            return ret;
        }
    }
}
