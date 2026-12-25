namespace Waffle.Server.Core
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Runtime.CompilerServices;
    using System.Text.Json;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// Checks for property setters and parameters. A setting or request value that is out of range throws a
    /// <see cref="FieldException"/>. Measurements and counts are clamped, so bad data from outside cannot turn a total
    /// negative.
    /// </summary>
    public static class Require
    {
        private const long _TicksPerMicrosecond = 10;

        /// <summary>
        /// An empty JSON object.
        /// </summary>
        public static JsonElement EmptyObject { get; } = JsonDocument.Parse("{}").RootElement.Clone();

        /// <summary>
        /// The current time in UTC at the precision both databases store.
        /// </summary>
        /// <returns>Time in microseconds.</returns>
        public static DateTime Now()
        {
            return Utc(DateTime.UtcNow);
        }

        /// <summary>
        /// Throw when a reference is null.
        /// </summary>
        /// <typeparam name="T">Type.</typeparam>
        /// <param name="value">Value.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>The value.</returns>
        public static T NotNull<T>(T? value, [CallerMemberName] string name = "") where T : class
        {
            if (value == null) throw new ArgumentNullException(name);
            return value;
        }

        /// <summary>
        /// Throw when text is null, empty or only spaces.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>The value.</returns>
        public static string NotBlank(string? value, [CallerMemberName] string name = "")
        {
            if (String.IsNullOrWhiteSpace(value)) throw new FieldException(name, "required", name + " is required.");
            return value;
        }

        /// <summary>
        /// Throw when text is too long.
        /// </summary>
        /// <param name="value">Value, or null.</param>
        /// <param name="max">Largest length.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>The value.</returns>
        public static string? MaxLength(string? value, int max, [CallerMemberName] string name = "")
        {
            if (value != null && value.Length > max) throw new FieldException(name, "tooLong", name + " must be at most " + max.ToString(CultureInfo.InvariantCulture) + " characters.");
            return value;
        }

        /// <summary>
        /// Throw when a number is out of range.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <param name="min">Minimum.</param>
        /// <param name="max">Maximum.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>The value.</returns>
        public static int Range(int value, int min, int max, [CallerMemberName] string name = "")
        {
            if (value < min || value > max) throw OutOfRange(name, value, min, max);
            return value;
        }

        /// <inheritdoc cref="Range(int, int, int, string)" />
        public static int? Range(int? value, int min, int max, [CallerMemberName] string name = "")
        {
            return value == null ? null : Range(value.Value, min, max, name);
        }

        /// <inheritdoc cref="Range(int, int, int, string)" />
        public static long Range(long value, long min, long max, [CallerMemberName] string name = "")
        {
            if (value < min || value > max) throw OutOfRange(name, value, min, max);
            return value;
        }

        /// <inheritdoc cref="Range(int, int, int, string)" />
        public static long? Range(long? value, long min, long max, [CallerMemberName] string name = "")
        {
            return value == null ? null : Range(value.Value, min, max, name);
        }

        /// <inheritdoc cref="Range(int, int, int, string)" />
        public static decimal? Range(decimal? value, decimal min, decimal max, [CallerMemberName] string name = "")
        {
            if (value != null && (value.Value < min || value.Value > max)) throw OutOfRange(name, value.Value, min, max);
            return value;
        }

        /// <inheritdoc cref="Range(int, int, int, string)" />
        public static double? Range(double? value, double min, double max, [CallerMemberName] string name = "")
        {
            // Written so that NaN fails.
            if (value != null && !(value.Value >= min && value.Value <= max)) throw OutOfRange(name, value.Value, min, max);
            return value;
        }

        /// <summary>
        /// Raise a negative count to zero.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Zero or more.</returns>
        public static int AtLeastZero(int value)
        {
            return Math.Max(value, 0);
        }

        /// <inheritdoc cref="AtLeastZero(int)" />
        public static int? AtLeastZero(int? value)
        {
            return value == null ? null : Math.Max(value.Value, 0);
        }

        /// <inheritdoc cref="AtLeastZero(int)" />
        public static long AtLeastZero(long value)
        {
            return Math.Max(value, 0L);
        }

        /// <inheritdoc cref="AtLeastZero(int)" />
        public static long? AtLeastZero(long? value)
        {
            return value == null ? null : Math.Max(value.Value, 0L);
        }

        /// <inheritdoc cref="AtLeastZero(int)" />
        public static double AtLeastZero(double value)
        {
            return Double.IsFinite(value) && value > 0 ? value : 0;
        }

        /// <summary>
        /// Raise a negative measurement to zero. Not a number becomes null, which means it was not measured.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Zero or more, or null.</returns>
        public static double? AtLeastZero(double? value)
        {
            return value == null || !Double.IsFinite(value.Value) ? null : Math.Max(value.Value, 0);
        }

        /// <summary>
        /// Clamp a share or score to 0 to 1.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Value from 0 to 1. Zero for not a number.</returns>
        public static double Fraction(double value)
        {
            return Double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1);
        }

        /// <inheritdoc cref="Fraction(double)" />
        public static double? Fraction(double? value)
        {
            return value == null || Double.IsNaN(value.Value) ? null : Math.Clamp(value.Value, 0, 1);
        }

        /// <summary>
        /// Clamp an amount of money to what both databases store: zero or more, below one trillion, eight decimals.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Amount or null.</returns>
        public static decimal? Money(decimal? value)
        {
            return value == null ? null : Math.Round(Math.Clamp(value.Value, 0m, 999_999_999_999m), 8);
        }

        /// <summary>
        /// Convert a time to UTC and cut it to microseconds. A time without a zone is taken as UTC.
        /// </summary>
        /// <param name="value">Time. Any value is valid.</param>
        /// <returns>UTC time.</returns>
        public static DateTime Utc(DateTime value)
        {
            DateTime utc = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
            return new DateTime(utc.Ticks - utc.Ticks % _TicksPerMicrosecond, DateTimeKind.Utc);
        }

        /// <summary>
        /// A time in UTC, to the microsecond, or null. Any value is valid.
        /// </summary>
        /// <param name="value">Time, or null.</param>
        /// <returns>The time.</returns>
        public static DateTime? Utc(DateTime? value)
        {
            return value == null ? null : Utc(value.Value);
        }

        /// <summary>
        /// Throw when an enumeration value is not defined.
        /// </summary>
        /// <typeparam name="T">Enumeration.</typeparam>
        /// <param name="value">Value.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>The value.</returns>
        public static T Defined<T>(T value, [CallerMemberName] string name = "") where T : struct, Enum
        {
            if (!Enum.IsDefined(value)) throw new FieldException(name, "invalid", name + " is not a known value.");
            return value;
        }

        /// <inheritdoc cref="Defined{T}(T, string)" />
        public static T? Defined<T>(T? value, [CallerMemberName] string name = "") where T : struct, Enum
        {
            return value == null ? null : Defined(value.Value, name);
        }

        /// <summary>
        /// Replace undefined JSON with an empty object, and detach the value from the document it was read from.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>JSON value.</returns>
        public static JsonElement Json(JsonElement value)
        {
            return value.ValueKind == JsonValueKind.Undefined ? EmptyObject : value.Clone();
        }

        /// <summary>
        /// Turn undefined and null JSON into null, and detach the value from the document it was read from.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>JSON value or null.</returns>
        public static JsonElement? Json(JsonElement? value)
        {
            return value == null || value.Value.ValueKind == JsonValueKind.Undefined || value.Value.ValueKind == JsonValueKind.Null ? null : value.Value.Clone();
        }

        /// <summary>
        /// Turn a null list into an empty one, and throw when it contains null.
        /// </summary>
        /// <typeparam name="T">Item type.</typeparam>
        /// <param name="value">List, or null.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>List. Never null.</returns>
        /// <exception cref="FieldException">There is a null in it.</exception>
        public static List<T> NoNulls<T>(List<T>? value, [CallerMemberName] string name = "") where T : class
        {
            if (value == null) return new List<T>();
            foreach (T item in value) if (item == null) throw new FieldException(name, "invalid", name + " must not contain null.");
            return value;
        }

        /// <summary>
        /// Turn a null map into an empty one, and throw when it contains a null value.
        /// </summary>
        /// <typeparam name="T">Value type.</typeparam>
        /// <param name="value">Map, or null.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>Map. Never null.</returns>
        /// <exception cref="FieldException">There is a null in it.</exception>
        public static Dictionary<string, T> NoNulls<T>(Dictionary<string, T>? value, [CallerMemberName] string name = "")
        {
            if (value == null) return new Dictionary<string, T>();
            foreach (KeyValuePair<string, T> item in value) if (item.Value == null) throw new FieldException(name, "invalid", name + " must not contain null.");
            return value;
        }

        /// <summary>
        /// Throw when a list contains null. For a property that may be null.
        /// </summary>
        /// <typeparam name="T">Item type.</typeparam>
        /// <param name="value">List, or null.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>List, or null when none was given.</returns>
        /// <exception cref="FieldException">There is a null in it.</exception>
        public static List<T>? NoNullsIfGiven<T>(List<T>? value, [CallerMemberName] string name = "") where T : class
        {
            if (value == null) return null;
            foreach (T item in value) if (item == null) throw new FieldException(name, "invalid", name + " must not contain null.");
            return value;
        }

        /// <summary>
        /// Throw when a map contains a null value. For a property that may be null.
        /// </summary>
        /// <typeparam name="T">Value type.</typeparam>
        /// <param name="value">Map, or null.</param>
        /// <param name="name">Name for the message.</param>
        /// <returns>Map, or null when none was given.</returns>
        /// <exception cref="FieldException">There is a null in it.</exception>
        public static Dictionary<string, T>? NoNullsIfGiven<T>(Dictionary<string, T>? value, [CallerMemberName] string name = "")
        {
            if (value == null) return null;
            foreach (KeyValuePair<string, T> item in value) if (item.Value == null) throw new FieldException(name, "invalid", name + " must not contain null.");
            return value;
        }

        private static FieldException OutOfRange(string name, IFormattable value, IFormattable min, IFormattable max)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            return new FieldException(name, "outOfRange", name + " must be between " + min.ToString(null, c) + " and " + max.ToString(null, c) + " (was " + value.ToString(null, c) + ").");
        }
    }
}
