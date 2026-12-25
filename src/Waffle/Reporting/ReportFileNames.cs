namespace Waffle.Reporting
{
    using System;
    using System.Globalization;
    using System.Text;

    /// <summary>
    /// Standard report file names: yyyyMMdd-HHmmss (UTC)-model slug[-label slug]. Thread safe (stateless).
    /// </summary>
    public static class ReportFileNames
    {
        /// <summary>
        /// Base file name without extension.
        /// </summary>
        /// <param name="startedUtc">Run start, UTC. Any value is valid.</param>
        /// <param name="model">Model name; slugged to lowercase letters, digits, dots and dashes.</param>
        /// <param name="label">Label or null.</param>
        /// <returns>Base name.</returns>
        public static string BaseName(DateTime startedUtc, string model, string? label)
        {
            ArgumentNullException.ThrowIfNull(model);
            DateTime utc = startedUtc.Kind == DateTimeKind.Local ? startedUtc.ToUniversalTime() : startedUtc;
            string name = utc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Slug(model, "model");
            if (!String.IsNullOrWhiteSpace(label)) name += "-" + Slug(label, "label");
            return name;
        }

        /// <summary>
        /// Slug a value: lowercase; letters, digits, dots and dashes kept; anything else becomes a dash; repeated
        /// dashes collapsed; leading and trailing dashes and dots removed.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <param name="fallback">Result when the slug is empty.</param>
        /// <returns>Slug.</returns>
        public static string Slug(string? value, string fallback)
        {
            ArgumentNullException.ThrowIfNull(fallback);
            StringBuilder sb = new StringBuilder();
            foreach (char ch in (value ?? "").ToLowerInvariant())
            {
                bool keep = (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '.' || ch == '-';
                char c = keep ? ch : '-';
                if (c == '-' && sb.Length > 0 && sb[sb.Length - 1] == '-') continue;
                sb.Append(c);
            }
            string s = sb.ToString().Trim('-', '.');
            return s.Length == 0 ? fallback : s;
        }
    }
}
