namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Runtime.CompilerServices;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// Limits of a written test and the checks that enforce them. Null is always accepted and stays null.
    /// </summary>
    public static class TestLimits
    {
        /// <summary>
        /// Most characters of a text, such as a prompt or a file.
        /// </summary>
        public const int MaxText = 1000000;

        /// <summary>
        /// Most characters of a short text, such as a path or a pattern.
        /// </summary>
        public const int MaxValue = 10000;

        /// <summary>
        /// Most characters of a name, an id or a code.
        /// </summary>
        public const int MaxName = 256;

        /// <summary>
        /// Most entries of a list or map.
        /// </summary>
        public const int MaxItems = 1000;

        /// <summary>
        /// Most written cases of a test.
        /// </summary>
        public const int MaxCases = 500;

        /// <summary>
        /// Most characters of all changes of a tenant to the tests that ship with Waffle.
        /// </summary>
        public const long MaxChanges = 64L * 1024 * 1024;

        /// <summary>
        /// Most tests or cases of a bulk action.
        /// </summary>
        public const int MaxBulk = 200;

        /// <summary>
        /// Largest number, positive or negative.
        /// </summary>
        public const double MaxNumber = 1e15;

        /// <summary>
        /// Check a text.
        /// </summary>
        /// <param name="value">Value, or null.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>The value.</returns>
        /// <exception cref="FieldException">It is too long.</exception>
        public static string? Text(string? value, [CallerMemberName] string name = "")
        {
            Require.NotNull(name, nameof(name));
            return Require.MaxLength(value, MaxText, name);
        }

        /// <summary>
        /// Check a short text.
        /// </summary>
        /// <param name="value">Value, or null.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>The value.</returns>
        /// <exception cref="FieldException">It is too long.</exception>
        public static string? Value(string? value, [CallerMemberName] string name = "")
        {
            Require.NotNull(name, nameof(name));
            return Require.MaxLength(value, MaxValue, name);
        }

        /// <summary>
        /// Check a name, an id or a code.
        /// </summary>
        /// <param name="value">Value, or null.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>The value.</returns>
        /// <exception cref="FieldException">It is too long.</exception>
        public static string? Name(string? value, [CallerMemberName] string name = "")
        {
            Require.NotNull(name, nameof(name));
            return Require.MaxLength(value, MaxName, name);
        }

        /// <summary>
        /// Check a list of texts.
        /// </summary>
        /// <param name="value">List, or null.</param>
        /// <param name="maxLength">Most characters of an entry, 1 or more.</param>
        /// <param name="maxItems">Most entries, 1 or more.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>The list.</returns>
        /// <exception cref="FieldException">It has too many entries, or one is null or too long.</exception>
        public static List<string>? Texts(List<string>? value, int maxLength, int maxItems = MaxItems, [CallerMemberName] string name = "")
        {
            Require.NotNull(name, nameof(name));
            Require.Range(maxLength, 1, Int32.MaxValue, nameof(maxLength));
            Require.Range(maxItems, 1, Int32.MaxValue, nameof(maxItems));
            if (Require.NoNullsIfGiven(value, name) == null) return null;
            Count(value!.Count, maxItems, name);
            foreach (string item in value) Entry(item, maxLength, name);
            return value;
        }

        /// <summary>
        /// Check a list of records.
        /// </summary>
        /// <typeparam name="T">Record.</typeparam>
        /// <param name="value">List, or null.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>The list.</returns>
        /// <exception cref="FieldException">It has more than 1,000 entries, or one is null.</exception>
        public static List<T>? Items<T>(List<T>? value, [CallerMemberName] string name = "") where T : class
        {
            Require.NotNull(name, nameof(name));
            if (Require.NoNullsIfGiven(value, name) != null) Count(value!.Count, MaxItems, name);
            return value;
        }

        /// <summary>
        /// Check a map of texts. Names may have as many characters as a short text, because some are paths.
        /// </summary>
        /// <param name="value">Map, or null.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>The map.</returns>
        /// <exception cref="FieldException">It has more than 1,000 entries, or one is null or too long.</exception>
        public static Dictionary<string, string>? Map(Dictionary<string, string>? value, [CallerMemberName] string name = "")
        {
            Require.NotNull(name, nameof(name));
            if (Require.NoNullsIfGiven(value, name) == null) return null;
            Count(value!.Count, MaxItems, name);
            foreach (KeyValuePair<string, string> item in value)
            {
                Entry(item.Key, MaxValue, name);
                Entry(item.Value, MaxText, name);
            }
            return value;
        }

        /// <summary>
        /// Check a map of records.
        /// </summary>
        /// <typeparam name="T">Record.</typeparam>
        /// <param name="value">Map, or null.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>The map.</returns>
        /// <exception cref="FieldException">It has more than 1,000 entries, one is null, or a name is too long.</exception>
        public static Dictionary<string, T>? ItemMap<T>(Dictionary<string, T>? value, [CallerMemberName] string name = "") where T : class
        {
            Require.NotNull(name, nameof(name));
            if (Require.NoNullsIfGiven(value, name) == null) return null;
            Count(value!.Count, MaxItems, name);
            foreach (string key in value.Keys) Entry(key, MaxName, name);
            return value;
        }

        /// <summary>
        /// Check a number.
        /// </summary>
        /// <param name="value">Value, or null.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>The value.</returns>
        /// <exception cref="FieldException">It is not finite, or beyond the largest number.</exception>
        public static double? Number(double? value, [CallerMemberName] string name = "")
        {
            Require.NotNull(name, nameof(name));
            return Require.Range(value, -MaxNumber, MaxNumber, name);
        }

        /// <summary>
        /// Check a number that must not be negative.
        /// </summary>
        /// <param name="value">Value, or null.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>The value.</returns>
        /// <exception cref="FieldException">It is negative, not finite, or beyond the largest number.</exception>
        public static double? Positive(double? value, [CallerMemberName] string name = "")
        {
            Require.NotNull(name, nameof(name));
            return Require.Range(value, 0, MaxNumber, name);
        }

        /// <summary>
        /// Check the length of a list that has a limit of its own.
        /// </summary>
        /// <typeparam name="T">Type of the entries.</typeparam>
        /// <param name="value">Value. Null passes.</param>
        /// <param name="maxItems">Most entries, 1 or more.</param>
        /// <param name="name">Property name.</param>
        /// <returns>The value.</returns>
        /// <exception cref="FieldException">It has too many entries or one is null.</exception>
        public static List<T>? Items<T>(List<T>? value, int maxItems, [CallerMemberName] string name = "") where T : class
        {
            Require.NotNull(name, nameof(name));
            Require.Range(maxItems, 1, Int32.MaxValue, nameof(maxItems));
            if (Require.NoNullsIfGiven(value, name) != null) Count(value!.Count, maxItems, name);
            return value;
        }

        /// <summary>
        /// Check the written cases of a test.
        /// </summary>
        /// <typeparam name="T">Type of the entries.</typeparam>
        /// <param name="value">Value. Null passes.</param>
        /// <param name="name">Property name.</param>
        /// <returns>The value.</returns>
        /// <exception cref="FieldException">There are more than <see cref="MaxCases"/> or one is null.</exception>
        public static List<T>? Cases<T>(List<T>? value, [CallerMemberName] string name = "") where T : class
        {
            Require.NotNull(name, nameof(name));
            return Items(value, MaxCases, name);
        }

        /// <summary>
        /// Check the numbers of an option: at most 100, 0 to 1,000,000 each.
        /// </summary>
        /// <param name="value">Value. Null gives an empty list.</param>
        /// <param name="name">Property name.</param>
        /// <returns>The value.</returns>
        /// <exception cref="FieldException">There are too many, or one is out of range.</exception>
        public static List<int> Numbers(List<int>? value, [CallerMemberName] string name = "")
        {
            Require.NotNull(name, nameof(name));
            if (value == null) return new List<int>();
            Count(value.Count, 100, name);
            foreach (int number in value) Require.Range(number, 0, 1000000, name);
            return value;
        }

        private static void Count(int count, int max, string name)
        {
            if (count > max) throw new FieldException(name, "tooLong", name + " may have at most " + max.ToString(CultureInfo.InvariantCulture) + " entries.");
        }

        private static void Entry(string value, int max, string name)
        {
            if (value.Length > max) throw new FieldException(name, "tooLong", "An entry of " + name + " may have at most " + max.ToString(CultureInfo.InvariantCulture) + " characters.");
        }
    }
}
