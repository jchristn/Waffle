namespace Waffle.Exceptions
{
    using System;
    using System.Text.RegularExpressions;

    /// <summary>
    /// The subject rejected a request because the model does not support tool calling (for example Ollama's
    /// "does not support tools" HTTP 400). Cases that need tools are reported as not applicable, not as failures.
    /// </summary>
    public class ToolsUnsupportedException : SubjectException
    {
        private static readonly Regex _Pattern = new Regex(
            @"does\s+not\s+support\s+(tools|tool\s+use|tool\s+calls?|tool\s+calling|function\s+call(s|ing)?|functions)|(tools?|tool\s+use|tool\s+calling|function\s+calling)\s+(is|are)\s+not\s+(supported|enabled|available)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <param name="statusCode">HTTP status code, or null. Any value is valid.</param>
        public ToolsUnsupportedException(string message, int? statusCode = null) : base(message, statusCode, false, null)
        {
        }

        /// <summary>
        /// True when a provider error body says the model does not support tool calling.
        /// </summary>
        /// <param name="statusCode">HTTP status code. Any value is valid.</param>
        /// <param name="body">Response body.</param>
        /// <returns>True when the error is a tool-support refusal.</returns>
        public static bool Matches(int statusCode, string? body)
        {
            if (String.IsNullOrEmpty(body)) return false;
            if (statusCode != 400 && statusCode != 404 && statusCode != 422 && statusCode != 501) return false;
            return _Pattern.IsMatch(body);
        }
    }
}
