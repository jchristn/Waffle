namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;
    using Waffle.Subjects;

    /// <summary>
    /// Does the work of a runner. The runner has already applied the local policy. Implementations are thread safe.
    /// </summary>
    public interface IRunnerExecutor
    {
        /// <summary>
        /// Capability flags of this executor, from RunnerCapabilities. The runner removes those that the policy denies.
        /// </summary>
        IReadOnlyCollection<string> Capabilities { get; }

        /// <summary>
        /// Run an attempt. With the resume capability, an attempt above 1 continues from the journal in the work folder and
        /// writes no record twice.
        /// </summary>
        /// <param name="context">Context. Not null.</param>
        /// <param name="token">Cancelled when the run is cancelled, reaches its time limit or the runner stops. The executor should then return a partial report soon, or throw OperationCanceledException.</param>
        /// <returns>Result.</returns>
        Task<RunnerRunResult> RunAsync(RunnerRunContext context, CancellationToken token);

        /// <summary>
        /// Send one small request.
        /// </summary>
        /// <param name="spec">Subject. Not null.</param>
        /// <param name="environment">Key lookup. Not null.</param>
        /// <param name="secrets">Known secrets; add every key that is used. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result; the caller sets the correlation id.</returns>
        Task<RunnerSubjectTestResult> TestSubjectAsync(SubjectSpec spec, Func<string, string?> environment, RunnerSecrets secrets, CancellationToken token);

        /// <summary>
        /// List the models of an API endpoint.
        /// </summary>
        /// <param name="spec">Subject. Not null.</param>
        /// <param name="environment">Key lookup. Not null.</param>
        /// <param name="secrets">Known secrets; add every key that is used. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Model names.</returns>
        Task<List<string>> ListModelsAsync(SubjectSpec spec, Func<string, string?> environment, RunnerSecrets secrets, CancellationToken token);

        /// <summary>
        /// Validate an approved pack.
        /// </summary>
        /// <param name="pack">Pack that the owner approved. Not null. Only the approved content may run.</param>
        /// <param name="workFolder">Folder for temporary workspaces. Not empty. The runner empties it when it starts.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result; the caller sets the correlation id.</returns>
        Task<RunnerPackValidateResult> ValidatePackAsync(RunnerPackRule pack, string workFolder, CancellationToken token);
    }
}
