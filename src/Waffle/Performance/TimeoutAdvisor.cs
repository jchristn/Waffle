namespace Waffle.Performance
{
    using System;
    using Waffle.Exceptions;

    /// <summary>
    /// Suggests timeouts from measurements. Thread safe (stateless).
    /// </summary>
    public static class TimeoutAdvisor
    {
        /// <summary>
        /// Suggest timeouts.
        /// </summary>
        /// <param name="slowestFirstOutputMs">Slowest first output in milliseconds. Finite, at least 0.</param>
        /// <param name="lowestOutputTokensPerSecond">Lowest output rate, or null or 0 when it is not known.</param>
        /// <param name="settings">Multipliers and bounds, or null for the defaults.</param>
        /// <returns>Suggestion with its inputs.</returns>
        /// <exception cref="ArgumentOutOfRangeException">A measurement is negative or not finite.</exception>
        /// <exception cref="WaffleConfigurationException">A lower bound is above its upper bound.</exception>
        public static TimeoutSuggestion Suggest(double slowestFirstOutputMs, double? lowestOutputTokensPerSecond, TimeoutSuggestionSettings? settings)
        {
            if (!Double.IsFinite(slowestFirstOutputMs) || slowestFirstOutputMs < 0)
                throw new ArgumentOutOfRangeException(nameof(slowestFirstOutputMs), slowestFirstOutputMs, "The first output time must be finite and at least 0.");
            if (lowestOutputTokensPerSecond != null && (!Double.IsFinite(lowestOutputTokensPerSecond.Value) || lowestOutputTokensPerSecond.Value < 0))
                throw new ArgumentOutOfRangeException(nameof(lowestOutputTokensPerSecond), lowestOutputTokensPerSecond, "The output rate must be finite and at least 0.");
            TimeoutSuggestionSettings s = settings == null ? new TimeoutSuggestionSettings() : settings.Clone();
            s.Validate();

            double first = slowestFirstOutputMs / 1000.0;
            bool known = lowestOutputTokensPerSecond != null && lowestOutputTokensPerSecond.Value > 0;
            double generate = known ? s.AnswerTokens / lowestOutputTokensPerSecond!.Value : s.UnknownGenerationSeconds;
            int inactivity = Bounded(first * s.InactivityMultiplier, s.InactivityMinimumSeconds, s.InactivityMaximumSeconds);
            return new TimeoutSuggestion
            {
                RequestSeconds = Bounded(first * s.FirstOutputMultiplier + generate * s.GenerationMultiplier, s.RequestMinimumSeconds, s.RequestMaximumSeconds),
                InactivitySeconds = inactivity,
                StallSeconds = Bounded(inactivity * s.StallMultiplier, s.StallMinimumSeconds, s.StallMaximumSeconds),
                SlowestFirstOutputMs = slowestFirstOutputMs,
                LowestOutputTokensPerSecond = known ? lowestOutputTokensPerSecond : null,
                Settings = s
            };
        }

        private static int Bounded(double seconds, int min, int max)
        {
            // Clamped before the conversion, so a huge value cannot overflow.
            return (int)Math.Clamp(Math.Ceiling(seconds), min, max);
        }
    }
}
