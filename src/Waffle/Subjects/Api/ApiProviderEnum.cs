namespace Waffle.Subjects.Api
{
    /// <summary>
    /// API wire format.
    /// </summary>
    public enum ApiProviderEnum
    {
        /// <summary>
        /// OpenAI Chat Completions (also vLLM, LM Studio, llama.cpp server, OpenRouter, Azure).
        /// </summary>
        OpenAi,

        /// <summary>
        /// Anthropic Messages.
        /// </summary>
        Anthropic,

        /// <summary>
        /// Gemini generateContent.
        /// </summary>
        Gemini,

        /// <summary>
        /// Ollama, through its OpenAI-compatible interface or its own, as the path of the endpoint says.
        /// </summary>
        Ollama
    }
}
