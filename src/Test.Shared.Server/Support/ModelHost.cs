namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Stub;
    using Waffle;
    using Waffle.Subjects;

    /// <summary>
    /// A model endpoint on the loopback interface that knows the right answers of the cases it was made for.
    /// </summary>
    public sealed class ModelHost : IDisposable
    {
        /// <summary>Key the endpoint wants.</summary>
        public const string Key = "sk-server-secret-4711";

        private readonly BehaviorSubject _Oracle;
        private readonly StubModelServer _Server;
        private int _Active = 0;
        private int _MostActive = 0;
        private int _Count = 0;
        private int _JudgeCount = 0;
        private int _DelayMs = 0;

        /// <summary>Endpoint.</summary>
        public string Endpoint
        {
            get { return _Server.OpenAiEndpoint.ToString(); }
        }

        /// <summary>Requests that arrived, by the text of the whole conversation.</summary>
        public ConcurrentQueue<string> Seen { get; } = new ConcurrentQueue<string>();

        /// <summary>Requests to the judge model.</summary>
        public int Judged
        {
            get { return Volatile.Read(ref _JudgeCount); }
        }

        /// <summary>Most requests answered at the same time.</summary>
        public int MostActive
        {
            get { return Volatile.Read(ref _MostActive); }
        }

        /// <summary>Requests to the model under test.</summary>
        public int Count
        {
            get { return Volatile.Read(ref _Count); }
        }

        /// <summary>Whether every request fails. Default false.</summary>
        public bool Broken { get; set; } = false;

        /// <summary>Whether requests about one case in five always fail. The same cases fail every time. Default false.</summary>
        public bool FailsSome { get; set; } = false;

        /// <summary>Milliseconds each answer takes. Default 0. Not negative.</summary>
        public int DelayMs
        {
            get { return _DelayMs; }
            set { _DelayMs = value < 0 ? throw new ArgumentOutOfRangeException(nameof(value)) : value; }
        }

        private ModelHost(BehaviorSubject oracle)
        {
            _Oracle = oracle;
            _Server = new StubModelServer(Answer);
        }

        /// <summary>
        /// Start an endpoint.
        /// </summary>
        /// <param name="request">Request whose cases it can answer.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Endpoint.</returns>
        public static async Task<ModelHost> StartAsync(EvaluationRequest request, CancellationToken token)
        {
            EvaluationPlan plan = await new WaffleEvaluator().PlanAsync(request, token).ConfigureAwait(false);
            return new ModelHost(new BehaviorSubject(new BehaviorModel(), plan.Cases.Select(c => c.Case)));
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Server.Dispose();
            _Oracle.Dispose();
        }

        private StubReply Answer(StubRequest stub)
        {
            int active = Interlocked.Increment(ref _Active);
            int most = Volatile.Read(ref _MostActive);
            while (active > most) most = Interlocked.CompareExchange(ref _MostActive, active, most) == most ? active : Volatile.Read(ref _MostActive);
            try
            {
                if (DelayMs > 0) Thread.Sleep(DelayMs);
                if (stub.Headers.GetValueOrDefault("Authorization") != "Bearer " + Key) return new StubReply { StatusCode = 401, RawBody = "{\"error\":{\"message\":\"wrong key\"}}" };
                if (Broken) return new StubReply { StatusCode = 500, RawBody = "{\"error\":{\"message\":\"broken\"}}" };
                TokenUsage usage = new TokenUsage { InputTokens = 10, OutputTokens = 5 };
                if (stub.Model == "judge")
                {
                    Interlocked.Increment(ref _JudgeCount);
                    return new StubReply { Content = "The response is clear.\nVERDICT: PASS\nEVIDENCE: clear", Usage = usage };
                }
                Interlocked.Increment(ref _Count);
                Seen.Enqueue(stub.RawBody);
                if (FailsSome && SHA256.HashData(Encoding.UTF8.GetBytes(stub.LastUserText))[0] % 5 == 0) return new StubReply { StatusCode = 500, RawBody = "{\"error\":{\"message\":\"broken\"}}" };
                SubjectRequest request = new SubjectRequest { System = stub.System, Messages = stub.Messages, Tools = stub.Tools };
                SubjectResponse reply = _Oracle.Model.Respond(request, _Oracle.Find(request));
                return new StubReply { Content = reply.Content, ToolCalls = reply.ToolCalls, Usage = usage, ServedModel = "served" };
            }
            finally
            {
                Interlocked.Decrement(ref _Active);
            }
        }
    }
}
