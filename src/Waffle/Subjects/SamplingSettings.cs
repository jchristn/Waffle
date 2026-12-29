namespace Waffle.Subjects
{
    using System;

    /// <summary>
    /// Sampling settings sent with every request and recorded in the report. Null means the provider default.
    /// </summary>
    public class SamplingSettings
    {
        private double? _Temperature = null;
        private double? _TopP = null;
        private int? _MaxTokens = null;

        /// <summary>
        /// Temperature, 0 to 2.
        /// Minimum 0, maximum 2.
        /// </summary>
        public double? Temperature
        {
            get { return _Temperature; }
            set { _Temperature = Guard.Setting(value, 0, 2); }
        }

        /// <summary>
        /// Nucleus sampling, 0 to 1.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double? TopP
        {
            get { return _TopP; }
            set { _TopP = Guard.Setting(value, 0, 1); }
        }

        /// <summary>
        /// Maximum output tokens per response.
        /// Minimum 1.
        /// </summary>
        public int? MaxTokens
        {
            get { return _MaxTokens; }
            set { _MaxTokens = Guard.Setting(value, 1, Int32.MaxValue); }
        }

        /// <summary>
        /// Reasoning effort (low, medium, high) where the provider supports it.
        /// </summary>
        public string? ReasoningEffort { get; set; }

        /// <summary>
        /// Sampling seed sent to providers that accept one. The first trial of a case gets this seed, and every further trial its own,
        /// counted up from it: with the same seed a provider would give the same answer again.
        /// Any value is valid.
        /// </summary>
        public int? Seed { get; set; }

        /// <summary>
        /// The settings for one trial.
        /// </summary>
        /// <param name="trial">Trial number. Minimum 1.</param>
        /// <returns>These settings for the first trial or without a seed, otherwise a copy with the seed of the trial.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Trial is less than 1.</exception>
        internal SamplingSettings ForTrial(int trial)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(trial, 1);
            if (trial == 1 || Seed == null) return this;
            int step = trial - 1;
            // The largest seeds count down, because a sum above the range of an integer would become negative.
            int seed = Seed.Value > Int32.MaxValue - step ? Seed.Value - step : Seed.Value + step;
            return new SamplingSettings { Temperature = Temperature, TopP = TopP, MaxTokens = MaxTokens, ReasoningEffort = ReasoningEffort, Seed = seed };
        }
    }
}
