namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Execution;

    /// <summary>
    /// Fills case, session and turn records from generated cases. Thread safe (stateless).
    /// </summary>
    public static class CaseMapper
    {
        /// <summary>
        /// A case record.
        /// </summary>
        /// <param name="testCase">Case. Not null.</param>
        /// <param name="reason">Why the case is not applicable, or null when it is.</param>
        /// <param name="trials">Trials to run. Below zero counts as zero.</param>
        /// <param name="generatorMs">Time taken to generate the case, or null when it was not measured.</param>
        /// <returns>Record. Its status is Skipped when the case is not applicable.</returns>
        /// <exception cref="ArgumentNullException">Case is null.</exception>
        public static CaseTelemetry From(CaseInstance testCase, string? reason, int trials, double? generatorMs)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            List<string> prompts = new List<string>();
            List<string> references = new List<string>();
            long tokens = 0;
            foreach (SessionScript s in testCase.Sessions)
            {
                prompts.Add(s.System ?? "");
                tokens += RequestGateway.EstimateTokens(s.System);
                foreach (TurnScript t in s.Turns.SelectMany(TurnPicker.Forms))
                {
                    prompts.Add(t.User);
                    if (s.Turns.Contains(t)) tokens += RequestGateway.EstimateTokens(t.User);
                    references.Add(t.Reference.Text);
                    foreach (ToolCallPlan c in t.Reference.ToolCalls)
                    {
                        references.Add(c.Name);
                        references.Add(c.ArgumentsJson);
                    }
                }
            }
            CaseTelemetry r = new CaseTelemetry
            {
                CaseId = testCase.CaseId,
                Template = testCase.TemplateId,
                Dimension = testCase.Dimension,
                SubDimension = testCase.SubDimension,
                CaseKind = testCase.Kind,
                Variant = testCase.Variant,
                Paraphrase = testCase.ParaphraseIndex,
                Parameters = new Dictionary<string, string>(testCase.Parameters, StringComparer.Ordinal),
                Requirements = testCase.Requires.Select(x => x.ToString()).ToList(),
                Applicable = reason == null,
                ApplicabilityReason = reason,
                Sessions = testCase.Sessions.Count,
                Turns = testCase.Sessions.Sum(s => s.Turns.Count),
                Checks = testCase.Graders.Sum(g => g.Checks.Count),
                Graders = testCase.Graders.Select(g => g.Type).ToList(),
                TrialsPlanned = reason == null ? Guard.AtLeastZero(trials) : 0,
                PromptBytes = prompts.Sum(p => RequestMapper.Bytes(p)),
                PromptTokens = tokens,
                GeneratorMs = Guard.AtLeastZero(generatorMs),
                PromptHash = Hash(prompts),
                ReferenceHash = Hash(references),
                Status = reason == null ? TelemetryStatusEnum.Ok : TelemetryStatusEnum.Skipped
            };
            r.SetMissing(TelemetryMissingEnum.NotApplicable, reason == null ? "applicabilityReason" : "durationMs");
            return r;
        }

        /// <summary>
        /// A session record.
        /// </summary>
        /// <param name="session">Session. Not null.</param>
        /// <param name="index">Zero-based position in the case. Below zero counts as zero.</param>
        /// <param name="tools">Names of the tools on offer, or null for none.</param>
        /// <returns>Record.</returns>
        /// <exception cref="ArgumentNullException">Session is null.</exception>
        public static SessionTelemetry From(SessionScript session, int index, IEnumerable<string>? tools)
        {
            ArgumentNullException.ThrowIfNull(session);
            if (tools != null) tools = Guard.NoNulls(tools, nameof(tools));
            SessionTelemetry r = new SessionTelemetry
            {
                Index = Guard.AtLeastZero(index),
                Turns = session.Turns.Count,
                ToolsOffered = (tools ?? Enumerable.Empty<string>()).ToList(),
                Resumed = false,
                SystemPrompt = session.System,
                SystemPromptBytes = RequestMapper.Bytes(session.System)
            };
            r.SetMissing(TelemetryMissingEnum.NotApplicable, "workspaceId", "workspaceHost", "workspacePath", "systemPrompt");
            return r;
        }

        /// <summary>
        /// A turn record.
        /// </summary>
        /// <param name="user">User message.</param>
        /// <param name="index">Zero-based position in the session. Below zero counts as zero.</param>
        /// <returns>Record.</returns>
        public static TurnTelemetry Turn(string? user, int index)
        {
            return new TurnTelemetry { Index = Guard.AtLeastZero(index), UserText = user ?? "", InputBytes = RequestMapper.Bytes(user), IterationLimitReached = false };
        }

        /// <summary>
        /// Fill in the final answer of a turn.
        /// </summary>
        /// <param name="turn">Record. Not null.</param>
        /// <param name="answer">Final answer.</param>
        /// <exception cref="ArgumentNullException">Turn is null.</exception>
        public static void Answered(TurnTelemetry turn, string? answer)
        {
            ArgumentNullException.ThrowIfNull(turn);
            turn.FinalText = answer ?? "";
            turn.OutputBytes = RequestMapper.Bytes(answer);
        }

        private static string Hash(List<string> texts)
        {
            // The length before each text keeps "ab", "c" apart from "a", "bc".
            StringBuilder sb = new StringBuilder();
            foreach (string t in texts) sb.Append(t.Length).Append(':').Append(t);
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()))).ToLowerInvariant();
        }
    }
}
