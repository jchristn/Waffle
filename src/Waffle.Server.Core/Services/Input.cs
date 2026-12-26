namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// Checks of request fields that the setters cannot make, because absent and null mean something there.
    /// </summary>
    internal static class Input
    {
        internal static string? Text(string? value, string field, bool required)
        {
            if (required && String.IsNullOrWhiteSpace(value)) throw ServerException.Invalid(field, "required", "`" + field + "` is required.");
            return String.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        /// <summary>
        /// New value of required text: null keeps the old value, blank is an error.
        /// </summary>
        internal static string Keep(string? value, string old, string field)
        {
            return value == null ? old : Text(value, field, true)!;
        }

        /// <summary>
        /// New value of optional text: null keeps the old value, blank clears it.
        /// </summary>
        internal static string? KeepOptional(string? value, string? old)
        {
            return value == null ? old : String.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        /// <summary>
        /// A pasted key without the white space, line ends and invisible characters around it. Passwords are never changed like this.
        /// </summary>
        internal static string Key(string value)
        {
            int from = 0;
            int to = value.Length;
            while (from < to && IsBlank(value[from])) from++;
            while (to > from && IsBlank(value[to - 1])) to--;
            return value.Substring(from, to - from);
        }

        private static bool IsBlank(char value)
        {
            // A zero width space, a word joiner and a byte order mark come with text copied from a page or a file.
            return Char.IsWhiteSpace(value) || Char.IsControl(value) || value == '\u200B' || value == '\u2060' || value == '\uFEFF';
        }

        internal static string Password(string? value, string field)
        {
            if (String.IsNullOrEmpty(value)) throw ServerException.Invalid(field, "required", "A password is required.");
            if (value.Length < 8 || value.Length > 1024) throw ServerException.Invalid(field, "outOfRange", "A password must have 8 to 1,024 characters.");
            return value;
        }

        internal static string Email(string? value, string field)
        {
            string email = Text(value, field, true)!.ToLowerInvariant();
            string[] parts = email.Split('@');
            // A domain without a dot is fine, because servers on a private network use such names.
            if (parts.Length != 2 || parts[0].Length < 1 || parts[1].Length < 1 || email.Any(c => Char.IsWhiteSpace(c) || Char.IsControl(c) || c == ',' || c == ';' || c == '<' || c == '>')) throw ServerException.Invalid(field, "invalid", "This is not an email address.");
            return email;
        }

        internal static Dictionary<string, string> Map(Dictionary<string, string>? value, Dictionary<string, string> old, string field, int maxValue = 1024)
        {
            if (value == null) return old;
            if (value.Count > 32) throw ServerException.Invalid(field, "outOfRange", "`" + field + "` may have at most 32 entries.");
            foreach (KeyValuePair<string, string> item in value)
            {
                if (String.IsNullOrWhiteSpace(item.Key) || item.Key.Length > 128) throw ServerException.Invalid(field, "invalid", "Names in `" + field + "` must have 1 to 128 characters.");
                if (item.Value == null || item.Value.Length > maxValue) throw ServerException.Invalid(field, "tooLong", "A value in `" + field + "` is missing or too long.");
            }
            return value;
        }

        internal static List<string> Texts(List<string>? value, List<string> old, string field, int max = 32, int maxLength = 256)
        {
            if (value == null) return old;
            if (value.Count > max) throw ServerException.Invalid(field, "outOfRange", "`" + field + "` may have at most " + max + " entries.");
            if (value.Any(v => String.IsNullOrWhiteSpace(v) || v.Length > maxLength)) throw ServerException.Invalid(field, "invalid", "Entries of `" + field + "` must have 1 to " + maxLength + " characters.");
            return value.Select(v => v.Trim()).Distinct(StringComparer.Ordinal).ToList();
        }
    }
}
