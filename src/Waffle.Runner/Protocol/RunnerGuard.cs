namespace Waffle.Runner.Protocol
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Net;
    using System.Runtime.CompilerServices;

    /// <summary>
    /// Checks for property setters and parameters. Values that a person or the other end chose and that are out of range
    /// throw an ArgumentException. Measurements, counts and explanations are clamped or cut.
    /// </summary>
    internal static class RunnerGuard
    {
        internal static T NotNull<T>(T? value, [CallerMemberName] string name = "") where T : class
        {
            return value ?? throw new ArgumentNullException(name);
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

        internal static int? Range(int? value, int min, int max, [CallerMemberName] string name = "")
        {
            return value == null ? null : Range(value.Value, min, max, name);
        }

        internal static long Range(long value, long min, long max, [CallerMemberName] string name = "")
        {
            if (value < min || value > max) throw OutOfRange(name, value, min, max);
            return value;
        }

        internal static long? Range(long? value, long min, long max, [CallerMemberName] string name = "")
        {
            return value == null ? null : Range(value.Value, min, max, name);
        }

        internal static double? Range(double? value, double min, double max, [CallerMemberName] string name = "")
        {
            // Written so that NaN fails.
            if (value != null && !(value.Value >= min && value.Value <= max)) throw OutOfRange(name, value.Value, min, max);
            return value;
        }

        internal static decimal? Range(decimal? value, decimal min, decimal max, [CallerMemberName] string name = "")
        {
            if (value != null && (value.Value < min || value.Value > max)) throw OutOfRange(name, value.Value, min, max);
            return value;
        }

        internal static TimeSpan Range(TimeSpan value, TimeSpan min, TimeSpan max, [CallerMemberName] string name = "")
        {
            if (value < min || value > max) throw OutOfRange(name, value, min, max);
            return value;
        }

        internal static int Count(int value)
        {
            return Math.Max(value, 0);
        }

        internal static long Count(long value)
        {
            return Math.Max(value, 0L);
        }

        internal static double? Measured(double? value)
        {
            return value == null || !Double.IsFinite(value.Value) ? null : Math.Max(value.Value, 0);
        }

        internal static string Id(string? value, [CallerMemberName] string name = "")
        {
            if (value == null) throw new ArgumentNullException(name);
            if (value.Length < 1 || value.Length > 64 || !value.All(c => Char.IsAsciiLetterOrDigit(c) || c == '_' || c == '-'))
                throw new ArgumentException(name + " must have 1 to 64 letters, digits, _ or -.", name);
            return value;
        }

        internal static string? OptionalId(string? value, [CallerMemberName] string name = "")
        {
            return value == null ? null : Id(value, name);
        }

        internal static string Text(string? value, int max, [CallerMemberName] string name = "")
        {
            if (value == null) throw new ArgumentNullException(name);
            if (value.Trim().Length < 1) throw new ArgumentException(name + " must not be empty.", name);
            if (value.Length > max) throw new ArgumentException(name + " must have at most " + max.ToString(CultureInfo.InvariantCulture) + " characters (had " + value.Length.ToString(CultureInfo.InvariantCulture) + ").", name);
            return value;
        }

        internal static string? OptionalText(string? value, int max, [CallerMemberName] string name = "")
        {
            return value == null ? null : Text(value, max, name);
        }

        internal static string Name(string? value, int max, [CallerMemberName] string name = "")
        {
            string ret = Text(value, max, name);
            if (ret.Any(Char.IsControl)) throw new ArgumentException(name + " must not contain control characters.", name);
            return ret;
        }

        internal static string? OptionalName(string? value, int max, [CallerMemberName] string name = "")
        {
            return value == null ? null : Name(value, max, name);
        }

        // For text that can become an argument or a setting of another program.
        internal static string? OptionalWord(string? value, int max, [CallerMemberName] string name = "")
        {
            if (value == null) return null;
            Text(value, max, name);
            if (value[0] == '-' || !value.All(c => Char.IsAsciiLetterOrDigit(c) || c == '_' || c == '.' || c == '-')) throw new ArgumentException(name + " must have only letters, digits, _, . or -, and no dash first.", name);
            return value;
        }

        internal static string? Clip(string? value, int max)
        {
            if (value == null || value.Length <= max) return value;
            // Do not cut a surrogate pair in half: the rest would not be valid UTF-8.
            int length = Char.IsHighSurrogate(value[max - 4]) ? max - 4 : max - 3;
            return value.Substring(0, length) + "...";
        }

        internal static List<string> Names(List<string>? value, int maxCount, int maxLength, [CallerMemberName] string name = "")
        {
            List<string> ret = Items(value, maxCount, name);
            foreach (string item in ret) Name(item, maxLength, name);
            return ret;
        }

        internal static List<T> Items<T>(List<T>? value, int maxCount, [CallerMemberName] string name = "") where T : class
        {
            if (value == null) throw new ArgumentNullException(name);
            if (value.Count > maxCount) throw new ArgumentException(name + " must have at most " + maxCount.ToString(CultureInfo.InvariantCulture) + " items (had " + value.Count.ToString(CultureInfo.InvariantCulture) + ").", name);
            foreach (T item in value) if (item == null) throw new ArgumentException(name + " must not contain null.", name);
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

        internal static string OneOf(string? value, params string[] allowed)
        {
            if (value == null) throw new ArgumentNullException(nameof(value));
            if (!allowed.Contains(value, StringComparer.Ordinal)) throw new ArgumentException("The value must be one of " + String.Join(", ", allowed) + ".", nameof(value));
            return value;
        }

        internal static string? OptionalOneOf(string? value, params string[] allowed)
        {
            return value == null ? null : OneOf(value, allowed);
        }

        internal static DateTime Utc(DateTime value)
        {
            return value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();
        }

        internal static DateTime? Utc(DateTime? value)
        {
            return value == null ? null : Utc(value.Value);
        }

        internal static string Sha256(string? value, [CallerMemberName] string name = "")
        {
            if (value == null) throw new ArgumentNullException(name);
            if (value.Length != 64 || !value.All(Char.IsAsciiHexDigitLower)) throw new ArgumentException(name + " must be 64 lowercase hexadecimal digits.", name);
            return value;
        }

        internal static string? SecretRef(string? value, [CallerMemberName] string name = "")
        {
            if (value == null) return null;
            if (!value.StartsWith("env:", StringComparison.Ordinal) || !IsVariable(value.Substring(4)))
                throw new ArgumentException(name + " must look like env:NAME.", name);
            return value;
        }

        internal static string Variable(string? value, [CallerMemberName] string name = "")
        {
            if (value == null) throw new ArgumentNullException(name);
            if (!IsVariable(value)) throw new ArgumentException(name + " must be an environment variable name.", name);
            return value;
        }

        internal static string HeaderName(string? value, [CallerMemberName] string name = "")
        {
            string ret = Text(value, 128, name);
            if (!ret.All(c => Char.IsAsciiLetterOrDigit(c) || "!#$%&'*+-.^_`|~".Contains(c, StringComparison.Ordinal))) throw new ArgumentException(name + " is not an HTTP header name.", name);
            return ret;
        }

        internal static string? HeaderValue(string? value, [CallerMemberName] string name = "")
        {
            if (value == null) return null;
            // The value is a secret, so the message must not repeat it.
            if (value.Length < 1 || value.Length > 8192 || value.Any(Char.IsControl)) throw new ArgumentException(name + " must have 1 to 8192 characters and no control characters.", name);
            return value;
        }

        internal static string Credential(string? value, [CallerMemberName] string name = "")
        {
            if (value == null) throw new ArgumentNullException(name);
            if (value.Length < 16 || value.Length > 4096 || value.Any(c => c <= ' ' || c > '~')) throw new ArgumentException(name + " must have 16 to 4096 printable ASCII characters and no spaces.", name);
            return value;
        }

        internal static string? TraceParent(string? value, [CallerMemberName] string name = "")
        {
            if (value == null) return null;
            bool ok = value.Length == 55 && value.StartsWith("00-", StringComparison.Ordinal) && value[35] == '-' && value[52] == '-'
                && value.Where((c, i) => i != 2 && i != 35 && i != 52).All(Char.IsAsciiHexDigitLower);
            if (!ok) throw new ArgumentException(name + " is not a W3C traceparent of version 00.", name);
            return value;
        }

        internal static void Required(string? value, string name)
        {
            if (String.IsNullOrEmpty(value)) throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, name + " is required.");
        }

        internal static void Required(DateTime value, string name)
        {
            if (value == DateTime.UnixEpoch) throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, name + " is required.");
        }

        private static bool IsVariable(string value)
        {
            return value.Length > 0 && value.Length <= 256 && !Char.IsAsciiDigit(value[0]) && value.All(c => Char.IsAsciiLetterOrDigit(c) || c == '_');
        }

        private static ArgumentOutOfRangeException OutOfRange(string name, object value, object min, object max)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            return new ArgumentOutOfRangeException(name, value, name + " must be between " + Convert.ToString(min, c) + " and " + Convert.ToString(max, c) + ".");
        }
    }
}
