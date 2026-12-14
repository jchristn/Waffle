namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// A scripted subject: returns queued replies in order (an entry starting with "!transient" throws a transient
    /// SubjectException); records every request.
    /// </summary>
    public class FakeSubject : ISubject
    {
        private readonly Queue<string> _Replies = new Queue<string>();

        /// <inheritdoc />
        public SubjectInfo Info { get; } = new SubjectInfo { Model = "fake-model" };

        /// <inheritdoc />
        public SubjectCapabilities Capabilities { get; } = new SubjectCapabilities();

        /// <summary>
        /// Requests received.
        /// </summary>
        public List<SubjectRequest> Requests { get; } = new List<SubjectRequest>();

        /// <summary>
        /// True after Dispose.
        /// </summary>
        public bool Disposed { get; private set; } = false;

        /// <summary>
        /// Instantiate with a model name and replies.
        /// </summary>
        /// <param name="model">Model.</param>
        /// <param name="replies">Replies.</param>
        public FakeSubject(string model, params string[] replies)
        {
            Info.Model = model;
            foreach (string r in replies) _Replies.Enqueue(r);
        }

        /// <inheritdoc />
        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            lock (Requests) Requests.Add(request);
            string reply;
            lock (_Replies) reply = _Replies.Count > 0 ? _Replies.Dequeue() : "VERDICT: PASS\nEVIDENCE: default";
            if (reply.StartsWith("!transient", StringComparison.Ordinal)) throw new SubjectException("HTTP 503", 503, true);
            return Task.FromResult(new SubjectResponse { Content = reply });
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Disposed = true;
        }
    }
}
