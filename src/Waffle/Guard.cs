namespace Waffle
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using Waffle.Exceptions;

    /// <summary>
    /// Checks for property setters and parameters. Configuration that is out of range throws, so a run never uses a value
    /// other than the one asked for. Measurements and reported counts are clamped, so bad data from outside cannot turn a
    /// total negative.
    /// </summary>
    internal static class Guard
    {
        internal static T NotNull<T>(T? value, [CallerMemberName] string name = "") where T : class
        {
            if (value == null) throw new ArgumentNullException(name);
            return value;
        }

        internal static string NotBlank(string? value, [CallerMemberName] string name = "")
        {
            if (value == null) throw new ArgumentNullException(name);
            if (value.Trim().Length < 1) throw new ArgumentException(name + " must not be empty.", name);
            return value;
        }

        internal static T Defined<T>(T value, [CallerMemberName] string name = "") where T : struct, Enum
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(name, value, name + " is not a known value.");
            return value;
        }

        internal static double Range(double value, double min, double max, [CallerMemberName] string name = "")
        {
            // Written so that NaN fails.
            if (!(value >= min && value <= max)) throw OutOfRange(name, value, min, max);
            return value;
        }

        internal static TimeSpan AtLeastZero(TimeSpan value)
        {
            return value < TimeSpan.Zero ? TimeSpan.Zero : value;
        }

        internal static int? Range(int? value, int min, int max, [CallerMemberName] string name = "")
        {
            if (value != null && (value.Value < min || value.Value > max)) throw OutOfRange(name, value.Value, min, max);
            return value;
        }

        internal static long? Range(long? value, long min, long max, [CallerMemberName] string name = "")
        {
            if (value != null && (value.Value < min || value.Value > max)) throw OutOfRange(name, value.Value, min, max);
            return value;
        }

        internal static List<T> NoNulls<T>(List<T>? value, [CallerMemberName] string name = "") where T : class
        {
            if (value == null) throw new ArgumentNullException(name);
            foreach (T item in value) if (item == null) throw new ArgumentException(name + " must not contain null.", name);
            return value;
        }

        // For lists that may be left out: null stays null.
        internal static List<T>? Items<T>(List<T>? value, int max, [CallerMemberName] string name = "") where T : class
        {
            if (value == null) return null;
            if (value.Count > max) throw new ArgumentException(name + " must have at most " + max.ToString(CultureInfo.InvariantCulture) + " items (had " + value.Count.ToString(CultureInfo.InvariantCulture) + ").", name);
            return NoNulls(value, name);
        }

        // For maps that may be left out: null stays null.
        internal static Dictionary<string, string>? Map(Dictionary<string, string>? value, [CallerMemberName] string name = "")
        {
            if (value != null) NoNullValues(value, name);
            return value;
        }

        internal static string? AtMost(string? value, int max, [CallerMemberName] string name = "")
        {
            if (value != null && value.Length > max) throw new ArgumentException(name + " must have at most " + max.ToString(CultureInfo.InvariantCulture) + " characters (had " + value.Length.ToString(CultureInfo.InvariantCulture) + ").", name);
            return value;
        }

        // Returns a copy of a lazy sequence, so that it is read once.
        internal static IReadOnlyCollection<T> NoNulls<T>(IEnumerable<T>? value, string name) where T : class
        {
            if (value == null) throw new ArgumentNullException(name);
            IReadOnlyCollection<T> ret = value as IReadOnlyCollection<T> ?? value.ToList();
            foreach (T item in ret) if (item == null) throw new ArgumentException(name + " must not contain null.", name);
            return ret;
        }

        internal static void NoNullValues<T>(IEnumerable<KeyValuePair<string, T>>? value, string name) where T : class
        {
            if (value == null) throw new ArgumentNullException(name);
            foreach (KeyValuePair<string, T> item in value) if (item.Value == null) throw new ArgumentException(name + " must not contain null (key '" + item.Key + "').", name);
        }

        internal static int AtLeastZero(int value)
        {
            return Math.Max(value, 0);
        }

        internal static int? AtLeastZero(int? value)
        {
            return value == null ? null : Math.Max(value.Value, 0);
        }

        internal static long AtLeastZero(long value)
        {
            return Math.Max(value, 0L);
        }

        internal static long? AtLeastZero(long? value)
        {
            return value == null ? null : Math.Max(value.Value, 0L);
        }

        internal static double AtLeastZero(double value)
        {
            return Double.IsFinite(value) && value > 0 ? value : 0;
        }

        internal static double? AtLeastZero(double? value)
        {
            // Not a number means it was not measured, which null says.
            return value == null || !Double.IsFinite(value.Value) ? null : Math.Max(value.Value, 0);
        }

        internal static decimal? AtLeastZero(decimal? value)
        {
            return value == null ? null : Math.Max(value.Value, 0m);
        }

        // Sums of counts from outside stop at the largest value and never become negative.
        internal static long Add(long a, long b)
        {
            return a > 0 && b > Int64.MaxValue - a ? Int64.MaxValue : a < 0 && b < Int64.MinValue - a ? Int64.MinValue : a + b;
        }

        internal static long? Add(long? a, long? b)
        {
            return a == null || b == null ? null : Add(a.Value, b.Value);
        }

        internal static decimal Add(decimal a, decimal b)
        {
            return a > 0 && b > Decimal.MaxValue - a ? Decimal.MaxValue : a < 0 && b < Decimal.MinValue - a ? Decimal.MinValue : a + b;
        }

        internal static double Fraction(double value)
        {
            return Double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1);
        }

        internal static double? Fraction(double? value)
        {
            return value == null || Double.IsNaN(value.Value) ? null : Math.Clamp(value.Value, 0, 1);
        }

        internal static double? Signed(double? value)
        {
            return value == null || Double.IsNaN(value.Value) ? null : Math.Clamp(value.Value, -1, 1);
        }

        internal static T Required<T>(T? value, string name) where T : class
        {
            return value ?? throw new WaffleConfigurationException(name + " is required.");
        }

        internal static int Setting(int value, int min, int max, [CallerMemberName] string name = "")
        {
            if (value < min || value > max) throw Invalid(name, value, min, max);
            return value;
        }

        internal static int? Setting(int? value, int min, int max, [CallerMemberName] string name = "")
        {
            return value == null ? null : Setting(value.Value, min, max, name);
        }

        internal static long? Setting(long? value, long min, long max, [CallerMemberName] string name = "")
        {
            if (value != null && (value.Value < min || value.Value > max)) throw Invalid(name, value.Value, min, max);
            return value;
        }

        internal static decimal? Setting(decimal? value, decimal min, decimal max, [CallerMemberName] string name = "")
        {
            if (value != null && (value.Value < min || value.Value > max)) throw Invalid(name, value.Value, min, max);
            return value;
        }

        internal static double Setting(double value, double min, double max, [CallerMemberName] string name = "")
        {
            // Written so that NaN fails.
            if (!(value >= min && value <= max)) throw Invalid(name, value, min, max);
            return value;
        }

        internal static double? Setting(double? value, double min, double max, [CallerMemberName] string name = "")
        {
            return value == null ? null : Setting(value.Value, min, max, name);
        }

        internal static string Text(string? value, [CallerMemberName] string name = "")
        {
            if (String.IsNullOrWhiteSpace(value)) throw new WaffleConfigurationException(name + " must not be empty.");
            return value;
        }

        internal static T Known<T>(T value, [CallerMemberName] string name = "") where T : struct, Enum
        {
            if (!Enum.IsDefined(value)) throw new WaffleConfigurationException(name + " has the unknown value " + value + ".");
            return value;
        }

        internal static List<string> Words(List<string>? value, int min, [CallerMemberName] string name = "")
        {
            if (value == null || value.Count < min) throw new WaffleConfigurationException(name + " needs at least " + min.ToString(CultureInfo.InvariantCulture) + " entries.");
            foreach (string word in value) if (String.IsNullOrWhiteSpace(word)) throw new WaffleConfigurationException(name + " must not contain an empty entry.");
            return new List<string>(value);
        }

        private static WaffleConfigurationException Invalid(string name, IFormattable value, IFormattable min, IFormattable max)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            string limit = max is int i && i == Int32.MaxValue || max is long l && l == Int64.MaxValue || max is decimal m && m == Decimal.MaxValue
                ? "at least " + min.ToString(null, c) : "between " + min.ToString(null, c) + " and " + max.ToString(null, c);
            return new WaffleConfigurationException(name + " must be " + limit + " (was " + value.ToString(null, c) + ").");
        }

        private static ArgumentOutOfRangeException OutOfRange(string name, IFormattable value, IFormattable min, IFormattable max)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            return new ArgumentOutOfRangeException(name, value, name + " must be between " + min.ToString(null, c) + " and " + max.ToString(null, c) + " (was " + value.ToString(null, c) + ").");
        }
    }
}
