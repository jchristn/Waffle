namespace Waffle.Provenance
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Configuration;
    using Waffle.Hashing;
    using Waffle.Reporting;

    /// <summary>
    /// FNV-1a 64 hash of everything that determines a run's cases and grading: settings, selection, subject,
    /// sampling and suite hashes. Thread safe (stateless).
    /// </summary>
    public static class ConfigurationHash
    {
        private static readonly HashSet<string> _Unhashed = new HashSet<string>(StringComparer.Ordinal) { "samplingSeed", "maxVariantsPerTemplate" };

        private static readonly HashSet<string> _Covered = new HashSet<string>(StringComparer.Ordinal)
        {
            "seed", "trials", "variants", "minCases", "minCasesPerSubDimension", "maxVariantsPerTemplate", "maxContextTokens", "maxToolIterations", "toolMode",
            "temperature", "topP", "maxTokens", "reasoningEffort", "samplingSeed"
        };

        /// <summary>
        /// Compute the hash.
        /// </summary>
        /// <param name="report">Report with settings, selection, subject and suites filled in.</param>
        /// <returns>16 hex characters.</returns>
        public static string Compute(EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(report);
            return Fnv1a.Hex64(Text(report));
        }

        private static string Text(EvaluationReport report)
        {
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
            foreach (string line in SettingLines(report)) sb.Append(line).Append('\n');
            return sb.ToString();
        }

        // Settings that change results and that the older lines do not cover: base values that differ from the default, and scoped
        // values that differ from the wider scope. A run without such settings has none, so its hash is the same as in 0.1.0.
        // samplingSeed and maxVariantsPerTemplate for the whole run were never part of the hash; ResumeLines covers them.
        private static List<string> SettingLines(EvaluationReport report)
        {
            List<string> ret = new List<string>();
            foreach (ResolvedSettingInfo row in report.ResolvedSettings ?? new List<ResolvedSettingInfo>())
            {
                if (String.IsNullOrEmpty(row.Scope) && row.Step == "behavior" && _Covered.Contains(row.Setting)) continue;
                if (Changes(row)) ret.Add(Line(row));
            }
            foreach (ReportJudge judge in (report.Judges ?? new List<ReportJudge>()).Where(j => j.Name != null).OrderBy(j => j.Name, StringComparer.Ordinal))
                ret.Add("judge." + judge.Name + "=" + judge.Model);
            return ret;
        }

        /// <summary>
        /// The lines behind the hash, plus the settings that change results without being part of it.
        /// </summary>
        /// <param name="report">Report with settings, subject, selection, suites and resolved settings filled in. Not
        /// null.</param>
        /// <returns>name=value lines.</returns>
        public static List<string> ResumeLines(EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(report);
            List<string> ret = Text(report).Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
            foreach (ResolvedSettingInfo row in report.ResolvedSettings ?? new List<ResolvedSettingInfo>())
                if (String.IsNullOrEmpty(row.Scope) && row.Step == "behavior" && _Unhashed.Contains(row.Setting) && Changes(row)) ret.Add(Line(row));
            return ret;
        }

        private static bool Changes(ResolvedSettingInfo row)
        {
            RunSettingDescriptor? d = RunSettingCatalog.Find(row.Setting);
            return d != null && d.AffectsResults && !String.Equals(row.Value, row.Replaces, StringComparison.Ordinal);
        }

        private static string Line(ResolvedSettingInfo row)
        {
            return row.Step + (String.IsNullOrEmpty(row.Scope) ? "" : "." + row.Scope + " " + row.Name) + "." + row.Setting + "=" + (row.Value ?? "");
        }

        private static string Fmt(double? v)
        {
            return v == null ? "" : v.Value.ToString("R", CultureInfo.InvariantCulture);
        }
    }
}
