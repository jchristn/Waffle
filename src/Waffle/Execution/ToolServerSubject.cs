namespace Waffle.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolServer;

    /// <summary>
    /// Opens the tool server for each attempt of an episode, and closes it when the attempt is over. An episode that never
    /// asked for the tools says nothing about the model, so it is an error.
    /// </summary>
    internal sealed class ToolServerSubject : IEpisodeSubject
    {
        private readonly IEpisodeSubject _Subject;
        private readonly CaseToolServer _Server;
        private readonly int _Turn;

        public SubjectInfo Info
        {
            get { return _Subject.Info; }
        }

        public SubjectCapabilities Capabilities
        {
            get { return _Subject.Capabilities; }
        }

        internal ToolServerSubject(IEpisodeSubject subject, CaseToolServer server, int turn)
        {
            _Subject = Guard.NotNull(subject);
            _Server = Guard.NotNull(server);
            _Turn = Guard.AtLeastZero(turn);
        }

        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            return _Subject.SendAsync(request, token);
        }

        public async Task<EpisodeResult> RunEpisodeAsync(EpisodeRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            request.ToolServer = _Server.Begin(_Turn);
            EpisodeResult ret;
            bool used = false;
            try
            {
                ret = await _Subject.RunEpisodeAsync(request, token).ConfigureAwait(false);
            }
            finally
            {
                used = _Server.End();
                request.ToolServer = null;
            }
            if (!used)
                throw new SubjectException("Harness '" + (_Subject.Info.Harness ?? _Subject.Info.Model) + "' did not connect to the MCP server with the tools of the case, so the model could not use them. Its version may take the configuration in another way.");
            ret.FinalMessage = ToolServerNames.PlainText(ret.FinalMessage, _Server.ToolNames);
            return ret;
        }

        // The subject belongs to the caller.
        public void Dispose()
        {
        }
    }
}
