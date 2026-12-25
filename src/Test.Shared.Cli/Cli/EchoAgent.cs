namespace Test.Shared.Cli
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Subjects;

    /// <summary>
    /// An echo subject that can also do pack tasks. Counts the episodes with files apart from the requests of the cases.
    /// </summary>
    public sealed class EchoAgent : EchoSubject, IEpisodeSubject
    {
        private readonly Func<EpisodeRequest, int, CancellationToken, Task> _Work;
        private int _Tasks = 0;

        /// <summary>
        /// Pack trials started.
        /// </summary>
        public int Tasks
        {
            get { return Volatile.Read(ref _Tasks); }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="work">Does a pack task; gets the request, the number of the trial from 1 and the token. Not null.</param>
        public EchoAgent(Func<EpisodeRequest, int, CancellationToken, Task> work)
            : base("m")
        {
            ArgumentNullException.ThrowIfNull(work);
            _Work = work;
        }

        /// <inheritdoc />
        public async Task<EpisodeResult> RunEpisodeAsync(EpisodeRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (request.Workspace == null)
            {
                SubjectRequest one = new SubjectRequest();
                one.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = request.Prompt });
                return new EpisodeResult { FinalMessage = (await SendAsync(one, token).ConfigureAwait(false)).Content };
            }
            await _Work(request, Interlocked.Increment(ref _Tasks), token).ConfigureAwait(false);
            return new EpisodeResult { FinalMessage = "done" };
        }
    }
}
