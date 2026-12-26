namespace Waffle.Server.Core.Security
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Tells which extra headers of a subject carry a credential, by their name and by their value.
    /// </summary>
    public static class HeaderSecrecy
    {
        private static readonly Regex _Name = new Regex("(^|[-_])(key|apikey|auth|session|sessionid|jwt|signature|sig|pat|pass|passphrase|bearer)($|[-_])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex _Known = new Regex(@"^(bearer|basic|token)\s+\S{8,}|^(sk|pk|rk)[-_]\S{8,}|^(gh[opsur]_|github_pat_|glpat-|xox[a-z]-|hf_|AKIA|ASIA|AIza|ya29\.|wfs_|wfe_|wfr_|secret_)\S{8,}|^eyJ[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex _Random = new Regex(@"^[A-Za-z0-9_\-+/=.]{32,}$", RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex _Id = new Regex(@"^(org|proj|project|team|account|acct)[-_]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>
        /// Whether a header with this name carries a credential, such as <c>Authorization</c>, <c>x-api-key</c>, <c>Cookie</c> or <c>X-Team-Key</c>.
        /// </summary>
        /// <param name="name">Header name.</param>
        /// <returns>True for a credential.</returns>
        public static bool IsCredential(string name)
        {
            Require.NotNull(name, nameof(name));
            return Redactor.IsSecret(name) || _Name.IsMatch(name);
        }

        /// <summary>
        /// Whether a value looks like a key: it starts like the keys of a known service, or it is a long random text. Ids such as a UUID or
        /// <c>org-...</c> are not keys.
        /// </summary>
        /// <param name="value">Header value.</param>
        /// <returns>True for a value that looks like a key.</returns>
        public static bool LooksLikeKey(string value)
        {
            string text = Require.NotNull(value, nameof(value)).Trim();
            if (_Known.IsMatch(text)) return true;
            return _Random.IsMatch(text) && text.Any(Char.IsAsciiDigit) && text.Any(Char.IsAsciiLetter) && !_Id.IsMatch(text) && !Guid.TryParse(text, out _);
        }

        /// <summary>
        /// Names of the readable headers that seem to hold a key.
        /// </summary>
        /// <param name="headers">Headers.</param>
        /// <returns>Names in the order of the headers.</returns>
        public static List<string> Suspicious(IEnumerable<KeyValuePair<string, string>> headers)
        {
            Require.NotNull(headers, nameof(headers));
            return headers.Where(h => h.Value.Length > 0 && (IsCredential(h.Key) || LooksLikeKey(h.Value))).Select(h => h.Key).ToList();
        }

        /// <summary>
        /// The headers as a viewer sees them, with <see cref="Redactor.Mask"/> in place of every value that seems to be a key.
        /// </summary>
        /// <param name="headers">Headers.</param>
        /// <returns>New map.</returns>
        public static Dictionary<string, string> ForViewers(IReadOnlyDictionary<string, string> headers)
        {
            Require.NotNull(headers, nameof(headers));
            List<string> hidden = Suspicious(headers);
            return headers.ToDictionary(h => h.Key, h => hidden.Contains(h.Key) ? Redactor.Mask : h.Value);
        }
    }
}
