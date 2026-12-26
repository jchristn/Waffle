namespace Waffle.Runner.Execution
{
    using System;
    using Waffle.Subjects;

    /// <summary>
    /// Explains a connection test whose reply says nothing. A connection that returns empty replies would otherwise look like a
    /// weak model. Thread safe (stateless).
    /// </summary>
    public static class EmptyReply
    {
        /// <summary>
        /// Output tokens a connection test allows, enough for a model that reasons before it answers.
        /// </summary>
        public const int TestMaxTokens = 2048;

        /// <summary>
        /// What is wrong with an empty reply.
        /// </summary>
        /// <param name="response">Reply. Not null.</param>
        /// <returns>An explanation with what to check, or null when the reply is not empty.</returns>
        /// <exception cref="ArgumentNullException">The reply is null.</exception>
        public static string? Explain(SubjectResponse response)
        {
            ArgumentNullException.ThrowIfNull(response);
            if (!response.IsEmpty) return null;
            bool cut = String.Equals(response.FinishReason, "length", StringComparison.OrdinalIgnoreCase) || String.Equals(response.FinishReason, "max_tokens", StringComparison.OrdinalIgnoreCase);
            if (cut) return "The subject answered, but its reply was empty, because it reached the limit on output tokens before it wrote any text. Raise the limit or lower the reasoning effort.";
            if (!String.IsNullOrWhiteSpace(response.Reasoning)) return "The subject answered with reasoning only, and the reply itself was empty. Check the settings for reasoning of the model or the endpoint.";
            return Text;
        }

        /// <summary>
        /// The explanation when nothing more is known than that the reply was empty.
        /// </summary>
        public const string Text = "The subject answered, but its reply was empty. Check the model name, and whether the endpoint supports this kind of API.";
    }
}
