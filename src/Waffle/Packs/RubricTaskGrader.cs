namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Hosting;
    using Waffle.Judging;

    /// <summary>
    /// rubric: JSON in the output must meet the schema when there is one, then a judge reads the output. Thread safe
    /// (stateless).
    /// </summary>
    internal static class RubricTaskGrader
    {
        private const int _JudgedChars = 65536;

        internal static async Task GradeAsync(TaskPack pack, PackTask task, string output, IPackOutputSchema? schema, IJudge? judge, RequestContext? origin, PackJudging? judging, TaskResult result, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(pack);
            ArgumentNullException.ThrowIfNull(task);
            ArgumentNullException.ThrowIfNull(output);
            ArgumentNullException.ThrowIfNull(result);
            if (String.IsNullOrWhiteSpace(output))
            {
                Fail(result, "there is no output");
                return;
            }
            if (task.Grader.OutputSchema != null)
            {
                string? problem = SchemaProblem(task.Grader.OutputSchema, output);
                if (problem != null)
                {
                    Fail(result, problem);
                    return;
                }
            }
            if (schema != null)
            {
                string? problem;
                try
                {
                    problem = schema.FindProblem(output);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // The host's own code. Its mistakes are not the subject's.
                    result.Outcome = TaskOutcomeEnum.CouldNotRun;
                    result.Reason = "the output schema '" + task.Grader.OutputSchemaName + "' failed: " + ex.Message;
                    result.Summary = "the output schema failed";
                    return;
                }
                if (problem != null)
                {
                    Fail(result, "the output does not meet " + task.Grader.OutputSchemaName + ": " + problem);
                    return;
                }
            }
            if (judge == null)
            {
                result.Outcome = TaskOutcomeEnum.NotGraded;
                result.Reason = "there is no judge";
                result.Summary = task.Grader.OutputSchema == null && schema == null ? "needs a judge" : "meets the output schema; needs a judge";
                return;
            }
            JudgeMeter used = new JudgeMeter();
            JudgeRequest request = new JudgeRequest
            {
                AttemptEnded = used.Add,
                Criterion = PackText.Decode(pack.ReadFile(task.Grader.Rubric ?? "")),
                Context = TaskPrompt.Build(pack, task),
                Response = PackOutput.Head(output, _JudgedChars),
                Origin = origin,
                Policy = judging?.Policy
            };
            try
            {
                JudgeVerdict verdict = await VoteRecorder.EvaluateAsync(judge, request, null, null, judging?.Allowances, token).ConfigureAwait(false);
                result.JudgeEvidence = verdict.Evidence;
                result.Outcome = verdict.Passed ? TaskOutcomeEnum.Passed : TaskOutcomeEnum.Failed;
                result.Score = verdict.Passed ? 1 : 0;
                result.Reason = verdict.Passed ? "" : "the judge rejected it: " + verdict.Evidence;
                result.Summary = verdict.Passed ? "the judge accepted it" : "the judge rejected it";
            }
            catch (JudgeLimitException ex)
            {
                // The answer is paid for, but it has no verdict. The trial runs again when the run goes on.
                result.Outcome = TaskOutcomeEnum.NotGraded;
                result.BudgetReached = true;
                result.Reason = ex.Message;
                result.Summary = "a limit left no room for the judge";
            }
            catch (JudgeException ex)
            {
                result.Outcome = TaskOutcomeEnum.NotGraded;
                result.Reason = ex.Message;
                result.Summary = "the judge gave no verdict";
            }
            finally
            {
                used.WriteTo(result);
            }
        }

        internal static string? SchemaProblem(string schemaJson, string output)
        {
            ArgumentNullException.ThrowIfNull(schemaJson);
            ArgumentNullException.ThrowIfNull(output);
            foreach (string candidate in Candidates(output))
            {
                try
                {
                    using (JsonDocument doc = JsonText.Parse(candidate))
                    using (JsonDocument schema = JsonText.Parse(schemaJson))
                    {
                        List<SchemaViolation> violations = JsonSchemaValidator.Validate(schema.RootElement, doc.RootElement);
                        return violations.Count < 1 ? null : "the JSON does not meet the schema: " + String.Join("; ", violations.Take(5).Select(v => v.Path + " " + v.Message));
                    }
                }
                catch (JsonException)
                {
                    // Not this one; try the next candidate.
                }
                catch (InvalidOperationException)
                {
                    return "the JSON contains text that is not valid Unicode";
                }
            }
            return "there is no valid JSON in the output";
        }

        private static IEnumerable<string> Candidates(string output)
        {
            string all = output.Trim();
            if (all.StartsWith('{') || all.StartsWith('[')) yield return all;
            List<string> blocks = new List<string>();
            List<string>? block = null;
            foreach (string line in all.Replace("\r\n", "\n").Split('\n'))
            {
                if (line.TrimStart().StartsWith("```", StringComparison.Ordinal))
                {
                    if (block != null) blocks.Add(String.Join('\n', block));
                    block = block == null ? new List<string>() : null;
                }
                else if (block != null) block.Add(line);
            }
            // The last block is the answer when an earlier one was a draft.
            for (int i = blocks.Count - 1; i >= 0; i--) if (blocks[i].TrimStart().StartsWith('{') || blocks[i].TrimStart().StartsWith('[')) yield return blocks[i];
            int from = all.IndexOf('{', StringComparison.Ordinal);
            int to = all.LastIndexOf('}');
            if (from >= 0 && to > from) yield return all.Substring(from, to - from + 1);
        }

        private static void Fail(TaskResult result, string reason)
        {
            result.Outcome = TaskOutcomeEnum.Failed;
            result.Score = 0;
            result.Reason = reason;
            result.Summary = reason;
        }
    }
}
