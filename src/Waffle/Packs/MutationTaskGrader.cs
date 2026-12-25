namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Workspaces;

    /// <summary>
    /// mutation: the tests must pass as they are and fail for every mutant. Thread safe (stateless).
    /// </summary>
    internal static class MutationTaskGrader
    {
        internal static async Task GradeAsync(TaskPack pack, PackTask task, IWorkspace workspace, WorkspaceRestorer files, TaskResult result, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(task);
            ArgumentNullException.ThrowIfNull(files);
            ArgumentNullException.ThrowIfNull(result);
            PackGrader grader = task.Grader;
            await files.WriteFolderAsync(pack, grader.Overlay, token).ConfigureAwait(false);
            PackCommandOutcome? stopped = await PackCommandRunner.RunAllAsync(pack, grader.Commands, workspace, result.Commands, token).ConfigureAwait(false);
            if (stopped != null)
            {
                bool missing = PackCommandRunner.ProgramMissing(stopped, grader.Commands);
                result.Outcome = missing ? TaskOutcomeEnum.CouldNotRun : TaskOutcomeEnum.Failed;
                result.Score = missing ? null : 0;
                result.Reason = "the tests do not pass before any mutant: " + PackCommandRunner.Describe(stopped);
                result.Summary = "tests fail without mutants";
                return;
            }

            foreach (PackMutant mutant in grader.Mutants)
            {
                token.ThrowIfCancellationRequested();
                result.Mutants.Add(await TryAsync(pack, grader, mutant, workspace, files, token).ConfigureAwait(false));
            }
            int killed = result.Mutants.Count(m => m.Killed);
            result.Score = (double)killed / Math.Max(grader.Mutants.Count, 1);
            result.Outcome = grader.Mutants.Count > 0 && killed == grader.Mutants.Count ? TaskOutcomeEnum.Passed : TaskOutcomeEnum.Failed;
            result.Summary = "tests pass; " + killed + " of " + grader.Mutants.Count + " mutants killed";
            if (result.Outcome == TaskOutcomeEnum.Failed)
                result.Reason = "mutants survived: " + String.Join(", ", result.Mutants.Where(m => !m.Killed).Select(m => m.Id + " (" + m.Reason + ")"));
        }

        private static async Task<PackMutantOutcome> TryAsync(TaskPack pack, PackGrader grader, PackMutant mutant, IWorkspace workspace, WorkspaceRestorer files, CancellationToken token)
        {
            PackMutantOutcome ret = new PackMutantOutcome { Id = mutant.Id };
            byte[]? original;
            try
            {
                original = await workspace.ReadAsync(mutant.File, token).ConfigureAwait(false);
            }
            catch (WorkspacePathException ex)
            {
                ret.Reason = ex.Message;
                return ret;
            }
            byte[]? changed = original == null ? null : PackText.ReplaceFirst(original, mutant.Find, mutant.Replace);
            if (original == null || changed == null)
            {
                ret.Reason = original == null ? mutant.File + " is missing" : "the text to change is no longer in " + mutant.File;
                return ret;
            }

            ret.Applied = true;
            List<PackCommandOutcome> runs = new List<PackCommandOutcome>();
            SandboxException? gone = null;
            PackCommandOutcome? stopped;
            try
            {
                await files.WriteAsync(mutant.File, changed, token).ConfigureAwait(false);
                stopped = await PackCommandRunner.RunAllAsync(pack, grader.Commands, workspace, runs, token).ConfigureAwait(false);
            }
            finally
            {
                // Put the file back before the next mutant. If this fails, the restorer tries again and reports it.
                try
                {
                    await workspace.WriteAsync(mutant.File, original, CancellationToken.None).ConfigureAwait(false);
                }
                catch (WorkspaceUnavailableException ex)
                {
                    gone = new WorkspaceUnavailableException("mutant " + mutant.Id + " could not be undone: " + ex.Message, ex);
                }
                catch (WorkspaceUnsupportedException ex)
                {
                    gone = new WorkspaceUnsupportedException("mutant " + mutant.Id + " could not be undone: " + ex.Message, ex);
                }
                catch (SandboxException ex)
                {
                    ret.Reason = "the file could not be restored: " + ex.Message;
                }
            }
            if (gone != null) throw gone;
            if (ret.Reason.Length > 0) throw new SandboxException("Mutant " + mutant.Id + ": " + ret.Reason);
            ret.Killed = stopped != null;
            ret.Reason = stopped == null ? "the tests still pass" : PackCommandRunner.Describe(stopped);
            return ret;
        }
    }
}
