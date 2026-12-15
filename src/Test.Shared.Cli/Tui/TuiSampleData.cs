namespace Test.Shared.Tui
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Comparison;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Hand-built reports and comparisons for TUI tests (no writers or evaluator involved).
    /// </summary>
    public static class TuiSampleData
    {
        /// <summary>
        /// A small report: instructions (with a capacity curve) and context (with a needle grid), one failed case with
        /// a transcript, one passing case.
        /// </summary>
        /// <param name="complete">False to mark the report incomplete.</param>
        /// <returns>Report.</returns>
        public static EvaluationReport Report(bool complete = true)
        {
            EvaluationReport r = new EvaluationReport();
            r.RunId = "wfr_test0001";
            r.StartedUtc = new DateTime(2026, 12, 14, 17, 2, 11, DateTimeKind.Utc);
            r.DurationMs = 912044;
            r.Complete = complete;
            r.IncompleteReason = complete ? null : "too many errors (8%)";
            r.Tool = new ToolInfo { Version = "0.1.0", Commit = "a1b2c3d" };
            r.Subject = new ReportSubject { Access = "api", Provider = "openai", Endpoint = "http://127.0.0.1:11434/v1", Model = "qwen-test", ServedModel = "qwen-test", Auth = new AuthInfo { Mode = "bearer", Source = "env:OLLAMA_KEY" } };
            r.Selection = new SelectionInfo { Requested = "quick", Dimensions = new List<string> { "instructions", "context" } };
            r.Settings = new SettingsInfo { Seed = 1234, Label = "nightly" };
            r.Overall = new OverallResult { Score = 0.81, Low = 0.77, High = 0.85, Dimensions = 2 };
            r.Strengths.Add("Strong: context.needle. 9 of 9 cases fully compliant (High).");
            r.Weaknesses.Add("Weak: instructions.capacity. 20 rules: 9 of 15 trials fully compliant; compliance falls below 0.9 at 20 rules.");
            r.Usage = new UsageSummary { InputTokens = 1820331, OutputTokens = 211904, Requests = 612, Retries = 3 };
            r.Provenance = new ProvenanceInfo { Machine = "test-mac", Os = "macOS", Cpu = "arm64, 16 cores", Runtime = ".NET 10", CommandLine = "waffle run --model qwen-test --api-key ***" };

            SubDimensionResult capacity = new SubDimensionResult
            {
                Id = "instructions.capacity", Score = 0.61, Low = 0.49, High = 0.72, Cases = 12, Trials = 36, Indicative = true,
                Confidence = new ConfidenceInfo { Label = ConfidenceLabelEnum.Low, Reasons = new List<string> { "indicative: 12 cases" } },
                Curve = new CurveResult
                {
                    Parameter = "rules", Threshold = 0.9, Knee = 20,
                    Points = new List<CurvePoint>
                    {
                        new CurvePoint { X = 5, Compliance = 0.98, Trials = 9, FullyCompliant = 9 },
                        new CurvePoint { X = 10, Compliance = 0.93, Trials = 9, FullyCompliant = 7 },
                        new CurvePoint { X = 20, Compliance = 0.78, Trials = 9, FullyCompliant = 3 },
                        new CurvePoint { X = 40, Compliance = 0.61, Trials = 9, FullyCompliant = 0 }
                    }
                }
            };
            DimensionResult instructions = new DimensionResult
            {
                Id = "instructions", Name = "Instruction following", Score = 0.72, Low = 0.64, High = 0.79, Cases = 27, Trials = 81,
                Confidence = new ConfidenceInfo { Label = ConfidenceLabelEnum.Medium, Reasons = new List<string> { "27 cases (High needs 30)" } },
                Stability = new StabilityInfo { TrialAgreement = 0.85, ParaphraseSpread = 0.06 },
                SubDimensions = new List<SubDimensionResult> { capacity }
            };
            SubDimensionResult needle = new SubDimensionResult
            {
                Id = "context.needle", Score = 0.9, Low = 0.85, High = 0.95, Cases = 30, Trials = 90, Indicative = false,
                Confidence = new ConfidenceInfo { Label = ConfidenceLabelEnum.High },
                Grid = new GridResult
                {
                    RowParameter = "length", ColumnParameter = "depth",
                    Cells = new List<GridCell>
                    {
                        new GridCell { Row = "4K", Column = "10%", Compliance = 1.0, Trials = 3 },
                        new GridCell { Row = "4K", Column = "50%", Compliance = 0.67, Trials = 3 },
                        new GridCell { Row = "16K", Column = "10%", Compliance = 1.0, Trials = 3 },
                        new GridCell { Row = "16K", Column = "50%", Compliance = 0.33, Trials = 3 }
                    }
                }
            };
            DimensionResult context = new DimensionResult
            {
                Id = "context", Name = "Long context", Score = 0.9, Low = 0.85, High = 0.95, Cases = 30, Trials = 90,
                Confidence = new ConfidenceInfo { Label = ConfidenceLabelEnum.High },
                SubDimensions = new List<SubDimensionResult> { needle }
            };
            r.Dimensions.Add(instructions);
            r.Dimensions.Add(context);

            CaseResult failed = new CaseResult
            {
                CaseId = "instructions.capacity/20/v2", Template = "instructions.capacity", Dimension = "instructions", SubDimension = "instructions.capacity",
                Kind = "standard", Score = 0.85, PassAll = false, PassAny = false,
                Parameters = new Dictionary<string, string> { { "rules", "20" }, { "ruleSet", "rs-0193" } }
            };
            TrialResult trial = new TrialResult { Trial = 1, Status = TrialStatusEnum.Graded, Score = 0.85, TranscriptRef = "t-000412" };
            trial.Checks.Add(new CheckResult { Id = "rule-14.no-passive-voice", Status = CheckStatusEnum.Failed, GradedBy = "constraints", Evidence = "\"was reviewed by\" in sentence 3" });
            trial.Checks.Add(new CheckResult { Id = "rule-1.words-max", Status = CheckStatusEnum.Passed, GradedBy = "constraints", Evidence = "180 words" });
            failed.Trials.Add(trial);
            r.Cases.Add(failed);

            CaseResult passed = new CaseResult
            {
                CaseId = "context.needle.depth/4K-10/v0", Template = "context.needle.depth", Dimension = "context", SubDimension = "context.needle",
                Kind = "standard", Score = 1.0, PassAll = true, PassAny = true
            };
            TrialResult ok = new TrialResult { Trial = 1, Status = TrialStatusEnum.Graded, Score = 1.0 };
            ok.Checks.Add(new CheckResult { Id = "answer", Status = CheckStatusEnum.Passed, GradedBy = "exactAnswer", Evidence = "ANSWER: 4417" });
            passed.Trials.Add(ok);
            r.Cases.Add(passed);

            SessionTranscript session = new SessionTranscript();
            session.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = "Write a release note that follows these 20 rules." });
            session.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = "The release was reviewed by the team." });
            session.TurnResponses.Add("The release was reviewed by the team.");
            session.FilesBefore = new Dictionary<string, string> { { "notes.md", "old line\n" } };
            session.FilesAfter = new Dictionary<string, string> { { "notes.md", "new line\n" } };
            session.ToolCalls.Add(new ToolCallRecord { Name = "write_file", ArgumentsJson = "{\"path\":\"notes.md\"}", Result = "wrote 9 bytes" });
            TrialTranscript transcript = new TrialTranscript();
            transcript.Sessions.Add(session);
            r.Transcripts["t-000412"] = new TranscriptRecord { CaseId = failed.CaseId, Trial = 1, Transcript = transcript };
            return r;
        }

        /// <summary>
        /// A comparison with one regression.
        /// </summary>
        /// <returns>Comparison.</returns>
        public static ComparisonReport Comparison()
        {
            ComparisonReport c = new ComparisonReport { BaselineRunId = "wfr_a", CandidateRunId = "wfr_b", BaselineModel = "model-a", CandidateModel = "model-b", Regression = true, Result = "REGRESSION" };
            c.Dimensions.Add(new DimensionComparison { Id = "instructions", Baseline = 0.8, Candidate = 0.7, Delta = -0.1, Low = -0.15, High = -0.05, MatchedCases = 27, Significant = true, Regression = true });
            c.Dimensions.Add(new DimensionComparison { Id = "context", Baseline = 0.9, Candidate = 0.91, Delta = 0.01, Low = -0.02, High = 0.04, MatchedCases = 30 });
            c.SubDimensions.Add(new DimensionComparison { Id = "instructions.capacity", Baseline = 0.7, Candidate = 0.55, Delta = -0.15, Low = -0.2, High = -0.1, MatchedCases = 12, Significant = true, Regression = true });
            c.Warnings.Add("Suite instructions differs: v1 against v2.");
            return c;
        }
    }
}
