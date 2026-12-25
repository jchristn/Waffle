namespace Waffle.Subjects.Api
{
    using System;
    using System.Globalization;

    /// <summary>
    /// What a Claude model accepts, read from its name. Older generations are the exception that has to be known; a
    /// name that is not recognized as one of them is treated as a current model. Names that are not Claude models,
    /// such as those of other servers with an Anthropic-compatible API, keep the older form.
    /// </summary>
    internal static class ClaudeModel
    {
        private const string _Prefix = "claude-";

        /// <summary>
        /// Whether thinking is adaptive and controlled by effort (4.6 and later) and not by a token budget.
        /// </summary>
        /// <param name="model">Model name, with or without a vendor prefix.</param>
        /// <returns>True for adaptive thinking.</returns>
        internal static bool AdaptiveThinking(string? model)
        {
            return Generation(model) >= 406;
        }

        /// <summary>
        /// Whether temperature and top-p may be set (before 4.7).
        /// </summary>
        /// <param name="model">Model name, with or without a vendor prefix.</param>
        /// <returns>True when they may be set.</returns>
        internal static bool Sampling(string? model)
        {
            return Generation(model) < 407;
        }

        /// <summary>
        /// Generation as major * 100 + minor: 405 for claude-haiku-4-5. 0 when the name is not a Claude model, and
        /// the highest value for a Claude model without a version.
        /// </summary>
        /// <param name="model">Model name.</param>
        /// <returns>Generation.</returns>
        internal static int Generation(string? model)
        {
            string name = (model ?? "").Trim().ToLowerInvariant();
            int at = name.IndexOf(_Prefix, StringComparison.Ordinal);
            if (at < 0) return 0;
            string[] parts = name.Substring(at + _Prefix.Length).Split('-', '.', '@', ':', '_', '/');
            if (parts[0] == "instant") return 100;
            for (int i = 0; i < parts.Length; i++)
            {
                int major;
                if (!Version(parts[i], out major)) continue;
                int minor;
                if (i + 1 >= parts.Length || !Version(parts[i + 1], out minor)) minor = 0;
                return major * 100 + minor;
            }
            return Int32.MaxValue;
        }

        private static bool Version(string part, out int value)
        {
            // Longer numbers are dates.
            value = 0;
            return part.Length <= 2 && Int32.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }
    }
}
