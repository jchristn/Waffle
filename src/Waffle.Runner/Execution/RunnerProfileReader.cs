namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Reads the run profile of an offer and lowers what it asks for, at every scope, to the limits of the runner's owner.
    /// Thread safe.
    /// </summary>
    public static class RunnerProfileReader
    {
        /// <summary>
        /// Read and check the profile of an offer.
        /// </summary>
        /// <param name="offer">Offer. Not null.</param>
        /// <returns>A new profile, or null when the offer has none.</returns>
        /// <exception cref="ArgumentNullException">Offer is null.</exception>
        /// <exception cref="WaffleConfigurationException">The profile is invalid, or needs something an offer cannot carry.</exception>
        public static RunProfile? Read(RunnerRunOffer offer)
        {
            ArgumentNullException.ThrowIfNull(offer);
            if (offer.Profile == null || offer.Profile.Value.ValueKind == JsonValueKind.Null) return null;
            if (offer.Profile.Value.ValueKind != JsonValueKind.Object) throw new WaffleConfigurationException("The run profile is not a JSON object.");
            RunProfile profile = RunProfileJson.Parse(offer.Profile.Value.GetRawText());
            foreach (RunSettings s in All(profile))
            {
                // The offer has one judge without a name, so a name could only fail later, after the run was accepted.
                if (s.Judge != null) throw new WaffleConfigurationException("The run profile names the judge '" + s.Judge + "'. An offer carries one judge, which has no name.");
                try
                {
                    // It becomes an argument of a harness.
                    RunnerGuard.OptionalWord(s.ReasoningEffort, 32, "reasoningEffort");
                }
                catch (ArgumentException ex)
                {
                    throw new WaffleConfigurationException("The run profile is invalid: " + ex.Message, ex);
                }
            }
            return profile;
        }

        /// <summary>
        /// Lower a profile to the limits. The profile is changed.
        /// </summary>
        /// <param name="profile">Profile. Not null.</param>
        /// <param name="limits">Limits. Not null.</param>
        /// <param name="captureContent">Whether content may be recorded.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static void Lower(RunProfile profile, RunnerRunLimits limits, bool captureContent)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(limits);
            foreach (RunSettings s in All(profile))
            {
                if (s.Concurrency > limits.Concurrency) s.Concurrency = limits.Concurrency;
                if (s.ConcurrencyLevels != null) s.ConcurrencyLevels = s.ConcurrencyLevels.Select(c => Math.Min(c, limits.Concurrency)).Distinct().ToList();
                RunnerTelemetryLevelEnum level;
                if (s.TelemetryLevel != null && Enum.TryParse(s.TelemetryLevel, true, out level) && level > limits.TelemetryLevel) s.TelemetryLevel = limits.TelemetryLevel.ToString().ToLowerInvariant();
                if (!captureContent && s.CaptureContent == true) s.CaptureContent = false;
            }
            if (!captureContent) profile.Defaults.CaptureContent = false;
        }

        /// <summary>
        /// The most trials at a time that a step asks for as a whole. Narrower scopes only divide that number.
        /// </summary>
        /// <param name="profile">Profile, or null.</param>
        /// <param name="step">Step.</param>
        /// <returns>The number, or null when the profile does not say.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Step is unknown.</exception>
        public static int? Concurrency(RunProfile? profile, RunStepEnum step)
        {
            RunnerGuard.Defined(step, nameof(step));
            if (profile == null) return null;
            StepProfile? given;
            profile.Steps.TryGetValue(step, out given);
            return given?.Settings.Concurrency ?? profile.Defaults.Concurrency;
        }

        /// <summary>
        /// The seed of the generated cases that a profile gives.
        /// </summary>
        /// <param name="profile">Profile, or null.</param>
        /// <returns>The seed, or null when the profile does not say.</returns>
        public static int? Seed(RunProfile? profile)
        {
            if (profile == null) return null;
            StepProfile? given;
            profile.Steps.TryGetValue(RunStepEnum.Behavior, out given);
            return given?.Settings.Seed ?? profile.Defaults.Seed;
        }

        /// <summary>
        /// Whether a step runs.
        /// </summary>
        /// <param name="profile">Profile, or null.</param>
        /// <param name="step">Step.</param>
        /// <returns>False when the profile turns the whole step off.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Step is unknown.</exception>
        public static bool Enabled(RunProfile? profile, RunStepEnum step)
        {
            RunnerGuard.Defined(step, nameof(step));
            StepProfile? given;
            return profile == null || !profile.Steps.TryGetValue(step, out given) || given == null || given.Settings.Enabled != false;
        }

        private static IEnumerable<RunSettings> All(RunProfile profile)
        {
            yield return profile.Defaults;
            foreach (StepProfile step in profile.Steps.Values.Where(s => s != null))
            {
                yield return step.Settings;
                foreach (Dictionary<string, RunSettings> named in step.Scopes.Values.Where(n => n != null))
                    foreach (RunSettings s in named.Values.Where(v => v != null)) yield return s;
            }
        }
    }
}
