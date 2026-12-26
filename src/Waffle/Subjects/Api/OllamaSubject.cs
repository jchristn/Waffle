namespace Waffle.Subjects.Api
{
    using System;

    /// <summary>
    /// Subject served by Ollama, reached through its OpenAI-compatible interface. It needs no key. An endpoint without a path,
    /// such as http://localhost:11434, gets /v1.
    /// Thread safe.
    /// </summary>
    public class OllamaSubject : OpenAiCompatibleSubject
    {
        /// <summary>
        /// Endpoint used when the options leave it null.
        /// </summary>
        public static Uri DefaultEndpoint { get; } = new Uri("http://127.0.0.1:11434/v1");

        /// <summary>
        /// Instantiate the subject.
        /// </summary>
        /// <param name="options">Options. Not null.</param>
        /// <exception cref="ArgumentNullException">Options is null.</exception>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">Options are invalid.</exception>
        public OllamaSubject(ApiSubjectOptions options)
            : base(options, ApiProviderNames.Ollama, DefaultEndpoint, WithPath)
        {
        }

        private static Uri WithPath(Uri endpoint)
        {
            if (endpoint.AbsolutePath.Trim('/').Length > 0) return endpoint;
            return new UriBuilder(endpoint) { Path = DefaultEndpoint.AbsolutePath }.Uri;
        }
    }
}
