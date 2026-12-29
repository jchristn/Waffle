namespace Waffle.Suites
{
    using System;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// Keys of cases: the part of a case id after the template id and its slash. A generated case has a key that ends with its
    /// variant, for example <c>v3</c> or <c>20/v3</c>. An own case has <c>c-</c> and its id, or the key of the generated case whose
    /// place it takes. Thread safe (stateless).
    /// </summary>
    public static class CaseKeys
    {
        /// <summary>
        /// Start of the key of an own case.
        /// </summary>
        public const string OwnPrefix = "c-";

        /// <summary>
        /// Most characters of the id of an own case.
        /// </summary>
        public const int MaxIdLength = 64;

        /// <summary>
        /// Most characters of a key.
        /// </summary>
        public const int MaxKeyLength = 200;

        private const int _VariantDigits = 9;

        /// <summary>
        /// Key of a case.
        /// </summary>
        /// <param name="templateId">Template id. Not null.</param>
        /// <param name="caseId">Case id. Not null.</param>
        /// <returns>Key, or null when the case id does not belong to the template.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static string? Of(string templateId, string caseId)
        {
            ArgumentNullException.ThrowIfNull(templateId);
            ArgumentNullException.ThrowIfNull(caseId);
            return caseId.Length > templateId.Length + 1 && caseId.StartsWith(templateId + "/", StringComparison.Ordinal) ? caseId.Substring(templateId.Length + 1) : null;
        }

        /// <summary>
        /// Case id of a key.
        /// </summary>
        /// <param name="templateId">Template id. Not null.</param>
        /// <param name="key">Key. Not null.</param>
        /// <returns>Case id.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static string CaseId(string templateId, string key)
        {
            ArgumentNullException.ThrowIfNull(templateId);
            ArgumentNullException.ThrowIfNull(key);
            return templateId + "/" + key;
        }

        /// <summary>
        /// Key of an own case.
        /// </summary>
        /// <param name="own">Own case. Not null.</param>
        /// <returns>The key it replaces, or <c>c-</c> and its id.</returns>
        /// <exception cref="ArgumentNullException">Own is null.</exception>
        public static string Of(TemplateCase own)
        {
            ArgumentNullException.ThrowIfNull(own);
            return own.Replaces ?? OwnPrefix + own.Id;
        }

        /// <summary>
        /// Whether a key is that of an own case that takes no place of a generated one.
        /// </summary>
        /// <param name="key">Key, or null.</param>
        /// <returns>True when it is.</returns>
        public static bool IsOwn(string? key)
        {
            return key != null && key.StartsWith(OwnPrefix, StringComparison.Ordinal) && IsId(key.Substring(OwnPrefix.Length));
        }

        /// <summary>
        /// Variant of the key of a generated case.
        /// </summary>
        /// <param name="key">Key, or null.</param>
        /// <returns>Variant, or null when the key is not that of a generated case.</returns>
        public static int? Variant(string? key)
        {
            if (String.IsNullOrEmpty(key) || key.Length > MaxKeyLength || key.Any(Char.IsControl)) return null;
            string last = key.Substring(key.LastIndexOf('/') + 1);
            if (last.Length < 2 || last.Length > _VariantDigits + 1 || last[0] != 'v' || !last.Skip(1).All(Char.IsAsciiDigit)) return null;
            if (last.Length > 2 && last[1] == '0') return null;
            return Int32.Parse(last.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Whether a text can be the id of an own case: 1 to <see cref="MaxIdLength"/> ASCII letters, digits, <c>_</c> and
        /// <c>-</c>, the first one a letter or digit.
        /// </summary>
        /// <param name="id">Text, or null.</param>
        /// <returns>True when it can.</returns>
        public static bool IsId(string? id)
        {
            return !String.IsNullOrEmpty(id) && id.Length <= MaxIdLength && Char.IsAsciiLetterOrDigit(id[0]) && id.All(c => Char.IsAsciiLetterOrDigit(c) || c == '_' || c == '-');
        }
    }
}
