namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Configuration;
    using Waffle.Reporting;

    /// <summary>
    /// Works out how a run is recorded from the options of the request and the resolved settings.
    /// </summary>
    internal static class TelemetrySetup
    {
        /// <summary>
        /// Put the level and content choice of the options into the settings given for the run, so that they pass through
        /// the same layers as every other setting. A choice that is already there stays. Without a sink nothing changes.
        /// </summary>
        internal static RunSettings Explicit(RunSettings settings, TelemetryOptions? options, ITelemetrySink? sink)
        {
            ArgumentNullException.ThrowIfNull(settings);
            if (sink == null || options == null) return settings;
            if (settings.TelemetryLevel == null && options.GivenLevel != null) settings.TelemetryLevel = Name(options.GivenLevel.Value);
            settings.CaptureContent ??= options.CaptureContent;
            return settings;
        }

        /// <summary>
        /// Same as Explicit, leaving the given settings as they are.
        /// </summary>
        internal static RunSettings ExplicitCopy(RunSettings? settings, TelemetryOptions? options, ITelemetrySink? sink)
        {
            RunSettings copy = new RunSettings();
            if (settings != null)
                foreach (RunSettingDescriptor d in RunSettingCatalog.All)
                {
                    object? value = d.Get(settings);
                    if (value != null) d.Set(copy, value);
                }
            return Explicit(copy, options, sink);
        }

        /// <summary>
        /// Options for the recorder of a run: those of the request, completed with what the run already knows.
        /// </summary>
        internal static TelemetryOptions Options(TelemetryOptions? given, RunSettings settings, TranscriptRetentionEnum transcripts, IEnumerable<string?> secrets, IEnumerable<object?> holders, PricingSettings? pricing, bool redactEndpoint, int part)
        {
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(secrets);
            ArgumentNullException.ThrowIfNull(holders);
            TelemetryOptions ret = (given ?? new TelemetryOptions()).Copy();
            TelemetryPolicy policy = Policy(settings, given?.GivenTranscripts ?? transcripts);
            ret.Level = policy.Level;
            ret.CaptureContent = policy.CaptureContent;
            ret.Transcripts = policy.Transcripts;
            ret.SecretValues = ret.SecretValues.Concat(secrets).Concat(holders.OfType<ISecretHolder>().SelectMany(h => h.SecretValues))
                .Where(s => !String.IsNullOrEmpty(s)).Select(s => s!).Distinct(StringComparer.Ordinal).ToList();
            ret.RedactEndpoint |= redactEndpoint;
            if (pricing != null && (pricing.InputPerMillionTokens != null || pricing.OutputPerMillionTokens != null)) ret.Pricing = pricing;
            ret.Part = Math.Max(ret.Part, part);
            return ret;
        }

        /// <summary>
        /// What the settings of a step or dimension ask for.
        /// </summary>
        internal static TelemetryPolicy Policy(RunSettings settings, TranscriptRetentionEnum transcripts)
        {
            ArgumentNullException.ThrowIfNull(settings);
            return new TelemetryPolicy(Level(settings.TelemetryLevel), settings.CaptureContent, transcripts);
        }

        internal static string Name(TelemetryLevelEnum level)
        {
            return Guard.Defined(level, nameof(level)).ToString().ToLowerInvariant();
        }

        private static TelemetryLevelEnum Level(string? name)
        {
            switch (name)
            {
                case "summary": return TelemetryLevelEnum.Summary;
                case "full": return TelemetryLevelEnum.Full;
                default: return TelemetryLevelEnum.Standard;
            }
        }
    }
}
