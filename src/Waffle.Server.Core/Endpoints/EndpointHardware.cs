namespace Waffle.Server.Core.Endpoints
{
    using System;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Names what stands behind an endpoint when its address says so. A computer of your own cannot be told from its address, so a subject names it.
    /// </summary>
    internal static class EndpointHardware
    {
        /// <summary>Longest name.</summary>
        internal const int MaxLength = 128;

        /// <summary>Name of the service at a host.</summary>
        /// <param name="access">How the subject is reached, such as <c>api</c>.</param>
        /// <param name="provider">API style, whose public endpoint counts when there is no host.</param>
        /// <param name="host">Host of the endpoint, or null.</param>
        /// <returns>Name, or null when the host is not a known service.</returns>
        internal static string? Of(string? access, string? provider, string? host)
        {
            if (!String.Equals(access, "api", StringComparison.OrdinalIgnoreCase)) return null;
            if (String.IsNullOrEmpty(host))
            {
                return provider switch
                {
                    ApiProviderNames.OpenAi => "OpenAI",
                    ApiProviderNames.Anthropic => "Anthropic",
                    ApiProviderNames.Gemini => "Google",
                    _ => null
                };
            }
            if (Within(host, "ollama.com")) return "Ollama Cloud";
            if (Within(host, "openai.com")) return "OpenAI";
            if (Within(host, "anthropic.com")) return "Anthropic";
            if (Within(host, "googleapis.com")) return "Google";
            return null;
        }

        private static bool Within(string host, string domain)
        {
            return host.Equals(domain, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
        }
    }
}
