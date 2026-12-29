namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text.Json;
    using Waffle.Serialization;

    /// <summary>
    /// The size limits of a test with own cases or changes. Thread safe (stateless).
    /// </summary>
    public static class TemplateSize
    {
        /// <summary>
        /// Most characters of all texts of a test together. Names do not count.
        /// </summary>
        public const int MaxCharacters = 4000000;

        /// <summary>
        /// Most characters of one text.
        /// </summary>
        public const int MaxTextCharacters = 1000000;

        /// <summary>
        /// Count the characters of all texts of a test.
        /// </summary>
        /// <param name="template">Test. Not null.</param>
        /// <returns>Characters. Names of fields and entries do not count.</returns>
        /// <exception cref="ArgumentNullException">Template is null.</exception>
        public static long Characters(CaseTemplate template)
        {
            ArgumentNullException.ThrowIfNull(template);
            long longest = 0;
            return Count(JsonSerializer.SerializeToElement(template, WaffleJsonContext.Default.CaseTemplate), ref longest);
        }

        /// <summary>
        /// Compare a test with the limits.
        /// </summary>
        /// <param name="template">Test. Not null.</param>
        /// <returns>What is too large, one sentence each without the name of the test. Empty when nothing is.</returns>
        /// <exception cref="ArgumentNullException">Template is null.</exception>
        public static List<string> Check(CaseTemplate template)
        {
            ArgumentNullException.ThrowIfNull(template);
            long longest = 0;
            long all = Count(JsonSerializer.SerializeToElement(template, WaffleJsonContext.Default.CaseTemplate), ref longest);
            List<string> ret = new List<string>();
            if (longest > MaxTextCharacters) ret.Add("a text has " + N(longest) + " characters; the limit is " + N(MaxTextCharacters) + ".");
            if (all > MaxCharacters) ret.Add("its texts have " + N(all) + " characters together; the limit is " + N(MaxCharacters) + ".");
            return ret;
        }

        private static string N(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static long Count(JsonElement element, ref long longest)
        {
            long ret = 0;
            switch (element.ValueKind)
            {
                case JsonValueKind.String:
                    ret = element.GetString()!.Length;
                    longest = Math.Max(longest, ret);
                    break;
                case JsonValueKind.Array:
                    foreach (JsonElement item in element.EnumerateArray()) ret += Count(item, ref longest);
                    break;
                case JsonValueKind.Object:
                    foreach (JsonProperty p in element.EnumerateObject()) ret += Count(p.Value, ref longest);
                    break;
            }
            return ret;
        }
    }
}
