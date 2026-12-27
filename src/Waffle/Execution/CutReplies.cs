namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Finish reasons that say that a reply was cut off at a token limit. Thread safe (stateless).
    /// </summary>
    public static class CutReplies
    {
        /// <summary>
        /// The reasons that the supported providers use, in lower case.
        /// </summary>
        public static IReadOnlyList<string> Reasons { get; } = new List<string> { "length", "max_tokens", "model_context_window_exceeded" };

        /// <summary>
        /// Whether a finish reason says that the reply was cut off.
        /// </summary>
        /// <param name="finishReason">Finish reason, or null when the provider gave none.</param>
        /// <returns>True when it was.</returns>
        public static bool Is(string? finishReason)
        {
            return finishReason != null && Reasons.Contains(finishReason, StringComparer.OrdinalIgnoreCase);
        }
    }
}
