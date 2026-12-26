namespace Waffle.Telemetry
{
    using System;
    using Waffle.Execution;

    /// <summary>
    /// Rates and cost of an attempt, worked out from its measurements. Values that are already set are kept. Thread safe
    /// (stateless).
    /// </summary>
    internal static class AttemptMath
    {
        internal static void Complete(AttemptTelemetry a, PricingSettings? prices)
        {
            ArgumentNullException.ThrowIfNull(a);
            bool estimated = a.OriginOf("outputTokens") == TelemetryOriginEnum.Estimated;
            if (a.TotalTokens == null && a.InputTokens != null && a.OutputTokens != null)
            {
                a.TotalTokens = Guard.Add(a.InputTokens, a.OutputTokens);
                if (estimated || a.OriginOf("inputTokens") == TelemetryOriginEnum.Estimated) a.SetOrigin(TelemetryOriginEnum.Estimated, "totalTokens");
            }

            double? streaming = a.LastOutputMs - a.FirstOutputMs;
            if (a.OutputTokensPerSecond == null && !Explained(a, "outputTokensPerSecond") && a.OutputTokens > 0 && a.Chunks > 1 && streaming > 0)
            {
                a.OutputTokensPerSecond = a.OutputTokens * 1000.0 / streaming;
                if (estimated) a.SetOrigin(TelemetryOriginEnum.Estimated, "outputTokensPerSecond");
            }
            if (a.OutputTokensPerSecond == null) Explain(a, a.ErrorClass != null ? TelemetryMissingEnum.NoResponse : a.Streamed == true ? TelemetryMissingEnum.NotApplicable : a.Streamed == false ? TelemetryMissingEnum.EndpointDidNotStream : ReasonOf(a, "totalMs"), "outputTokensPerSecond");
            if (a.EndToEndTokensPerSecond == null && !Explained(a, "endToEndTokensPerSecond") && a.OutputTokens > 0 && a.TotalMs > 0)
            {
                a.EndToEndTokensPerSecond = a.OutputTokens * 1000.0 / a.TotalMs;
                if (estimated) a.SetOrigin(TelemetryOriginEnum.Estimated, "endToEndTokensPerSecond");
            }
            if (a.EndToEndTokensPerSecond == null) Explain(a, a.ErrorClass != null ? TelemetryMissingEnum.NoResponse : a.OutputTokens == null ? ReasonOf(a, "outputTokens") : a.TotalMs == null ? ReasonOf(a, "totalMs") : TelemetryMissingEnum.NotApplicable, "endToEndTokensPerSecond");

            a.InputPricePerMillion ??= prices?.InputPerMillionTokens;
            a.OutputPricePerMillion ??= prices?.OutputPerMillionTokens;
            if (a.CostUsd == null && a.InputTokens != null && a.OutputTokens != null && (a.InputPricePerMillion != null || a.OutputPricePerMillion != null))
                a.CostUsd = RunBudget.Cost(a.InputTokens.Value, a.OutputTokens.Value, a.InputPricePerMillion, a.OutputPricePerMillion);
            if (a.InputPricePerMillion == null) Explain(a, TelemetryMissingEnum.NoPrice, "inputPricePerMillion");
            if (a.OutputPricePerMillion == null) Explain(a, TelemetryMissingEnum.NoPrice, "outputPricePerMillion");
            if (a.CostUsd == null) Explain(a, a.InputPricePerMillion == null && a.OutputPricePerMillion == null ? TelemetryMissingEnum.NoPrice : TelemetryMissingEnum.NotApplicable, "costUsd");
        }

        internal static void Explain(TelemetryRecord record, TelemetryMissingEnum reason, params string[] fields)
        {
            foreach (string field in fields)
                if (record.Missing == null || !record.Missing.ContainsKey(field)) record.SetMissing(reason, field);
        }

        // Whoever measured the attempt has already said that there is no such figure.
        private static bool Explained(TelemetryRecord record, string field)
        {
            return record.Missing != null && record.Missing.ContainsKey(field);
        }

        // A figure made from others is missing for the reason they are.
        internal static TelemetryMissingEnum ReasonOf(TelemetryRecord record, string field)
        {
            TelemetryMissingEnum reason;
            return record.Missing != null && record.Missing.TryGetValue(field, out reason) ? reason : TelemetryMissingEnum.NotRecorded;
        }
    }
}
