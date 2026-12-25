namespace Waffle.Telemetry
{
    using Waffle.Reporting;

    /// <summary>
    /// What to record of one part of a run. A run has one, and a step or dimension may have its own. Immutable.
    /// </summary>
    internal sealed class TelemetryPolicy
    {
        internal TelemetryLevelEnum Level { get; }

        internal bool? CaptureContent { get; }

        internal TranscriptRetentionEnum Transcripts { get; }

        internal bool WantsBodies
        {
            get { return CaptureContent != false && (Level == TelemetryLevelEnum.Full || (Level == TelemetryLevelEnum.Standard && CaptureContent == true)); }
        }

        /// <summary>
        /// Whether content is kept or not depending on how the trial ends, so that records wait for the end of the trial.
        /// </summary>
        internal bool DependsOnTrial
        {
            get { return Level == TelemetryLevelEnum.Standard && CaptureContent == null && Transcripts == TranscriptRetentionEnum.Failed; }
        }

        internal TelemetryPolicy(TelemetryLevelEnum level, bool? captureContent, TranscriptRetentionEnum transcripts)
        {
            Level = Guard.Defined(level, nameof(level));
            CaptureContent = captureContent;
            Transcripts = Guard.Defined(transcripts, nameof(transcripts));
        }

        /// <summary>
        /// Why a content field is not kept, or null when it is.
        /// </summary>
        internal TelemetryMissingEnum? WhyNoContent(TelemetryField field, bool failedTrial)
        {
            System.ArgumentNullException.ThrowIfNull(field);
            if (CaptureContent == false) return TelemetryMissingEnum.CaptureDisabled;
            if (Level == TelemetryLevelEnum.Full) return null;
            if (Level == TelemetryLevelEnum.Summary) return TelemetryMissingEnum.CaptureLevel;
            if (CaptureContent == true) return null;
            if (field.Level > Level) return TelemetryMissingEnum.CaptureLevel;
            if (Transcripts == TranscriptRetentionEnum.All || (Transcripts == TranscriptRetentionEnum.Failed && failedTrial)) return null;
            return TelemetryMissingEnum.NotRetained;
        }
    }
}
