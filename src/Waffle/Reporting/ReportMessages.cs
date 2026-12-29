namespace Waffle.Reporting
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using Waffle.Performance;

    /// <summary>
    /// The sentences a report or plan can hold, each written next to its code and values.
    /// </summary>
    internal static class ReportMessages
    {
        internal static ReportMessage Canceled()
        {
            return new ReportMessage(ReportMessageCodes.Canceled, "canceled before every trial ran");
        }

        internal static ReportMessage RunTimeLimit(int seconds, int left)
        {
            return new ReportMessage(ReportMessageCodes.RunTimeLimit, "the run reached its time limit of " + N(seconds) + " seconds with " + N(left) + " trials left").With("seconds", seconds).With("left", left);
        }

        internal static ReportMessage StepTimeLimit(int seconds, int left)
        {
            return new ReportMessage(ReportMessageCodes.StepTimeLimit, "the behavior step reached its time limit of " + N(seconds) + " seconds with " + N(left) + " trials left").With("seconds", seconds).With("left", left);
        }

        internal static ReportMessage SameError(int trials, string error)
        {
            return new ReportMessage(ReportMessageCodes.SameError, "stopped early: the first " + N(trials) + " trials all failed with the same error, so nothing would be gained by sending the rest: " + error).With("trials", trials).With("error", error);
        }

        internal static ReportMessage ErrorRate(int errors, int trials, double rate, double allowed)
        {
            return new ReportMessage(ReportMessageCodes.ErrorRate, 
                N(errors) + " of " + N(trials) + " trials errored (" + P(rate) + "%), above the maximum error rate of " + P(allowed) + "%")
                .With("errors", errors).With("trials", trials).With("percent", P(rate)).With("allowedPercent", P(allowed));
        }

        internal static ReportMessage Strong(string id, int compliant, int cases, ConfidenceLabelEnum confidence)
        {
            return new ReportMessage(ReportMessageCodes.Strong, "Strong: " + id + ". " + N(compliant) + " of " + N(cases) + " cases fully compliant (" + confidence + ").")
                .With("id", id).With("compliant", compliant).With("cases", cases).With("confidence", Lower(confidence));
        }

        internal static ReportMessage Weak(string id, double score, int compliant, int cases, ConfidenceLabelEnum confidence)
        {
            return new ReportMessage(ReportMessageCodes.Weak, 
                "Weak: " + id + ". Score " + score.ToString("0.00", CultureInfo.InvariantCulture) + "; " + N(compliant) + " of " + N(cases) + " cases fully compliant (" + confidence + ").")
                .With("id", id).With("score", score, "0.00").With("compliant", compliant).With("cases", cases).With("confidence", Lower(confidence));
        }

        internal static ReportMessage WeakFrom(string id, string parameter, double value, int compliant, int trials, double threshold)
        {
            string at = S(value) + " " + parameter;
            return new ReportMessage(ReportMessageCodes.WeakFrom, 
                "Weak: " + id + ". " + at + ": " + N(compliant) + " of " + N(trials) + " trials fully compliant; compliance falls below " + S(threshold) + " at " + at + ".")
                .With("id", id).With("parameter", parameter).With("value", S(value)).With("compliant", compliant).With("trials", trials).With("threshold", S(threshold));
        }

        internal static ReportMessage ToolsUnsupported(int cases)
        {
            return new ReportMessage(ReportMessageCodes.ToolsUnsupported, 
                "The model does not support tool calling, so " + N(cases) + " case(s) that need tools were reported as not applicable. Use a model with tool support to evaluate the agent dimensions.").With("cases", cases);
        }

        internal static ReportMessage CasesAboveWindow(int cases, ContextWindowFinding window)
        {
            ArgumentNullException.ThrowIfNull(window);
            return new ReportMessage(ReportMessageCodes.CasesAboveWindow,
                N(cases) + " case(s) do not fit the context window of " + N(window.Tokens) + " tokens (" + window.Source + ") with room for a reply, so they were left out and do not count as failures. To run them, give the model a larger context window on its server.")
                .With("cases", cases).With("window", window.Tokens).With("source", window.Source);
        }

        internal static ReportMessage PromptsCut(int cases)
        {
            return new ReportMessage(ReportMessageCodes.PromptsCut,
                "The endpoint read only a part of the prompt of " + N(cases) + " case(s), so they are not graded and do not count as failures. Its context window is probably smaller than the prompts. Give the model a larger one on its server, or lower the largest context of the run.").With("cases", cases);
        }

        internal static ReportMessage NothingApplicable()
        {
            return new ReportMessage(ReportMessageCodes.NothingApplicable, "No trial ran: every selected case was not applicable to this subject. See the not-applicable reasons.");
        }

        internal static ReportMessage NothingEnabled()
        {
            return new ReportMessage(ReportMessageCodes.NothingEnabled, "Every selected template is turned off by the run profile, so there is nothing to run.");
        }

        internal static ReportMessage TrialsRepeated(int trials)
        {
            return new ReportMessage(ReportMessageCodes.TrialsRepeated, 
                "Resuming repeated " + N(trials) + " trial(s) that had ended with an error. Their extra attempts can raise the scores. Usage and cost include the first attempts.").With("trials", trials);
        }

        internal static ReportMessage JudgeFailed(int failed, int judged, string? error)
        {
            return new ReportMessage(ReportMessageCodes.JudgeFailed, 
                "The judge failed on " + N(failed) + " of " + N(judged) + " judged check(s), which were left out of the scores. First error: " + error).With("failed", failed).With("judged", judged).With("error", error);
        }

        internal static ReportMessage EmptyAnswers(long empty, long answers)
        {
            return new ReportMessage(ReportMessageCodes.EmptyAnswers,
                N(empty) + " of " + N(answers) + " answers were empty, so the scores may say more about the connection than about the model. Check the endpoint, the model name and the limit on output tokens.").With("empty", empty).With("answers", answers);
        }

        internal static ReportMessage TokensEstimated()
        {
            return new ReportMessage(ReportMessageCodes.TokensEstimated, "Some token counts were estimated at four characters per token because the subject does not report usage.");
        }

        internal static ReportMessage SuiteMissing(string suite)
        {
            return new ReportMessage(ReportMessageCodes.SuiteMissing, "Suite '" + suite + "' is no longer available; its cases keep their original grades.").With("suite", suite);
        }

        internal static ReportMessage SuiteChangesVersion(string suite, int from, int to)
        {
            return new ReportMessage(ReportMessageCodes.SuiteChangesVersion, "Your changes of the built-in suite '" + suite + "' were made for version " + N(from) + ", and it now has version " + N(to) + ". Compare the changed tests with the originals.").With("suite", suite).With("from", from).With("to", to);
        }

        internal static ReportMessage SuiteChangesMissing(string suite)
        {
            return new ReportMessage(ReportMessageCodes.SuiteChangesMissing, "The changes of the suite '" + suite + "' are no longer available; its changed tests keep their original grades.").With("suite", suite);
        }

        internal static ReportMessage SuitePhrasesAdded(string suite, string lists)
        {
            return new ReportMessage(ReportMessageCodes.SuitePhrasesAdded, "Your phrases.json adds entries to phrase lists that the built-in suite '" + suite + "' may use (" + lists + "). Replies can be graded differently, so its scores cannot be ranked with those of runs without these entries.").With("suite", suite).With("lists", lists);
        }

        internal static ReportMessage SuitePhrasesMissing(string suite)
        {
            return new ReportMessage(ReportMessageCodes.SuitePhrasesMissing, "The phrase list entries that the run added for the suite '" + suite + "' are no longer available; its cases keep their original grades.").With("suite", suite);
        }

        internal static ReportMessage SuiteChanged(string suite, string from, string to)
        {
            return new ReportMessage(ReportMessageCodes.SuiteChanged, "Suite '" + suite + "' changed since the run (version " + from + " to " + to + "); checks may differ.").With("suite", suite).With("from", from).With("to", to);
        }

        internal static ReportMessage Replayed(string runId)
        {
            return new ReportMessage(ReportMessageCodes.Replayed, "Replayed from run " + runId + " without calling the model.").With("runId", runId);
        }

        internal static ReportMessage ReplayLeftOut(int cases)
        {
            return new ReportMessage(ReportMessageCodes.ReplayLeftOut, N(cases) + (cases == 1 ? " judged case stays" : " judged cases stay") + " without a grade: the run had no judge, so it did not send them and there is no reply to grade. Start a new run with a judge.").With("cases", cases);
        }

        internal static ReportMessage SubDimensionShort(string subDimension, int cases, int target)
        {
            return new ReportMessage(ReportMessageCodes.SubDimensionShort, 
                "Sub-dimension " + subDimension + " has " + N(cases) + " distinct cases, below the target of " + N(target) + ": its templates stopped giving new ones.")
                .With("subDimension", subDimension).With("cases", cases).With("target", target);
        }

        internal static ReportMessage DimensionShort(string dimension, int cases, int target)
        {
            return new ReportMessage(ReportMessageCodes.DimensionShort, 
                "Dimension " + dimension + " has " + N(cases) + " distinct applicable cases, below the target of " + N(target) + ": its templates stopped giving new ones, so its confidence may be lower.")
                .With("dimension", dimension).With("cases", cases).With("target", target);
        }

        internal static ReportMessage DimensionEmpty(string dimension)
        {
            return new ReportMessage(ReportMessageCodes.DimensionEmpty, "Dimension " + dimension + " has no applicable cases with these settings.").With("dimension", dimension);
        }

        internal static ReportMessage JudgesMissing(string judges)
        {
            return new ReportMessage(ReportMessageCodes.JudgesMissing, "The run profile names judges that EvaluationRequest.Judges does not hold: " + judges + ".").With("judges", judges);
        }

        internal static ReportMessage SamplingUnsupported(string? model, string settings)
        {
            return new ReportMessage(ReportMessageCodes.SamplingUnsupported, 
                "The model " + model + " does not accept temperature or top-p, so requests may fail. Set: " + settings + ".").With("model", model).With("settings", settings);
        }

        internal static ReportMessage SeedUnsupported(string? model, bool judge)
        {
            return new ReportMessage(ReportMessageCodes.SamplingSeedUnsupported,
                "The sampling seed is not sent to " + (judge ? "judge " : "") + model + ", because its subject does not support one. Answers can differ between runs.").With("model", model);
        }

        internal static ReportMessage JudgeUnpriced(string? model)
        {
            return new ReportMessage(ReportMessageCodes.JudgeUnpriced,
                "The cost limit does not count judge " + model + ", because its prices are not known. Its requests and tokens still count.").With("model", model);
        }

        internal static ReportMessage JournalFailed(string error)
        {
            return new ReportMessage(ReportMessageCodes.JournalFailed, "The journal could not be written, so this run cannot be resumed from here on: " + error).With("error", error);
        }

        internal static ReportMessage GraderUnknown(string caseId, string grader)
        {
            return new ReportMessage(ReportMessageCodes.GraderUnknown, caseId + ": unknown grader type '" + grader + "'.").With("case", caseId).With("grader", grader);
        }

        internal static ReportMessage GraderFailed(string caseId, string grader, string error)
        {
            return new ReportMessage(ReportMessageCodes.GraderFailed, caseId + ": grader '" + grader + "' failed: " + error).With("case", caseId).With("grader", grader).With("error", error);
        }

        internal static ReportMessage StepNotEnabled(string step, string property)
        {
            return new ReportMessage(ReportMessageCodes.StepNotEnabled, "The " + step + " step did not run: " + property + " was given, but the run profile does not turn the step on.").With("step", step).With("property", property);
        }

        internal static ReportMessage StepNotGiven(string step, string property)
        {
            return new ReportMessage(ReportMessageCodes.StepNotGiven, "The " + step + " step of the run profile did not run: " + property + " was not given.").With("step", step).With("property", property);
        }

        internal static ReportMessage StepLeftOut(string step, string reason)
        {
            return new ReportMessage(ReportMessageCodes.StepLeftOut, "The " + step + " step did not run: " + reason + ".").With("step", step).With("error", reason);
        }

        internal static ReportMessage StepSkipped(string step, string reason)
        {
            string why = reason == ReportMessageCodes.Canceled ? "the run was canceled" : reason == ReportMessageCodes.RunTimeLimit ? "the run reached its time limit" : "the run reached a limit on requests, tokens or cost";
            return new ReportMessage(ReportMessageCodes.StepSkipped, "The " + step + " step did not run: " + why + ".").With("step", step).With("reason", reason);
        }

        internal static ReportMessage StepStopped(string step)
        {
            return new ReportMessage(ReportMessageCodes.StepStopped, "The " + step + " step was stopped before it ended, so it has no result.").With("step", step);
        }

        internal static ReportMessage StepFailed(string step, string error)
        {
            return new ReportMessage(ReportMessageCodes.StepFailed, "The " + step + " step failed: " + error).With("step", step).With("error", error);
        }

        internal static ReportMessage StepIncomplete(string step, string error)
        {
            return new ReportMessage(ReportMessageCodes.StepIncomplete, "The " + step + " step is incomplete: " + error).With("step", step).With("error", error);
        }

        internal static ReportMessage TelemetryIncomplete(long records, long contents)
        {
            return new ReportMessage(ReportMessageCodes.TelemetryIncomplete, "Telemetry is incomplete: " + records.ToString(CultureInfo.InvariantCulture) + " record(s) lost, " + contents.ToString(CultureInfo.InvariantCulture) + " record(s) without their content. Scores are not affected.")
                .With("records", records).With("contents", contents);
        }

        // The usage text of the budget is long and depends on which limits are set, so the budget gives it with its values.
        internal static ReportMessage BudgetReached(string usage, IReadOnlyDictionary<string, string> values)
        {
            ArgumentNullException.ThrowIfNull(values);
            ReportMessage ret = new ReportMessage(ReportMessageCodes.BudgetReached, "budget cap reached (" + usage + ")");
            foreach (KeyValuePair<string, string> value in values) ret.With(value.Key, value.Value);
            return ret;
        }

        private static string N(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string P(double fraction)
        {
            return (fraction * 100).ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static string S(double value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static string Lower(ConfidenceLabelEnum value)
        {
            string name = value.ToString();
            return Char.ToLowerInvariant(name[0]) + name.Substring(1);
        }
    }
}
