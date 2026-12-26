namespace Waffle.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Configuration;
    using Waffle.Reporting;

    /// <summary>
    /// Finds the settings that differ between two reports. A report from before 0.2.0 is compared by what it recorded.
    /// </summary>
    internal static class SettingComparer
    {
        private const string _JudgeModel = "judgeModel";

        // 0.1.0 let these be set and did not record them.
        private static readonly HashSet<string> _NotRecorded = new HashSet<string>(StringComparer.Ordinal)
        {
            "maxRetries", "retryBaseDelayMs", "stopAfterIdenticalErrors", "requestsPerMinute", "maxVariantsPerTemplate", "limits.maxTokens", "limits.maxCostUsd", "limits.maxRequests", "limits.includeJudge"
        };

        internal static List<SettingDifference> Compare(EvaluationReport baseline, EvaluationReport candidate)
        {
            ArgumentNullException.ThrowIfNull(baseline);
            ArgumentNullException.ThrowIfNull(candidate);
            List<ResolvedSettingInfo> a = Rows(baseline);
            List<ResolvedSettingInfo> b = Rows(candidate);
            bool old = baseline.ResolvedSettings == null || candidate.ResolvedSettings == null;
            // Without a judge there is no judging to compare; the judge model below says that one had none.
            bool judged = Judges(baseline) != null && Judges(candidate) != null;
            Dictionary<string, CaseResult> templates = new Dictionary<string, CaseResult>(StringComparer.Ordinal);
            Dictionary<string, CaseResult> subs = new Dictionary<string, CaseResult>(StringComparer.Ordinal);
            foreach (CaseResult c in baseline.Cases.Concat(candidate.Cases))
            {
                templates.TryAdd(c.Template, c);
                subs.TryAdd(c.SubDimension, c);
            }

            List<SettingDifference> ret = new List<SettingDifference>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ResolvedSettingInfo row in a.Concat(b))
            {
                if (!seen.Add(row.Where() + "|" + row.Setting)) continue;
                RunSettingDescriptor? d = RunSettingCatalog.Find(row.Setting);
                RunStepEnum step;
                if (d == null || !Enum.TryParse(row.Step, true, out step)) continue;
                if (old && _NotRecorded.Contains(row.Setting)) continue;
                if (step == RunStepEnum.Judging && !judged) continue;
                string? before = Value(a, d, step, row, templates, subs);
                string? after = Value(b, d, step, row, templates, subs);
                if (String.Equals(before, after, StringComparison.Ordinal)) continue;
                ret.Add(new SettingDifference { Step = row.Step, Scope = row.Scope, Name = row.Name, Setting = row.Setting, Baseline = before, Candidate = after, AffectsResults = d.AffectsResults });
            }
            string? judgeBefore = Judges(baseline);
            string? judgeAfter = Judges(candidate);
            if (!String.Equals(judgeBefore, judgeAfter, StringComparison.Ordinal))
                ret.Add(new SettingDifference { Step = "judging", Setting = _JudgeModel, Baseline = judgeBefore, Candidate = judgeAfter });
            return ret;
        }

        internal static List<ReportMessage> Warnings(List<SettingDifference> differences)
        {
            ArgumentNullException.ThrowIfNull(differences);
            List<ReportMessage> ret = new List<ReportMessage>();
            Warn(ret, differences, "sampling", d => d.Step != "judging" && Group(d) == "Sampling" && d.Setting != "samplingSeed");
            Warn(ret, differences, "tool", d => Group(d) == "Tools");
            Warn(ret, differences, "judging", d => d.Step == "judging" && d.AffectsResults && d.Setting != "streaming");
            Warn(ret, differences, "streaming", d => d.Setting == "streaming");
            return ret;
        }

        private static void Warn(List<ReportMessage> warnings, List<SettingDifference> differences, string kind, Func<SettingDifference, bool> where)
        {
            List<SettingDifference> found = differences.Where(where).ToList();
            if (found.Count < 1) return;
            List<string> shown = found.Take(5).Select(d => Name(d) + " " + (d.Baseline ?? "not set") + " and " + (d.Candidate ?? "not set")).ToList();
            // The same without words, for other languages.
            List<string> values = found.Take(5).Select(d => Name(d) + ": " + (d.Baseline ?? "-") + " / " + (d.Candidate ?? "-")).ToList();
            if (found.Count > shown.Count)
            {
                string left = (found.Count - shown.Count).ToString(CultureInfo.InvariantCulture);
                shown.Add(left + " more");
                values.Add("+" + left);
            }
            ReportMessage message = new ReportMessage(ReportMessageCodes.CompareSettings, "The reports use different " + kind + " settings (" + String.Join("; ", shown) + "), which can change scores on their own.");
            message.Parameters["kind"] = kind;
            message.Parameters["settings"] = String.Join("; ", values);
            warnings.Add(message);
        }

        private static string Name(SettingDifference d)
        {
            return (String.IsNullOrEmpty(d.Scope) ? "" : d.Scope + " " + d.Name + " ") + d.Setting;
        }

        private static string? Group(SettingDifference d)
        {
            return RunSettingCatalog.Find(d.Setting)?.Group;
        }

        // A scope that one report does not list has the value of the next wider scope there.
        private static string? Value(List<ResolvedSettingInfo> rows, RunSettingDescriptor d, RunStepEnum step, ResolvedSettingInfo at, Dictionary<string, CaseResult> templates, Dictionary<string, CaseResult> subs)
        {
            string? dimension = null;
            string? sub = null;
            string? template = null;
            CaseResult? c;
            if (at.Scope == ResolvedSettingTable.ScopeName(SettingScopeEnum.Dimension)) dimension = at.Name;
            else if (at.Scope == ResolvedSettingTable.ScopeName(SettingScopeEnum.SubDimension))
            {
                sub = at.Name;
                if (sub != null && subs.TryGetValue(sub, out c)) dimension = c.Dimension;
            }
            else if (at.Scope == ResolvedSettingTable.ScopeName(SettingScopeEnum.Template))
            {
                template = at.Name;
                if (template != null && templates.TryGetValue(template, out c))
                {
                    sub = c.SubDimension;
                    dimension = c.Dimension;
                }
            }
            ResolvedSettingInfo? row = ResolvedSettingTable.Find(rows, step, d.Name, dimension, sub, template);
            if (row != null) return row.Value;
            object? usual = BuiltInDefaults.Value(d, step);
            return usual == null ? null : RunSettingDescriptor.Format(usual);
        }

        private static string? Judges(EvaluationReport report)
        {
            if (report.Judges != null && report.Judges.Count > 0)
                return String.Join(", ", report.Judges.Select(j => (j.Name == null ? "" : j.Name + ": ") + j.Model).OrderBy(j => j, StringComparer.Ordinal));
            return report.Judge?.Model;
        }

        private static List<ResolvedSettingInfo> Rows(EvaluationReport report)
        {
            SettingsInfo s = report.Settings;
            List<ResolvedSettingInfo> rows;
            if (report.ResolvedSettings != null)
            {
                // The seed of a run that drew one is only in the settings.
                rows = report.ResolvedSettings.Where(r => r.Setting != "seed").ToList();
                rows.Add(Row("seed", s.Seed));
                return rows;
            }
            rows = new List<ResolvedSettingInfo>
            {
                Row("seed", s.Seed),
                Row("trials", s.Trials),
                Row("variants", s.MinCasesPerDimension == null ? s.Variants : null),
                Row("maxContextTokens", s.MaxContextTokens),
                Row("maxToolIterations", s.MaxToolIterations),
                Row("maxErrorRate", s.MaxErrorRate),
                Row("concurrency", s.Concurrency),
                Row("temperature", report.Subject.Sampling.Temperature),
                Row("topP", report.Subject.Sampling.TopP),
                Row("maxTokens", report.Subject.Sampling.MaxTokens),
                Row("reasoningEffort", String.IsNullOrWhiteSpace(report.Subject.Sampling.ReasoningEffort) ? null : report.Subject.Sampling.ReasoningEffort),
                Row("samplingSeed", report.Subject.Sampling.Seed),
                Row("streaming", s.Streaming ?? "off")
            };
            if (s.MinCasesPerDimension != null) rows.Add(Row("minCases", s.MinCasesPerDimension));
            if (s.MinCasesPerSubDimension != null) rows.Add(Row("minCasesPerSubDimension", s.MinCasesPerSubDimension));
            if (report.Subject.Tools == "off") rows.Add(Row("toolMode", "off"));
            return rows;
        }

        private static ResolvedSettingInfo Row(string setting, object? value)
        {
            return new ResolvedSettingInfo { Setting = setting, Value = value == null ? null : RunSettingDescriptor.Format(value) };
        }
    }
}
