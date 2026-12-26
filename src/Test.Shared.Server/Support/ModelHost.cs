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

        /// <summary>Key the endpoint wants in the header <c>X-Team-Key</c> when <see cref="WantsTeamKey"/> is set.</summary>
        public const string TeamKey = "team-pass-0815-only-here";

        private readonly BehaviorSubject _Oracle;
        private readonly StubModelServer _Server;
        private int _Active = 0;
        private int _MostActive = 0;
        private int _Count = 0;
        private int _JudgeCount = 0;
        private int _DelayMs = 0;
        private int _HoldJudgeFrom = Int32.MaxValue;
        private int _Measured = 0;
        private int _MostMeasured = 0;
        private int _Measuring = 0;
        private int _ProbeDelayMs = 0;
        private readonly ManualResetEventSlim _Open = new ManualResetEventSlim(true);
        private int _Held = 0;
        private int _HoldFrom = Int32.MaxValue;

        /// <summary>Endpoint.</summary>
        public string Endpoint
        {
            get { return _Server.OpenAiEndpoint.ToString(); }
        }

        /// <summary>Whether requests without the second key are refused. Default false.</summary>
        public bool WantsTeamKey { get; set; } = false;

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

        /// <summary>Requests of performance probes. They are in Count too.</summary>
        public int Measured
        {
            get { return Volatile.Read(ref _Measured); }
        }

        /// <summary>Most probe requests answered at the same time.</summary>
        public int MostMeasured
        {
            get { return Volatile.Read(ref _MostMeasured); }
        }

        /// <summary>Whether requests of performance probes fail, with an error text that quotes the prompt. Default false.</summary>
        public bool ProbesBroken { get; set; } = false;

        /// <summary>Milliseconds each answer to a performance probe takes, besides DelayMs. Default 0. Not negative.</summary>
        public int ProbeDelayMs
        {
            get { return _ProbeDelayMs; }
            set { _ProbeDelayMs = value < 0 ? throw new ArgumentOutOfRangeException(nameof(value)) : value; }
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

        /// <summary>Answers to cases that are held back now.</summary>
        public int Held
        {
            get { return Volatile.Read(ref _Held); }
        }

        private ModelHost(BehaviorSubject oracle)
        {
            _Oracle = oracle;
            _Server = new StubModelServer(Answer) { Models = new System.Collections.Generic.List<string> { "example-model", "judge" } };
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

        /// <summary>
        /// Hold back the answers to cases until <see cref="Release"/>. Probes of a measurement are answered.
        /// </summary>
        public void Hold()
        {
            _Open.Reset();
        }

        /// <summary>
        /// Answer some more requests and hold back those after them until <see cref="Release"/>. A run then stands still at a
        /// known place, however slow the computer is.
        /// </summary>
        /// <param name="more">Requests that are still answered. Not negative.</param>
        public void HoldAfter(int more)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(more);
            Volatile.Write(ref _HoldFrom, Count + more + 1);
        }

        /// <summary>
        /// Give some more verdicts and hold back those after them until <see cref="Release"/>.
        /// </summary>
        /// <param name="more">Verdicts that are still given. Not negative.</param>
        public void HoldJudgeAfter(int more)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(more);
            Volatile.Write(ref _HoldJudgeFrom, Judged + more + 1);
        }

        /// <summary>
        /// Send the answers that were held back, and all later ones at once.
        /// </summary>
        public void Release()
        {
            Volatile.Write(ref _HoldFrom, Int32.MaxValue);
            Volatile.Write(ref _HoldJudgeFrom, Int32.MaxValue);
            _Open.Set();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            // Not disposed, because an answer may still wait on it.
            _Open.Set();
            _Server.Dispose();
            _Oracle.Dispose();
        }

        private StubReply Probe(StubRequest stub)
        {
            int measuring = Interlocked.Increment(ref _Measuring);
            try
            {
                Interlocked.Increment(ref _Measured);
                int most = Volatile.Read(ref _MostMeasured);
                while (measuring > most) most = Interlocked.CompareExchange(ref _MostMeasured, measuring, most) == most ? measuring : Volatile.Read(ref _MostMeasured);
                if (ProbeDelayMs > 0) Thread.Sleep(ProbeDelayMs);
                if (ProbesBroken) return new StubReply { StatusCode = 400, RawBody = "{\"error\":{\"message\":\"cannot answer your secret prompt\"}}" };
                return new StubReply { Content = "Once upon a time a traveller walked along a river.", Usage = new TokenUsage { InputTokens = 200, OutputTokens = 12 }, ServedModel = "served" };
            }
            finally
            {
                Interlocked.Decrement(ref _Measuring);
            }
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
                if (WantsTeamKey && stub.Headers.GetValueOrDefault("X-Team-Key") != TeamKey) return new StubReply { StatusCode = 401, RawBody = "{\"error\":{\"message\":\"wrong team key " + stub.Headers.GetValueOrDefault("X-Team-Key") + "\"}}" };
                if (Broken) return new StubReply { StatusCode = 500, RawBody = "{\"error\":{\"message\":\"broken\"}}" };
                TokenUsage usage = new TokenUsage { InputTokens = 10, OutputTokens = 5 };
                if (stub.Model == "judge")
                {
                    if (Interlocked.Increment(ref _JudgeCount) >= Volatile.Read(ref _HoldJudgeFrom))
                    {
                        _Open.Reset();
                        _Open.Wait();
                    }
                    return new StubReply { Content = "The response is clear.\nVERDICT: PASS\nEVIDENCE: clear", Usage = usage };
                }
                if (Interlocked.Increment(ref _Count) >= Volatile.Read(ref _HoldFrom)) _Open.Reset();
                Seen.Enqueue(stub.RawBody);
                if (stub.LastUserText.Contains("The list above is filler.", StringComparison.Ordinal)) return Probe(stub);
                Interlocked.Increment(ref _Held);
                _Open.Wait();
                Interlocked.Decrement(ref _Held);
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
