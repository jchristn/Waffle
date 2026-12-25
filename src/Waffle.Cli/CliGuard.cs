namespace Waffle.Cli
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Runtime.CompilerServices;

    /// <summary>
    /// Checks for property setters and parameters of the tool. Settings that are out of range throw. Counts, sizes and scores
    /// that come from a report, the terminal or a text are clamped, so that bad data cannot break a screen. Thread safe
    /// (stateless).
    /// </summary>
    internal static class CliGuard
    {
        internal static T NotNull<T>(T? value, [CallerMemberName] string name = "") where T : class
        {
            return value ?? throw new ArgumentNullException(name);
        }

        internal static List<T> NoNulls<T>(List<T>? value, [CallerMemberName] string name = "") where T : class
        {
            if (value == null) throw new ArgumentNullException(name);
            foreach (T item in value) if (item == null) throw new ArgumentException(name + " must not contain null.", name);
            return value;
        }

        internal static T Defined<T>(T value, [CallerMemberName] string name = "") where T : struct, Enum
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(name, value, name + " is not a known value.");
            return value;
        }

        internal static int Range(int value, int min, int max, [CallerMemberName] string name = "")
        {
            if (value < min || value > max) throw OutOfRange(name, value, min, max);
            return value;
        }

        internal static decimal? Range(decimal? value, decimal min, decimal max, [CallerMemberName] string name = "")
        {
            if (value != null && (value.Value < min || value.Value > max)) throw OutOfRange(name, value.Value, min, max);
            return value;
        }

        internal static double Range(double value, double min, double max, [CallerMemberName] string name = "")
        {
            // Not a number fails both comparisons, so it is refused too.
            if (!(value >= min && value <= max)) throw OutOfRange(name, value, min, max);
            return value;
        }

        internal static TimeSpan Range(TimeSpan value, TimeSpan min, TimeSpan max, [CallerMemberName] string name = "")
        {
            if (value < min || value > max) throw OutOfRange(name, value, min, max);
            return value;
        }

        internal static double? Finite(double? value, [CallerMemberName] string name = "")
        {
            if (value != null && !Double.IsFinite(value.Value)) throw new ArgumentOutOfRangeException(name, value, name + " must be a finite number.");
            return value;
        }

        internal static int AtLeast(int value, int min)
        {
            return Math.Max(value, min);
        }

        internal static long AtLeast(long value, long min)
        {
            return Math.Max(value, min);
        }

        internal static TimeSpan AtLeastZero(TimeSpan value)
        {
            return value < TimeSpan.Zero ? TimeSpan.Zero : value;
        }

        internal static double? Fraction(double? value)
        {
            return value == null || Double.IsNaN(value.Value) ? null : Math.Clamp(value.Value, 0, 1);
        }

        private static ArgumentOutOfRangeException OutOfRange(string name, object value, object min, object max)
        {
            return new ArgumentOutOfRangeException(name, value, String.Format(CultureInfo.InvariantCulture, "{0} must be from {1} to {2}.", name, min, max));
        }
    }
}
