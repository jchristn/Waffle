namespace Waffle.Subjects
{
    /// <summary>
    /// How a subject is reached.
    /// </summary>
    public enum AccessKindEnum
    {
        /// <summary>
        /// An HTTP API (OpenAI-compatible, Ollama, Anthropic or Gemini).
        /// </summary>
        Api,

        /// <summary>
        /// An agent harness CLI run non-interactively in a sandbox.
        /// </summary>
        Harness,

        /// <summary>
        /// Any command that reads a prompt and prints a response.
        /// </summary>
        Command,

        /// <summary>
        /// A subject implemented in code by the caller.
        /// </summary>
        Custom
    }
}
