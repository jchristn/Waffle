namespace Waffle.Provenance
{
    using System;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Hashing;
    using Waffle.Reporting;

    /// <summary>
    /// FNV-1a 64 hash of everything that determines a run's cases and grading: settings, selection, subject,
    /// sampling and suite hashes. Thread safe (stateless).
    /// </summary>
    public static class ConfigurationHash
    {
        /// <summary>
        /// Compute the hash.
        /// </summary>
        /// <param name="report">Report with settings, selection, subject and suites filled in.</param>
        /// <returns>16 hex characters.</returns>
        public static string Compute(EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(report);
            StringBuilder sb = new StringBuilder();
            SettingsInfo s = report.Settings;
            sb.Append("variants=").Append(s.Variants.ToString(CultureInfo.InvariantCulture)).Append('\n');
            if (s.MinCasesPerDimension != null) sb.Append("casesPerDimension=").Append(s.MinCasesPerDimension.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            if (s.MinCasesPerSubDimension != null && s.MinCasesPerSubDimension.Value > 0) sb.Append("casesPerSubDimension=").Append(s.MinCasesPerSubDimension.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("trials=").Append(s.Trials.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("seed=").Append(s.Seed.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("maxContext=").Append(s.MaxContextTokens.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("maxToolIterations=").Append(s.MaxToolIterations.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("bootstrap=").Append(s.BootstrapResamples.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("capacityThreshold=").Append(s.CapacityThreshold.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("maxErrorRate=").Append(s.MaxErrorRate.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("selection=").Append(report.Selection.Requested).Append('\n');
            sb.Append("access=").Append(report.Subject.Access).Append('\n');
            sb.Append("provider=").Append(report.Subject.Provider ?? "").Append('\n');
            sb.Append("model=").Append(report.Subject.Model).Append('\n');
            sb.Append("tools=").Append(report.Subject.Tools).Append('\n');
            sb.Append("harness=").Append(report.Subject.Harness ?? "").Append('\n');
            sb.Append("temperature=").Append(Fmt(report.Subject.Sampling.Temperature)).Append('\n');
            sb.Append("topP=").Append(Fmt(report.Subject.Sampling.TopP)).Append('\n');
            sb.Append("maxTokens=").Append(report.Subject.Sampling.MaxTokens?.ToString(CultureInfo.InvariantCulture) ?? "").Append('\n');
            sb.Append("reasoning=").Append(report.Subject.Sampling.ReasoningEffort ?? "").Append('\n');
            sb.Append("judge=").Append(report.Judge?.Model ?? "").Append('\n');
            foreach (SuiteInfo suite in report.Suites.OrderBy(x => x.Id, StringComparer.Ordinal))
                sb.Append("suite=").Append(suite.Id).Append('@').Append(suite.Version.ToString(CultureInfo.InvariantCulture)).Append(':').Append(suite.Sha256).Append('\n');
            return Fnv1a.Hex64(sb.ToString());
        }

        private static string Fmt(double? v)
        {
            return v == null ? "" : v.Value.ToString("R", CultureInfo.InvariantCulture);
        }
    }
}
