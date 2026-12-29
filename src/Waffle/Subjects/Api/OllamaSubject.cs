namespace Waffle.Subjects.Api
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Performance;

    /// <summary>
    /// Subject served by Ollama, reached through its OpenAI-compatible interface. It needs no key. An endpoint without a path,
    /// such as http://localhost:11434, gets /v1.
    /// Thread safe.
    /// </summary>
    public class OllamaSubject : OpenAiCompatibleSubject, IModelDescriber
    {
        private static readonly Regex _Weights = new Regex(@"^FROM [^\r\n]*sha256[-:]([0-9a-f]{64})", RegexOptions.Multiline | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        // How the parsers of Ollama word a tool call of the model that they cannot read. Every text comes only from those parsers, and is matched
        // only where the message starts. Bare JSON errors, "EOF" and "does not match the expected format" are missing on purpose: a wrong request
        // or a damaged installation gives them too.
        private static readonly Regex _UnreadableToolCall = new Regex(
            "(?:\"|in the stream: )(?:error parsing tool call: |XML syntax error on line [0-9]+: |expected element type |failed to parse XML: |failed to parse JSON: |"
            + "incomplete GLM tool call: |mismatched arg_key and arg_value counts: |empty function name(?:\"|$)|invalid arguments in call to tool |"
            + "expected 'call:' prefix|expected '\\{' in tool call|tool '[^']*' not found|llama-server returned invalid tool call arguments for |"
            + "ripple: |nemochonk: the response ended inside a tool call|failed to parse Laguna JSON tool call|empty Laguna tool call name|"
            + "(?:incomplete|invalid) DeepSeek V4\\.1 (?:tool|parameter)|DeepSeek V4\\.1 parameter |(?:invalid|missing) Inkling2 tool |parse Glimmer call)",
            RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        private static readonly TimeSpan _DescribeTimeout = TimeSpan.FromSeconds(5);

        /// <summary>
        /// Finish reason of an answer that Ollama ended because the model repeated the same token without end.
        /// </summary>
        public const string RepetitionFinish = "repetition";

        /// <summary>
        /// Finish reason of an answer with a tool call that Ollama could not read.
        /// </summary>
        public const string MalformedToolCallFinish = "malformed_tool_call";

        /// <summary>
        /// Endpoint used when the options leave it null.
        /// </summary>
        public static Uri DefaultEndpoint { get; } = new Uri("http://127.0.0.1:11434/v1");

        /// <summary>
        /// Instantiate the subject.
        /// </summary>
        /// <param name="options">Options. Not null.</param>
        /// <exception cref="ArgumentNullException">Options is null.</exception>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">Options are invalid.</exception>
        public OllamaSubject(ApiSubjectOptions options)
            : base(options, ApiProviderNames.Ollama, DefaultEndpoint, WithPath)
        {
        }

        /// <inheritdoc />
        public async Task<ModelDescription?> DescribeModelAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            ModelDescription ret = new ModelDescription();
            JsonObject show = new JsonObject();
            show["model"] = Options.Model;
            List<ContextWindowFinding> context = new List<ContextWindowFinding>();
            await LookAsync("/api/show", show.ToJsonString(), root =>
            {
                JsonElement details = ApiJson.Get(root, "details");
                ret.Quantization = ApiJson.GetString(details, "quantization_level");
                ret.ParameterSize = ApiJson.GetString(details, "parameter_size");
                // The first file is the one with the weights. Adapters and projectors follow. The path in front of the digest is not kept.
                Match weights = _Weights.Match(ApiJson.GetString(root, "modelfile") ?? "");
                if (weights.Success) ret.WeightsDigest = weights.Groups[1].Value;
                // The most the model supports is not what it was given, so only a setting counts here.
                context.AddRange(ContextWindowParser.OllamaShow(root).Where(f => f.Kind == ContextWindowKindEnum.Setting));
            }, token).ConfigureAwait(false);
            await LookAsync("/api/ps", null, root => context.InsertRange(0, ContextWindowParser.OllamaLoaded(root, Options.Model)), token).ConfigureAwait(false);
            ret.ContextTokens = context.FirstOrDefault()?.Tokens;
            return ret.Quantization == null && ret.ParameterSize == null && ret.ContextTokens == null && ret.WeightsDigest == null ? null : ret;
        }

        /// <summary>
        /// Ollama answers with HTTP 500 when it stops a model that repeats itself, and when the model writes a tool call that is not
        /// valid. Both are the model's doing: it gets an empty answer with a finish reason that says what happened.
        /// </summary>
        /// <param name="failure">Failure of the request. Not null.</param>
        /// <returns>Answer, or null for every other failure.</returns>
        /// <exception cref="ArgumentNullException">Failure is null.</exception>
        protected override SubjectResponse? AnswerFrom(SubjectException failure)
        {
            ArgumentNullException.ThrowIfNull(failure);
            bool status = failure.Failure == SubjectFailureEnum.HttpStatus && failure.StatusCode == 500;
            if (!status && failure.Failure != SubjectFailureEnum.StreamError) return null;
            if (failure.Message.Contains("token repeat limit reached", StringComparison.OrdinalIgnoreCase)) return new SubjectResponse { FinishReason = RepetitionFinish };
            if (_UnreadableToolCall.IsMatch(failure.Message)) return new SubjectResponse { FinishReason = MalformedToolCallFinish, MalformedToolCalls = 1 };
            return null;
        }

        private async Task LookAsync(string path, string? body, Action<JsonElement> read, CancellationToken token)
        {
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(_DescribeTimeout);
                try
                {
                    string url = new Uri(BaseUrl).GetLeftPart(UriPartial.Authority) + path;
                    using (JsonDocument doc = body == null ? await GetJsonAsync(url, null, timeout.Token).ConfigureAwait(false) : await PostJsonAsync(url, body, null, timeout.Token).ConfigureAwait(false)) read(doc.RootElement);
                }
                catch (Exception ex) when (ex is SubjectException || ex is HttpRequestException || ex is JsonException || ex is InvalidOperationException)
                {
                    // A description is welcome and never needed. A proxy in front of the server often has only the chat route.
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    // The server did not answer in time.
                }
            }
        }

        private static Uri WithPath(Uri endpoint)
        {
            if (endpoint.AbsolutePath.Trim('/').Length > 0) return endpoint;
            return new UriBuilder(endpoint) { Path = DefaultEndpoint.AbsolutePath }.Uri;
        }
    }
}
