namespace Waffle
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Runtime.CompilerServices;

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

        internal static int AtLeastZero(int value)
        {
            return Math.Max(value, 0);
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

        private static ArgumentOutOfRangeException OutOfRange(string name, IFormattable value, IFormattable min, IFormattable max)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            return new ArgumentOutOfRangeException(name, value, name + " must be between " + min.ToString(null, c) + " and " + max.ToString(null, c) + " (was " + value.ToString(null, c) + ").");
        }
    }
}
