namespace Test.Shared.Stub
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Subjects;

    /// <summary>
    /// A server that behaves like Ollama with a long prompt: it drops text without an error, keeps the end of the prompt in half of its
    /// window, and reports only the tokens it read. The model behind it answers right when it was given the whole prompt, and otherwise says that
    /// the text has no answer. Thread safe.
    /// </summary>
    public sealed class StubOllama : IDisposable
    {
        /// <summary>
        /// Name of the model.
        /// </summary>
        public const string Model = "stub:latest";

        private readonly IReadOnlyDictionary<string, string> _Answers;
        private readonly object _Lock = new object();
        private readonly List<string> _Lookups = new List<string>();
        private bool _Loaded;
        private int _Cut = 0;

        /// <summary>
        /// The HTTP server.
        /// </summary>
        public StubModelServer Server { get; }

        /// <summary>
        /// Tokens the server really gives the model.
        /// </summary>
        public int Window { get; }

        /// <summary>
        /// Most tokens of the model, or null when the server does not tell it.
        /// </summary>
        public int? Maximum { get; set; } = 131072;

        /// <summary>
        /// The num_ctx setting, or null.
        /// </summary>
        public int? Setting { get; set; } = null;

        /// <summary>
        /// Whether the server answers questions about its window. Default true.
        /// </summary>
        public bool Tells { get; set; } = true;

        /// <summary>
        /// Whether loading the model works. Default true.
        /// </summary>
        public bool Loads { get; set; } = true;

        /// <summary>
        /// Paths other than those of a chat that were asked, in order (a copy).
        /// </summary>
        public List<string> Lookups
        {
            get { lock (_Lock) return new List<string>(_Lookups); }
        }

        /// <summary>
        /// Prompts of which the model saw only a part.
        /// </summary>
        public int Cut
        {
            get { return Volatile.Read(ref _Cut); }
        }

        /// <summary>
        /// Start a server.
        /// </summary>
        /// <param name="window">Tokens the server gives the model.</param>
        /// <param name="loaded">Whether the model is loaded.</param>
        /// <param name="answers">Right answers by prompt. Not null.</param>
        public StubOllama(int window, bool loaded, IReadOnlyDictionary<string, string> answers)
        {
            ArgumentNullException.ThrowIfNull(answers);
            ArgumentOutOfRangeException.ThrowIfLessThan(window, 1);
            Window = window;
            _Loaded = loaded;
            _Answers = answers;
            Server = new StubModelServer(Answer) { OtherRoutes = Look };
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Server.Dispose();
        }

        private static string Number(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private StubReply? Look(string path)
        {
            lock (_Lock)
            {
                _Lookups.Add(path);
                if (!Tells) return null;
                if (path == "/api/show")
                    return new StubReply { RawBody = "{\"parameters\":\"" + (Setting == null ? "" : "num_ctx " + Number(Setting.Value)) + "\",\"model_info\":{\"general.architecture\":\"stub\"" + (Maximum == null ? "" : ",\"stub.context_length\":" + Number(Maximum.Value)) + "}}" };
                if (path == "/api/ps")
                    return new StubReply { RawBody = "{\"models\":[" + (_Loaded ? "{\"name\":\"" + Model + "\",\"model\":\"" + Model + "\",\"context_length\":" + Number(Window) + "}" : "") + "]}" };
                if (path == "/api/generate")
                {
                    _Loaded = _Loaded || Loads;
                    return Loads ? new StubReply { RawBody = "{\"model\":\"" + Model + "\",\"response\":\"\",\"done\":true,\"done_reason\":\"load\"}" } : new StubReply { StatusCode = 500, RawBody = "{\"error\":\"out of memory\"}" };
                }
                return null;
            }
        }

        private StubReply Answer(StubRequest request)
        {
            StringBuilder all = new StringBuilder(request.System ?? "");
            foreach (ChatMessage m in request.Messages) all.Append('\n').Append(m.Content);
            string text = all.ToString();
            long tokens = PromptTokens.Estimate(text);
            bool cut = tokens > Window;
            if (cut)
            {
                Interlocked.Increment(ref _Cut);
                text = text.Substring(text.Length - (int)(text.Length * (Window / 2) / tokens));
                tokens = PromptTokens.Estimate(text);
            }
            string answer = cut || !_Answers.TryGetValue(request.LastUserText, out string? right) ? "The text has no such code." : right;
            return new StubReply { Content = answer, Usage = new TokenUsage { InputTokens = (int)tokens, OutputTokens = 12 } };
        }
    }
}
