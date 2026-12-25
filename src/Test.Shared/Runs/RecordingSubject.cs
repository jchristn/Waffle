namespace Test.Shared.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Subjects;

    /// <summary>
    /// An in-memory subject that records each request and how many were in flight, by template and in all. The prompt of
    /// RunFixture names the template.
    /// </summary>
    public sealed class RecordingSubject : ISubject
    {
        private readonly Func<SubjectRequest, CancellationToken, Task<SubjectResponse>> _Reply;
        private readonly object _Lock = new object();
        private readonly Dictionary<string, int> _InFlight = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _Peak = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <inheritdoc />
        public SubjectInfo Info { get; } = new SubjectInfo { Access = AccessKindEnum.Custom, Model = "recorded", Tools = "native", Endpoint = "https://Model.example:8443/v1" };

        /// <inheritdoc />
        public SubjectCapabilities Capabilities { get; } = new SubjectCapabilities { MultiTurn = true, SimulatedTools = true, TokenUsage = true };

        /// <summary>
        /// Requests in the order received.
        /// </summary>
        public List<SubjectRequest> Received { get; } = new List<SubjectRequest>();

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="reply">Reply, or null to answer red with 10 input and 2 output tokens.</param>
        public RecordingSubject(Func<SubjectRequest, CancellationToken, Task<SubjectResponse>>? reply = null)
        {
            _Reply = reply ?? ((r, t) => Task.FromResult(Red()));
        }

        /// <summary>
        /// The usual reply.
        /// </summary>
        /// <returns>Response.</returns>
        public static SubjectResponse Red()
        {
            return new SubjectResponse { Content = "red", Usage = new TokenUsage { InputTokens = 10, OutputTokens = 2 } };
        }

        /// <summary>
        /// Template a request belongs to.
        /// </summary>
        /// <param name="request">Request.</param>
        /// <returns>Template id.</returns>
        public static string TemplateOf(SubjectRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            return request.Messages.Last(m => m.Role == MessageRoleEnum.User).Content.Split(' ')[0];
        }

        /// <summary>
        /// Requests of a template.
        /// </summary>
        /// <param name="template">Template id.</param>
        /// <returns>Requests.</returns>
        public List<SubjectRequest> Of(string template)
        {
            lock (_Lock) return Received.Where(r => TemplateOf(r) == template).ToList();
        }

        /// <summary>
        /// Most requests in flight at once whose template starts with a prefix chosen when counting: a template id, or all.
        /// </summary>
        /// <param name="key">Template id, or all.</param>
        /// <returns>Count.</returns>
        public int Peak(string key)
        {
            lock (_Lock) return _Peak.TryGetValue(key, out int n) ? n : 0;
        }

        /// <inheritdoc />
        public async Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            string template = TemplateOf(request);
            lock (_Lock)
            {
                Received.Add(request);
                Count(template, 1);
                Count("all", 1);
            }
            try
            {
                return await _Reply(request, token).ConfigureAwait(false);
            }
            finally
            {
                lock (_Lock)
                {
                    Count(template, -1);
                    Count("all", -1);
                }
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
        }

        private void Count(string key, int change)
        {
            _InFlight.TryGetValue(key, out int now);
            _InFlight[key] = now + change;
            _Peak.TryGetValue(key, out int peak);
            _Peak[key] = Math.Max(peak, now + change);
        }
    }
}
