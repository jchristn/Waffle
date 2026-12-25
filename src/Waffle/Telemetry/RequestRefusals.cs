namespace Waffle.Telemetry
{
    using System.Collections.Generic;

    /// <summary>
    /// Codes that say what kept a request from being sent.
    /// </summary>
    public static class RequestRefusals
    {
        /// <summary>
        /// The token limit of the run, the setting <c>limits.maxTokens</c>.
        /// </summary>
        public const string MaxTokens = "maxTokens";

        /// <summary>
        /// The cost limit of the run, the setting <c>limits.maxCostUsd</c>.
        /// </summary>
        public const string MaxCostUsd = "maxCostUsd";

        /// <summary>
        /// The request limit of the run, the setting <c>limits.maxRequests</c>.
        /// </summary>
        public const string MaxRequests = "maxRequests";

        /// <summary>
        /// The token budget that the host shares between runs.
        /// </summary>
        public const string TokenBudget = "tokenBudget";

        /// <summary>
        /// The concurrency limiter of the host.
        /// </summary>
        public const string Limiter = "limiter";

        /// <summary>
        /// Every code.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string> { MaxTokens, MaxCostUsd, MaxRequests, TokenBudget, Limiter };
    }
}
