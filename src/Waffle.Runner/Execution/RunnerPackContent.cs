namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Packs;

    /// <summary>
    /// Results of task packs without what the model wrote or read: outcomes, scores, counts, tokens and times stay. Thread
    /// safe (stateless).
    /// </summary>
    internal static class RunnerPackContent
    {
        /// <summary>
        /// Copy a trial without its content.
        /// </summary>
        /// <param name="full">Trial. Not null; it is not changed.</param>
        /// <returns>The copy.</returns>
        internal static TaskResult Without(TaskResult full)
        {
            ArgumentNullException.ThrowIfNull(full);
            return new TaskResult
            {
                Pack = full.Pack,
                Task = full.Task,
                Trial = full.Trial,
                Labels = new Dictionary<string, string>(full.Labels, StringComparer.Ordinal),
                Grader = full.Grader,
                Outcome = full.Outcome,
                Score = full.Score,
                TimedOut = full.TimedOut,
                SubjectError = full.SubjectError,
                Commands = full.Commands.Select(c => new PackCommandOutcome { Command = c.Command, ExpectedExitCode = c.ExpectedExitCode, ExitCode = c.ExitCode, Started = c.Started, TimedOut = c.TimedOut, Passed = c.Passed, DurationMs = c.DurationMs }).ToList(),
                Mutants = full.Mutants.Select(m => new PackMutantOutcome { Id = m.Id, Applied = m.Applied, Killed = m.Killed }).ToList(),
                Files = full.Files.Select(f => new PackFileOutcome { Path = f.Path, Matched = f.Matched, ExpectedHash = f.ExpectedHash, ActualHash = f.ActualHash }).ToList(),
                Matched = full.Matched.Select(m => new PackSeededMatch { Id = m.Id }).ToList(),
                Missed = new List<string>(full.Missed),
                FalsePositiveCount = full.FalsePositiveCount,
                FindingCount = full.FindingCount,
                Attempts = full.Attempts,
                InputTokens = full.InputTokens,
                OutputTokens = full.OutputTokens,
                TokensEstimated = full.TokensEstimated,
                SubjectMs = full.SubjectMs,
                GradingMs = full.GradingMs
            };
        }

        /// <summary>
        /// Remove the content from the results of a run.
        /// </summary>
        /// <param name="evaluation">Results. Not null; changed.</param>
        internal static void Remove(PackEvaluation evaluation)
        {
            ArgumentNullException.ThrowIfNull(evaluation);
            foreach (PackTaskSummary task in evaluation.Packs.SelectMany(p => p.Tasks)) task.Trials = task.Trials.Select(Without).ToList();
        }
    }
}
