namespace Waffle.Subjects.Api
{
    using System.Collections.Generic;

    /// <summary>
    /// Names of the API styles, as in <see cref="SubjectSpec.Provider"/>, reports and command options.
    /// </summary>
    public static class ApiProviderNames
    {
        /// <summary>
        /// OpenAI Chat Completions.
        /// </summary>
        public const string OpenAi = "openai";

        /// <summary>
        /// Ollama, through its OpenAI-compatible interface or its own, as the path of the endpoint says.
        /// </summary>
        public const string Ollama = "ollama";

        /// <summary>
        /// Anthropic Messages.
        /// </summary>
        public const string Anthropic = "anthropic";

        /// <summary>
        /// Gemini generateContent.
        /// </summary>
        public const string Gemini = "gemini";

        /// <summary>
        /// Every name, the default first.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string> { OpenAi, Ollama, Anthropic, Gemini }.AsReadOnly();
    }
}
