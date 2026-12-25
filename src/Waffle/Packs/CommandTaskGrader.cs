namespace Waffle.Packs
{
    using System;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Workspaces;

    /// <summary>
    /// command: every command must exit with its expected code in time. Thread safe (stateless).
    /// </summary>
    internal static class CommandTaskGrader
    {
        internal static async Task GradeAsync(TaskPack pack, PackTask task, IWorkspace workspace, WorkspaceRestorer files, TaskResult result, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(task);
            ArgumentNullException.ThrowIfNull(files);
            ArgumentNullException.ThrowIfNull(result);
            await files.WriteFolderAsync(pack, task.Grader.Overlay, token).ConfigureAwait(false);
            PackCommandOutcome? stopped = await PackCommandRunner.RunAllAsync(pack, task.Grader.Commands, workspace, result.Commands, token).ConfigureAwait(false);
            int passed = result.Commands.Count(c => c.Passed);
            result.Summary = passed + " of " + task.Grader.Commands.Count + " commands passed";
            if (stopped != null && PackCommandRunner.ProgramMissing(stopped, task.Grader.Commands))
            {
                result.Outcome = TaskOutcomeEnum.CouldNotRun;
                result.Reason = PackCommandRunner.Describe(stopped);
                return;
            }
            result.Score = (double)passed / Math.Max(task.Grader.Commands.Count, 1);
            result.Outcome = stopped == null ? TaskOutcomeEnum.Passed : TaskOutcomeEnum.Failed;
            if (stopped != null) result.Reason = PackCommandRunner.Describe(stopped);
        }
    }
}
