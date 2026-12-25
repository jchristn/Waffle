namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text.Json;
    using Waffle.Cases;
    using Waffle.Graders;
    using Waffle.Judging;
    using Waffle.Reporting;

    /// <summary>
    /// Fills check and judge vote records. Thread safe (stateless).
    /// </summary>
    public static class CheckMapper
    {
        private const int _MaxPositions = 20;

        /// <summary>
        /// A check record from its definition.
        /// </summary>
        /// <param name="check">Check. Not null.</param>
        /// <param name="grader">Grader the check belongs to. Not null.</param>
        /// <returns>Record without a result.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static CheckTelemetry Begin(CheckSpec check, GraderSpec grader)
        {
            ArgumentNullException.ThrowIfNull(check);
            ArgumentNullException.ThrowIfNull(grader);
            CheckTelemetry r = new CheckTelemetry
            {
                CheckId = check.Id,
                Grader = grader.Type,
                Group = check.Group,
                Required = check.Required,
                Definition = JsonSerializer.Serialize(check, TelemetryJson.Context.CheckSpec),
                Expected = Expected(check, grader)
            };
            r.SetMissing(TelemetryMissingEnum.NotApplicable, "group", "expected", "statedConfidence", "answered");
            return r;
        }

        /// <summary>
        /// Fill in the result of a check.
        /// </summary>
        /// <param name="record">Record. Not null.</param>
        /// <param name="result">Result. Not null.</param>
        /// <param name="gradedText">Text that was graded, or null.</param>
        /// <exception cref="ArgumentNullException">Record or result is null.</exception>
        public static void Completed(CheckTelemetry record, CheckResult result, string? gradedText)
        {
            ArgumentNullException.ThrowIfNull(record);
            ArgumentNullException.ThrowIfNull(result);
            record.Outcome = result.Status;
            record.Judged = result.Judged;
            record.Evidence = result.Evidence;
            record.StatedConfidence = result.Confidence;
            record.Answered = result.Answered;
            record.MatchedPositions = Positions(result.Evidence, gradedText);

            // Graders give evidence, not a separate value. For a check that failed the evidence is what was found instead of
            // the expected value; otherwise the graded text itself is the observation.
            record.Observed = result.Status == CheckStatusEnum.Failed && !String.IsNullOrEmpty(result.Evidence) ? result.Evidence : gradedText;
            if (record.Evidence == null) record.SetMissing(TelemetryMissingEnum.NotApplicable, "evidence");
            if (record.MatchedPositions == null) record.SetMissing(TelemetryMissingEnum.NotApplicable, "matchedPositions");
        }

        /// <summary>
        /// A judge vote record.
        /// </summary>
        /// <param name="judge">Judge. Not null.</param>
        /// <param name="request">Request to the judge. Not null.</param>
        /// <param name="prompt">Prompt as sent, or null.</param>
        /// <returns>Record without a verdict.</returns>
        /// <exception cref="ArgumentNullException">Judge or request is null.</exception>
        public static JudgeVoteTelemetry Vote(ReportJudge judge, JudgeRequest request, string? prompt)
        {
            ArgumentNullException.ThrowIfNull(judge);
            ArgumentNullException.ThrowIfNull(request);
            JudgeVoteTelemetry r = new JudgeVoteTelemetry
            {
                JudgeModel = judge.Model,
                JudgeProvider = judge.Provider,
                JudgeKappa = judge.Kappa,
                RubricVersion = request.RubricVersion,
                Rubric = request.Criterion,
                Prompt = prompt
            };
            if (judge.Provider == null) r.SetMissing(TelemetryMissingEnum.NotMeasuredBySubject, "judgeProvider");
            if (judge.Kappa == null) r.SetMissing(TelemetryMissingEnum.NotMeasuredBySubject, "judgeKappa");
            return r;
        }

        /// <summary>
        /// Fill in a verdict.
        /// </summary>
        /// <param name="record">Record. Not null.</param>
        /// <param name="verdict">Verdict. Not null.</param>
        /// <param name="rawReply">Whole reply, or null to use the shortened one in the verdict.</param>
        /// <exception cref="ArgumentNullException">Record or verdict is null.</exception>
        public static void Decided(JudgeVoteTelemetry record, JudgeVerdict verdict, string? rawReply)
        {
            ArgumentNullException.ThrowIfNull(record);
            ArgumentNullException.ThrowIfNull(verdict);
            record.Passed = verdict.Passed;
            record.Evidence = verdict.Evidence;
            record.RawReply = rawReply ?? verdict.Raw;
            Unreported(record);
            record.SetMissing(TelemetryMissingEnum.NotApplicable, "error");
        }

        /// <summary>
        /// Say why a vote without a verdict has none.
        /// </summary>
        /// <param name="record">Vote. Not null.</param>
        /// <exception cref="ArgumentNullException">Record is null.</exception>
        public static void Undecided(JudgeVoteTelemetry record)
        {
            ArgumentNullException.ThrowIfNull(record);
            record.SetMissing(TelemetryMissingEnum.NoResponse, "passed", "evidence");
            Unreported(record);
        }

        // Only Waffle's own judge tells its prompt and reply.
        private static void Unreported(JudgeVoteTelemetry record)
        {
            if (record.Prompt == null) record.SetMissing(TelemetryMissingEnum.NotMeasuredBySubject, "prompt");
            if (record.ParseFailures == null) record.SetMissing(TelemetryMissingEnum.NotMeasuredBySubject, "parseFailures");
            if (record.RawReply == null) record.SetMissing(TelemetryMissingEnum.NotMeasuredBySubject, "rawReply");
        }

        private static string? Expected(CheckSpec c, GraderSpec grader)
        {
            if (c.Criterion != null) return c.Criterion;
            if (c.ExpectedText != null) return c.ExpectedText;
            if (c.Expected != null) return String.Join("\n", c.Expected);
            if (c.ExpectedNumber != null) return c.ExpectedNumber.Value.ToString(CultureInfo.InvariantCulture);
            if (c.Pattern != null) return c.Pattern;
            if (c.Value != null) return c.Value;
            if (c.Values != null) return String.Join("\n", c.Values);
            if (c.Number != null) return c.Number.Value.ToString(CultureInfo.InvariantCulture);
            if (c.Min != null || c.Max != null) return (c.Min?.ToString(CultureInfo.InvariantCulture) ?? "") + ".." + (c.Max?.ToString(CultureInfo.InvariantCulture) ?? "");
            return grader.SchemaJson;
        }

        private static List<TextSpan>? Positions(string? evidence, string? text)
        {
            if (String.IsNullOrEmpty(evidence) || String.IsNullOrEmpty(text)) return null;
            List<TextSpan> ret = new List<TextSpan>();
            for (int at = text.IndexOf(evidence, StringComparison.Ordinal); at >= 0 && ret.Count < _MaxPositions; at = text.IndexOf(evidence, at + evidence.Length, StringComparison.Ordinal))
                ret.Add(new TextSpan { Start = at, Length = evidence.Length });
            return ret.Count > 0 ? ret : null;
        }
    }
}
