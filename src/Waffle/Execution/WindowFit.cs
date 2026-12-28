namespace Waffle.Execution
{
    using System;
    using System.Globalization;
    using Waffle.Cases;
    using Waffle.Performance;

    /// <summary>
    /// Decides whether a case fits the context window that the endpoint gives the model. A server that gets a longer prompt drops a
    /// part of it, often without saying so, and the reply then says nothing about the model. Thread safe (stateless).
    /// </summary>
    internal static class WindowFit
    {
        internal const int LeastRoom = 1024;
        internal const int MostRoom = 4096;

        /// <summary>
        /// Tokens that must be left for the reply: an eighth of the window, from 1,024 to 4,096, and never more than the reply may have.
        /// </summary>
        /// <param name="window">Window in tokens. Below 1 counts as 1.</param>
        /// <param name="maxOutputTokens">Limit on the reply, or null.</param>
        /// <returns>Tokens.</returns>
        internal static int Room(int window, int? maxOutputTokens)
        {
            int room = Math.Clamp(Math.Max(1, window) / 8, LeastRoom, MostRoom);
            return maxOutputTokens == null ? room : Math.Min(room, Math.Max(1, maxOutputTokens.Value));
        }

        /// <summary>
        /// Why a case does not fit.
        /// </summary>
        /// <param name="testCase">Case. Not null.</param>
        /// <param name="window">Window, or null when it is not known.</param>
        /// <param name="settings">Settings of the template. Not null.</param>
        /// <returns>Null when it fits or the window is not known, otherwise the reason.</returns>
        internal static string? Reason(CaseInstance testCase, ContextWindowFinding? window, TemplateSettings settings)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            ArgumentNullException.ThrowIfNull(settings);
            if (window == null) return null;
            int room = Room(window.Tokens, settings.Behavior.MaxTokens);
            long prompt = PromptTokens.Largest(testCase, settings.ToolMode != Subjects.ToolModeEnum.Off);
            if (prompt + room <= window.Tokens) return null;
            return String.Create(CultureInfo.InvariantCulture, $"does not fit the context window of {window.Tokens} tokens ({window.Source}): the prompt has about {prompt} tokens, and the reply needs room for {room}");
        }
    }
}
