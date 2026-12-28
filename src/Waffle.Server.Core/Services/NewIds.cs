namespace Waffle.Server.Core.Services
{
    using System;
    using System.Globalization;
    using System.Text;

    /// <summary>
    /// Makes readable ids from names.
    /// </summary>
    internal static class NewIds
    {
        private const int _MaxSlug = 60;

        /// <summary>
        /// Latin letters without their marks, digits and hyphens, at most 60 characters.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="fallback">What a name without any of them gives.</param>
        /// <returns>Id.</returns>
        internal static string Slug(string name, string fallback)
        {
            Require.NotNull(name, nameof(name));
            Require.NotBlank(fallback, nameof(fallback));
            StringBuilder ret = new StringBuilder();
            foreach (char c in name.Normalize(NormalizationForm.FormKD))
            {
                if (ret.Length >= _MaxSlug) break;
                if (Char.IsAsciiLetterOrDigit(c)) ret.Append(Char.ToLowerInvariant(c));
                else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && c != '\'' && c != '\u2019' && ret.Length > 0 && ret[ret.Length - 1] != '-') ret.Append('-');
            }
            string slug = ret.ToString().Trim('-');
            return slug.Length < 1 ? fallback : slug;
        }

        /// <summary>
        /// The first free name of a row: the wanted one, then with -2, -3 and so on.
        /// </summary>
        /// <param name="wanted">Name.</param>
        /// <param name="end">What follows the number, such as an extension.</param>
        /// <param name="taken">Whether a name is taken.</param>
        /// <returns>Name.</returns>
        internal static string Free(string wanted, string end, Func<string, bool> taken)
        {
            Require.NotNull(wanted, nameof(wanted));
            Require.NotNull(end, nameof(end));
            Require.NotNull(taken, nameof(taken));
            string ret = wanted + end;
            for (int i = 2; taken(ret); i++) ret = wanted + "-" + i.ToString(CultureInfo.InvariantCulture) + end;
            return ret;
        }
    }
}
