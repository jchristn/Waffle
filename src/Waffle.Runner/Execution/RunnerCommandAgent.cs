namespace Waffle.Runner.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Runner.Protocol;
    using Waffle.Subjects;

    /// <summary>
    /// Lets a command work on task packs: it runs once in the workspace, gets the task as its prompt and leaves its work in
    /// the files or in its output. Thread safe when the command is.
    /// </summary>
    public sealed class RunnerCommandAgent : IEpisodeSubject
    {
        private readonly ISubject _Command;
        private bool _Disposed = false;

        /// <inheritdoc />
        public SubjectInfo Info
        {
            get { return _Command.Info; }
        }

        /// <inheritdoc />
        public SubjectCapabilities Capabilities
        {
            get { return _Command.Capabilities; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="command">Command. Not null. Disposed with this one.</param>
        /// <exception cref="ArgumentNullException">Command is null.</exception>
        public RunnerCommandAgent(ISubject command)
        {
            _Command = RunnerGuard.NotNull(command, nameof(command));
        }

        /// <inheritdoc />
        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            return _Command.SendAsync(request, token);
        }

        /// <inheritdoc />
        public async Task<EpisodeResult> RunEpisodeAsync(EpisodeRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (request.Resume) throw new SubjectException("A command cannot resume an episode.");
            if (request.SandboxDirectory.Length < 1) throw new SubjectException("A command needs a workspace on this computer.");
            SubjectRequest one = new SubjectRequest { System = request.System, Sampling = request.Sampling, WorkingDirectory = request.SandboxDirectory, AttemptTimeoutSeconds = request.AttemptTimeoutSeconds, Context = request.Context };
            one.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = request.Prompt });
            SubjectResponse answer = await _Command.SendAsync(one, token).ConfigureAwait(false);
            return new EpisodeResult { FinalMessage = answer.Content ?? "", Usage = answer.Usage };
        }

        /// <summary>
        /// Dispose the command.
        /// </summary>
        public void Dispose()
        {
            if (_Disposed) return;
            _Disposed = true;
            _Command.Dispose();
        }
    }
}
