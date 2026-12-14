namespace Test.Shared.Tui
{
    using System;

    /// <summary>
    /// Assertions for TUI tests. Failures throw InvalidOperationException with context.
    /// </summary>
    public static class TuiAssert
    {
        /// <summary>
        /// Assert a condition.
        /// </summary>
        /// <param name="condition">Condition.</param>
        /// <param name="message">Message when false.</param>
        public static void True(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        /// <summary>
        /// Assert that text contains a substring.
        /// </summary>
        /// <param name="text">Text (for example a rendered frame).</param>
        /// <param name="needle">Expected substring.</param>
        /// <param name="where">What the text is, for the message.</param>
        public static void Contains(string text, string needle, string where)
        {
            if (text == null || !text.Contains(needle, StringComparison.Ordinal))
                throw new InvalidOperationException(where + " does not contain '" + needle + "'. Rendered:\n" + text);
        }

        /// <summary>
        /// Assert that rendered text holds no em dash.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="where">What the text is.</param>
        public static void NoEmDash(string text, string where)
        {
            if (text != null && text.Contains('\u2014')) throw new InvalidOperationException(where + " contains an em dash.");
        }
    }
}
