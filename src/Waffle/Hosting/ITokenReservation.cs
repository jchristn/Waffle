namespace Waffle.Hosting
{
    using System;

    /// <summary>
    /// Tokens set aside for one request. Dispose without Settle gives them all back, which happens when a request failed or
    /// was canceled and its use is unknown.
    /// </summary>
    public interface ITokenReservation : IDisposable
    {
        /// <summary>
        /// Replace the reserved amount with the real use, which may be more or less. Called at most once, before Dispose.
        /// </summary>
        /// <param name="inputTokens">Input tokens used. Zero or more.</param>
        /// <param name="outputTokens">Output tokens used. Zero or more.</param>
        /// <param name="costUsd">Cost at the evaluator's prices, or null when it has none.</param>
        void Settle(long inputTokens, long outputTokens, decimal? costUsd);
    }
}
