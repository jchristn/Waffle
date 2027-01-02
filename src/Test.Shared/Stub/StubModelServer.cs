namespace Test.Shared.Stub
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Subjects;

    /// <summary>
    /// An in-process HTTP server on 127.0.0.1 that speaks the OpenAI (/v1/chat/completions), Anthropic
    /// (/v1/messages) and Gemini (/v1beta/models/{model}:generateContent) wire formats, or with a NativePrefix only Ollama's own API below it.
    /// Each request is normalized into a StubRequest, captured, and answered by the responder. Thread safe.
    /// </summary>
    public sealed class StubModelServer : IDisposable
    {
        private readonly HttpListener _Listener;
        private readonly CancellationTokenSource _Cts = new CancellationTokenSource();
        private readonly List<StubRequest> _Requests = new List<StubRequest>();
        private readonly List<string> _Rejected = new List<string>();
        private readonly object _Lock = new object();
        private readonly Task _Loop;
        private Func<StubRequest, StubReply> _Responder = r => StubReply.Text("OK");

        /// <summary>
        /// Port the server listens on.
        /// </summary>
        public int Port { get; }

        /// <summary>
        /// Base URL, for example http://127.0.0.1:5123.
        /// </summary>
        public string BaseUrl
        {
            get { return "http://127.0.0.1:" + Port.ToString(CultureInfo.InvariantCulture); }
        }

        /// <summary>
        /// Endpoint for OpenAI-compatible subjects (BaseUrl/v1).
        /// </summary>
        public Uri OpenAiEndpoint
        {
            get { return new Uri(BaseUrl + "/v1"); }
        }

        /// <summary>
        /// Endpoint for Anthropic subjects (BaseUrl/v1).
        /// </summary>
        public Uri AnthropicEndpoint
        {
            get { return new Uri(BaseUrl + "/v1"); }
        }

        /// <summary>
        /// Endpoint for Gemini subjects (BaseUrl/v1beta).
        /// </summary>
        public Uri GeminiEndpoint
        {
            get { return new Uri(BaseUrl + "/v1beta"); }
        }

        /// <summary>
        /// Status, body and delay of the answer to GET .../models, instead of <see cref="Models"/>. Null for the list.
        /// </summary>
        public StubReply? ModelsReply { get; set; } = null;

        /// <summary>
        /// Answers paths that are not those of a chat, by path. Null, or a reply of null, gives 404. Default null.
        /// </summary>
        public Func<string, StubReply?>? OtherRoutes { get; set; } = null;

        /// <summary>
        /// Path in front of Ollama's own API, such as /v1.0/api/some-name, as a gateway has. The server then answers {prefix}/api/chat,
        /// {prefix}/api/tags and what OtherRoutes knows below {prefix}/api/, and 404 for everything else. Null for the other formats.
        /// </summary>
        public string? NativePrefix { get; set; } = null;

        /// <summary>
        /// Paths outside {prefix}/api/ that were asked while NativePrefix is set, in order (a copy).
        /// </summary>
        public List<string> Rejected
        {
            get { lock (_Lock) return new List<string>(_Rejected); }
        }

        /// <summary>
        /// Model ids answered to GET .../models (OpenAI and Anthropic shape under /v1, Gemini shape under /v1beta).
        /// </summary>
        public List<string> Models { get; set; } = new List<string> { "stub-model-a", "stub-model-b" };

        /// <summary>
        /// The responder that answers each request. Replaceable at any time.
        /// </summary>
        public Func<StubRequest, StubReply> Responder
        {
            get
            {
                lock (_Lock) return _Responder;
            }
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                lock (_Lock) _Responder = value;
            }
        }

        /// <summary>
        /// Requests received so far (a copy).
        /// </summary>
        public List<StubRequest> Requests
        {
            get
            {
                lock (_Lock) return new List<StubRequest>(_Requests);
            }
        }

        /// <summary>
        /// Start a server on a free loopback port.
        /// </summary>
        /// <param name="responder">Responder, or null to answer "OK".</param>
        public StubModelServer(Func<StubRequest, StubReply>? responder)
        {
            if (responder != null) _Responder = responder;
            HttpListener? listener = null;
            int port = 0;
            for (int attempt = 0; attempt < 10 && listener == null; attempt++)
            {
                port = FreePort();
                HttpListener candidate = new HttpListener();
                candidate.Prefixes.Add("http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + "/");
                try
                {
                    candidate.Start();
                    listener = candidate;
                }
                catch (HttpListenerException)
                {
                    candidate.Close();
                }
            }
            if (listener == null) throw new InvalidOperationException("Could not start the stub model server on a free port.");
            _Listener = listener;
            Port = port;
            _Loop = Task.Run(AcceptLoop);
        }

        /// <summary>
        /// Stop the server.
        /// </summary>
        public void Dispose()
        {
            _Cts.Cancel();
            try
            {
                _Listener.Stop();
                _Listener.Close();
            }
            catch (ObjectDisposedException)
            {
                // Already closed.
            }
            try
            {
                _Loop.Wait(2000);
            }
            catch (AggregateException)
            {
                // The accept loop ends with an exception when the listener closes.
            }
            _Cts.Dispose();
        }

        private static int FreePort()
        {
            TcpListener l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int port = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return port;
        }

        private async Task AcceptLoop()
        {
            while (!_Cts.IsCancellationRequested)
            {
                HttpListenerContext ctx;
                try
                {
                    ctx = await _Listener.GetContextAsync().ConfigureAwait(false);
                }
                catch (Exception)
                {
                    return;
                }
                _ = Task.Run(() => HandleAsync(ctx));
            }
        }

        private async Task HandleAsync(HttpListenerContext ctx)
        {
            try
            {
                string body;
                using (StreamReader reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8))
                {
                    body = await reader.ReadToEndAsync().ConfigureAwait(false);
                }
                string path = ctx.Request.Url != null ? ctx.Request.Url.AbsolutePath : "";
                StubRequest req = new StubRequest { Path = path, RawBody = body, Query = ctx.Request.Url != null ? ctx.Request.Url.Query : "" };
                foreach (string? key in ctx.Request.Headers.AllKeys)
                    if (key != null) req.Headers[key.ToLowerInvariant()] = ctx.Request.Headers[key] ?? "";

                if (NativePrefix != null)
                {
                    string api = NativePrefix + "/api/";
                    bool inside = path.StartsWith(api, StringComparison.Ordinal);
                    lock (_Lock)
                    {
                        if (inside) _Requests.Add(req);
                        else _Rejected.Add(path);
                    }
                    if (!inside) await WriteAsync(ctx, 404, "{\"error\":\"no such route\"}", null).ConfigureAwait(false);
                    else await HandleNativeAsync(ctx, req, path.Substring(api.Length)).ConfigureAwait(false);
                    return;
                }

                if (String.Equals(ctx.Request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase) && path.EndsWith("/models", StringComparison.Ordinal))
                {
                    req.Provider = "models";
                    lock (_Lock) _Requests.Add(req);
                    StubReply? instead = ModelsReply;
                    if (instead != null)
                    {
                        if (instead.DelayMs > 0) await Task.Delay(instead.DelayMs).ConfigureAwait(false);
                        await WriteAsync(ctx, instead.StatusCode ?? 200, instead.RawBody ?? instead.Content ?? "", null).ConfigureAwait(false);
                        return;
                    }
                    List<string> ids = new List<string>(Models);
                    StringBuilder list = new StringBuilder();
                    bool gemini = path.StartsWith("/v1beta", StringComparison.Ordinal);
                    list.Append(gemini ? "{\"models\":[" : "{\"object\":\"list\",\"data\":[");
                    for (int i = 0; i < ids.Count; i++)
                    {
                        if (i > 0) list.Append(',');
                        string id = JsonEncodedText.Encode(ids[i]).ToString();
                        list.Append(gemini ? "{\"name\":\"models/" + id + "\"}" : "{\"id\":\"" + id + "\",\"object\":\"model\"}");
                    }
                    list.Append("]}");
                    await WriteAsync(ctx, 200, list.ToString(), null).ConfigureAwait(false);
                    return;
                }

                if (path.EndsWith("/chat/completions", StringComparison.Ordinal)) req.Provider = "openai";
                else if (path.EndsWith("/messages", StringComparison.Ordinal)) req.Provider = "anthropic";
                else if (path.Contains(":generateContent", StringComparison.Ordinal)) req.Provider = "gemini";
                else
                {
                    StubReply? other = OtherRoutes?.Invoke(path);
                    if (other != null) await WriteAsync(ctx, other.StatusCode ?? 200, other.RawBody ?? "{}", null).ConfigureAwait(false);
                    else await WriteAsync(ctx, 404, "{\"error\":\"not found\"}", null).ConfigureAwait(false);
                    return;
                }

                try
                {
                    using (JsonDocument doc = JsonDocument.Parse(body))
                    {
                        if (req.Provider == "openai") ParseOpenAi(doc.RootElement, req);
                        else if (req.Provider == "anthropic") ParseAnthropic(doc.RootElement, req);
                        else ParseGemini(doc.RootElement, req, path);
                    }
                }
                catch (JsonException)
                {
                    await WriteAsync(ctx, 400, "{\"error\":\"bad json\"}", null).ConfigureAwait(false);
                    return;
                }

                lock (_Lock) _Requests.Add(req);
                StubReply reply;
                try
                {
                    reply = Responder(req);
                }
                catch (Exception ex)
                {
                    await WriteAsync(ctx, 500, "{\"error\":\"responder failed: " + ex.GetType().Name + "\"}", null).ConfigureAwait(false);
                    return;
                }

                if (reply.DelayMs > 0)
                {
                    try
                    {
                        await Task.Delay(reply.DelayMs, _Cts.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                }

                int status = reply.StatusCode ?? 200;
                string responseBody;
                if (reply.RawBody != null) responseBody = reply.RawBody;
                else if (status != 200) responseBody = "{\"error\":{\"message\":\"stub error " + status.ToString(CultureInfo.InvariantCulture) + "\"}}";
                else if (req.Provider == "openai") responseBody = BuildOpenAi(req, reply);
                else if (req.Provider == "anthropic") responseBody = BuildAnthropic(req, reply);
                else responseBody = BuildGemini(req, reply);
                await WriteAsync(ctx, status, responseBody, reply.RetryAfterSeconds).ConfigureAwait(false);
            }
            catch (Exception)
            {
                try
                {
                    ctx.Response.Abort();
                }
                catch (Exception)
                {
                    // The client is gone.
                }
            }
        }

        private async Task HandleNativeAsync(HttpListenerContext ctx, StubRequest req, string route)
        {
            bool get = String.Equals(ctx.Request.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase);
            StubReply? reply = null;
            bool stream = false;
            if (route == "tags" && get)
            {
                req.Provider = "models";
                JsonArray models = new JsonArray();
                foreach (string id in Models) models.Add((JsonNode)new JsonObject { ["name"] = id, ["model"] = id, ["size"] = 1, ["details"] = new JsonObject { ["parameter_size"] = "8.0B", ["quantization_level"] = "Q4_K_M" } });
                reply = ModelsReply ?? new StubReply { RawBody = new JsonObject { ["models"] = models }.ToJsonString() };
            }
            else if (route == "chat" && !get)
            {
                req.Provider = "ollama";
                using (JsonDocument doc = JsonDocument.Parse(req.RawBody))
                {
                    ParseOllama(doc.RootElement, req);
                    JsonElement said = Prop(doc.RootElement, "stream");
                    stream = said.ValueKind != JsonValueKind.False;
                }
                reply = Responder(req);
            }
            else reply = OtherRoutes?.Invoke(req.Path);

            if (reply == null)
            {
                await WriteAsync(ctx, 404, "{\"error\":\"not found\"}", null).ConfigureAwait(false);
                return;
            }
            if (reply.DelayMs > 0) await Task.Delay(reply.DelayMs, _Cts.Token).ConfigureAwait(false);
            int status = reply.StatusCode ?? 200;
            if (status != 200 || reply.RawBody != null)
            {
                await WriteAsync(ctx, status, reply.RawBody ?? "{\"error\":\"stub error " + status.ToString(CultureInfo.InvariantCulture) + "\"}", reply.RetryAfterSeconds).ConfigureAwait(false);
                return;
            }
            List<JsonObject> documents = BuildOllama(req, reply, stream);
            if (!stream)
            {
                await WriteAsync(ctx, 200, documents[0].ToJsonString(), null).ConfigureAwait(false);
                return;
            }
            ctx.Response.StatusCode = 200;
            ctx.Response.ContentType = "application/x-ndjson";
            ctx.Response.SendChunked = true;
            foreach (JsonObject document in documents)
            {
                byte[] line = Encoding.UTF8.GetBytes(document.ToJsonString() + "\n");
                await ctx.Response.OutputStream.WriteAsync(line, 0, line.Length).ConfigureAwait(false);
                await ctx.Response.OutputStream.FlushAsync().ConfigureAwait(false);
            }
            ctx.Response.Close();
        }

        private static async Task WriteAsync(HttpListenerContext ctx, int status, string body, int? retryAfter)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(body);
            ctx.Response.StatusCode = status;
            ctx.Response.ContentType = "application/json";
            if (retryAfter != null) ctx.Response.Headers["Retry-After"] = retryAfter.Value.ToString(CultureInfo.InvariantCulture);
            ctx.Response.ContentLength64 = bytes.Length;
            await ctx.Response.OutputStream.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
            ctx.Response.Close();
        }

        private static string Str(JsonElement el, string name)
        {
            JsonElement v;
            if (el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out v) && v.ValueKind == JsonValueKind.String) return v.GetString() ?? "";
            return "";
        }

        private static JsonElement Prop(JsonElement el, string name)
        {
            JsonElement v;
            if (el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out v)) return v;
            return default(JsonElement);
        }

        private static void ParseOpenAi(JsonElement root, StubRequest req)
        {
            req.Model = Str(root, "model");
            JsonElement msgs = Prop(root, "messages");
            if (msgs.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement m in msgs.EnumerateArray())
                {
                    string role = Str(m, "role");
                    string content = Str(m, "content");
                    if (role == "system")
                    {
                        req.System = req.System == null ? content : req.System + "\n\n" + content;
                    }
                    else if (role == "user")
                    {
                        req.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = content });
                    }
                    else if (role == "assistant")
                    {
                        ChatMessage cm = new ChatMessage { Role = MessageRoleEnum.Assistant, Content = content };
                        JsonElement calls = Prop(m, "tool_calls");
                        if (calls.ValueKind == JsonValueKind.Array)
                        {
                            cm.ToolCalls = new List<ToolCall>();
                            foreach (JsonElement c in calls.EnumerateArray())
                            {
                                JsonElement fn = Prop(c, "function");
                                cm.ToolCalls.Add(new ToolCall { Id = Str(c, "id"), Name = Str(fn, "name"), ArgumentsJson = Str(fn, "arguments") });
                            }
                        }
                        req.Messages.Add(cm);
                    }
                    else if (role == "tool")
                    {
                        req.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Tool, Content = content, ToolCallId = Str(m, "tool_call_id"), Name = Str(m, "name") });
                    }
                }
            }
            JsonElement tools = Prop(root, "tools");
            if (tools.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement t in tools.EnumerateArray())
                {
                    JsonElement fn = Prop(t, "function");
                    JsonElement p = Prop(fn, "parameters");
                    req.Tools.Add(new ToolDefinition { Name = Str(fn, "name"), Description = Str(fn, "description"), ParametersSchemaJson = p.ValueKind == JsonValueKind.Undefined ? "{}" : p.GetRawText() });
                }
            }
        }

        // Arguments must be an object and a tool result must name its tool, as the API documents. Anything else becomes a visible fault.
        private static void ParseOllama(JsonElement root, StubRequest req)
        {
            req.Model = Str(root, "model");
            JsonElement messages = Prop(root, "messages");
            if (messages.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement m in messages.EnumerateArray())
                {
                    string role = Str(m, "role");
                    string content = Str(m, "content");
                    if (role == "system") req.System = req.System == null ? content : req.System + "\n\n" + content;
                    else if (role == "user") req.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = content });
                    else if (role == "tool")
                    {
                        string name = Str(m, "tool_name");
                        if (name.Length < 1) throw new InvalidOperationException("A tool result has no tool_name.");
                        req.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Tool, Content = content, Name = name, ToolCallId = Str(m, "tool_call_id") });
                    }
                    else
                    {
                        ChatMessage said = new ChatMessage { Role = MessageRoleEnum.Assistant, Content = content };
                        JsonElement calls = Prop(m, "tool_calls");
                        if (calls.ValueKind == JsonValueKind.Array)
                        {
                            said.ToolCalls = new List<ToolCall>();
                            foreach (JsonElement c in calls.EnumerateArray())
                            {
                                JsonElement fn = Prop(c, "function");
                                JsonElement arguments = Prop(fn, "arguments");
                                if (arguments.ValueKind != JsonValueKind.Object) throw new InvalidOperationException("Arguments are not an object.");
                                said.ToolCalls.Add(new ToolCall { Id = Str(c, "id"), Name = Str(fn, "name"), ArgumentsJson = arguments.GetRawText() });
                            }
                        }
                        req.Messages.Add(said);
                    }
                }
            }
            JsonElement tools = Prop(root, "tools");
            if (tools.ValueKind != JsonValueKind.Array) return;
            foreach (JsonElement t in tools.EnumerateArray())
            {
                JsonElement fn = Prop(t, "function");
                JsonElement p = Prop(fn, "parameters");
                req.Tools.Add(new ToolDefinition { Name = Str(fn, "name"), Description = Str(fn, "description"), ParametersSchemaJson = p.ValueKind == JsonValueKind.Undefined ? "{}" : p.GetRawText() });
            }
        }

        // One document, or the pieces of a stream: thinking, the text in two halves, each call alone, and the end with the counts.
        private static List<JsonObject> BuildOllama(StubRequest req, StubReply reply, bool stream)
        {
            List<JsonObject> messages = new List<JsonObject>();
            JsonObject whole = new JsonObject { ["role"] = "assistant", ["content"] = reply.Content };
            if (reply.Thinking != null)
            {
                whole["thinking"] = reply.Thinking;
                messages.Add(new JsonObject { ["role"] = "assistant", ["content"] = "", ["thinking"] = reply.Thinking });
            }
            int half = reply.Content.Length / 2;
            if (half > 0 && Char.IsLowSurrogate(reply.Content[half])) half++;
            foreach (string part in new string[] { reply.Content.Substring(0, half), reply.Content.Substring(half) })
                if (part.Length > 0) messages.Add(new JsonObject { ["role"] = "assistant", ["content"] = part });
            JsonArray calls = new JsonArray();
            foreach (ToolCall tc in reply.ToolCalls)
            {
                JsonObject call = new JsonObject { ["function"] = new JsonObject { ["index"] = calls.Count, ["name"] = tc.Name, ["arguments"] = ArgsNode(tc.ArgumentsJson) } };
                calls.Add((JsonNode)call);
                messages.Add(new JsonObject { ["role"] = "assistant", ["content"] = "", ["tool_calls"] = new JsonArray(call.DeepClone()) });
            }
            if (calls.Count > 0) whole["tool_calls"] = calls;
            if (stream) messages.Add(new JsonObject { ["role"] = "assistant", ["content"] = "" });
            else messages = new List<JsonObject> { whole };
            List<JsonObject> ret = new List<JsonObject>();
            TokenUsage usage = UsageOf(reply);
            for (int i = 0; i < messages.Count; i++)
            {
                JsonObject document = new JsonObject { ["model"] = reply.ServedModel ?? req.Model, ["created_at"] = "2026-12-31T10:00:00Z", ["message"] = messages[i], ["done"] = i == messages.Count - 1 };
                if (i == messages.Count - 1)
                {
                    document["done_reason"] = "stop";
                    document["total_duration"] = 9000000;
                    document["prompt_eval_count"] = usage.InputTokens;
                    document["eval_count"] = usage.OutputTokens;
                    document["eval_duration"] = 5000000;
                }
                ret.Add(document);
            }
            return ret;
        }

        private static void ParseAnthropic(JsonElement root, StubRequest req)
        {
            req.Model = Str(root, "model");
            JsonElement sys = Prop(root, "system");
            if (sys.ValueKind == JsonValueKind.String) req.System = sys.GetString();
            else if (sys.ValueKind == JsonValueKind.Array) req.System = String.Join("\n\n", sys.EnumerateArray().Select(b => Str(b, "text")));
            JsonElement msgs = Prop(root, "messages");
            if (msgs.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement m in msgs.EnumerateArray())
                {
                    string role = Str(m, "role");
                    JsonElement content = Prop(m, "content");
                    if (content.ValueKind == JsonValueKind.String)
                    {
                        req.Messages.Add(new ChatMessage { Role = role == "assistant" ? MessageRoleEnum.Assistant : MessageRoleEnum.User, Content = content.GetString() ?? "" });
                        continue;
                    }
                    if (content.ValueKind != JsonValueKind.Array) continue;
                    StringBuilder text = new StringBuilder();
                    List<ToolCall> calls = new List<ToolCall>();
                    foreach (JsonElement b in content.EnumerateArray())
                    {
                        string type = Str(b, "type");
                        if (type == "text") text.Append(Str(b, "text"));
                        else if (type == "tool_use") calls.Add(new ToolCall { Id = Str(b, "id"), Name = Str(b, "name"), ArgumentsJson = Prop(b, "input").ValueKind == JsonValueKind.Undefined ? "{}" : Prop(b, "input").GetRawText() });
                        else if (type == "tool_result")
                        {
                            JsonElement c = Prop(b, "content");
                            string ct = c.ValueKind == JsonValueKind.String ? (c.GetString() ?? "") : (c.ValueKind == JsonValueKind.Array ? String.Join("", c.EnumerateArray().Select(x => Str(x, "text"))) : "");
                            req.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Tool, Content = ct, ToolCallId = Str(b, "tool_use_id") });
                        }
                    }
                    if (role == "assistant")
                        req.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = text.ToString(), ToolCalls = calls.Count > 0 ? calls : null });
                    else if (text.Length > 0 && text.ToString().Trim().Length > 0)
                        req.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = text.ToString() });
                }
            }
            JsonElement tools = Prop(root, "tools");
            if (tools.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement t in tools.EnumerateArray())
                {
                    JsonElement p = Prop(t, "input_schema");
                    req.Tools.Add(new ToolDefinition { Name = Str(t, "name"), Description = Str(t, "description"), ParametersSchemaJson = p.ValueKind == JsonValueKind.Undefined ? "{}" : p.GetRawText() });
                }
            }
        }

        private static void ParseGemini(JsonElement root, StubRequest req, string path)
        {
            int start = path.IndexOf("/models/", StringComparison.Ordinal);
            int end = path.IndexOf(":generateContent", StringComparison.Ordinal);
            if (start >= 0 && end > start) req.Model = Uri.UnescapeDataString(path.Substring(start + 8, end - start - 8));
            JsonElement si = Prop(root, "systemInstruction");
            JsonElement siParts = Prop(si, "parts");
            if (siParts.ValueKind == JsonValueKind.Array) req.System = String.Join("", siParts.EnumerateArray().Select(p => Str(p, "text")));
            JsonElement contents = Prop(root, "contents");
            int callIndex = 0;
            if (contents.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement c in contents.EnumerateArray())
                {
                    string role = Str(c, "role");
                    JsonElement parts = Prop(c, "parts");
                    if (parts.ValueKind != JsonValueKind.Array) continue;
                    StringBuilder text = new StringBuilder();
                    List<ToolCall> calls = new List<ToolCall>();
                    foreach (JsonElement p in parts.EnumerateArray())
                    {
                        text.Append(Str(p, "text"));
                        JsonElement fc = Prop(p, "functionCall");
                        if (fc.ValueKind == JsonValueKind.Object)
                        {
                            JsonElement args = Prop(fc, "args");
                            calls.Add(new ToolCall { Id = "call_" + callIndex.ToString(CultureInfo.InvariantCulture), Name = Str(fc, "name"), ArgumentsJson = args.ValueKind == JsonValueKind.Undefined ? "{}" : args.GetRawText() });
                            callIndex++;
                        }
                        JsonElement fr = Prop(p, "functionResponse");
                        if (fr.ValueKind == JsonValueKind.Object)
                        {
                            JsonElement resp = Prop(fr, "response");
                            string content = Str(resp, "content");
                            if (content.Length == 0 && resp.ValueKind != JsonValueKind.Undefined) content = resp.GetRawText();
                            req.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Tool, Content = content, Name = Str(fr, "name") });
                        }
                    }
                    if (role == "model")
                        req.Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = text.ToString(), ToolCalls = calls.Count > 0 ? calls : null });
                    else if (text.ToString().Trim().Length > 0)
                        req.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = text.ToString() });
                }
            }
            JsonElement tools = Prop(root, "tools");
            if (tools.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement t in tools.EnumerateArray())
                {
                    JsonElement decls = Prop(t, "functionDeclarations");
                    if (decls.ValueKind != JsonValueKind.Array) continue;
                    foreach (JsonElement d in decls.EnumerateArray())
                    {
                        JsonElement p = Prop(d, "parameters");
                        req.Tools.Add(new ToolDefinition { Name = Str(d, "name"), Description = Str(d, "description"), ParametersSchemaJson = p.ValueKind == JsonValueKind.Undefined ? "{}" : p.GetRawText() });
                    }
                }
            }
        }

        private static TokenUsage UsageOf(StubReply reply)
        {
            return reply.Usage ?? new TokenUsage { InputTokens = 10, OutputTokens = 5 };
        }

        private static JsonNode ArgsNode(string json)
        {
            try
            {
                JsonNode? n = JsonNode.Parse(String.IsNullOrWhiteSpace(json) ? "{}" : json);
                return n ?? new JsonObject();
            }
            catch (JsonException)
            {
                return new JsonObject();
            }
        }

        private static string BuildOpenAi(StubRequest req, StubReply reply)
        {
            JsonObject message = new JsonObject();
            message["role"] = "assistant";
            message["content"] = reply.Content;
            if (reply.ToolCalls.Count > 0)
            {
                JsonArray calls = new JsonArray();
                foreach (ToolCall tc in reply.ToolCalls)
                {
                    JsonObject fn = new JsonObject();
                    fn["name"] = tc.Name;
                    fn["arguments"] = tc.ArgumentsJson;
                    JsonObject call = new JsonObject();
                    call["id"] = tc.Id;
                    call["type"] = "function";
                    call["function"] = fn;
                    calls.Add((JsonNode)call);
                }
                message["tool_calls"] = calls;
            }
            JsonObject choice = new JsonObject();
            choice["index"] = 0;
            choice["message"] = message;
            choice["finish_reason"] = reply.ToolCalls.Count > 0 ? "tool_calls" : "stop";
            TokenUsage u = UsageOf(reply);
            JsonObject usage = new JsonObject();
            usage["prompt_tokens"] = u.InputTokens;
            usage["completion_tokens"] = u.OutputTokens;
            JsonObject root = new JsonObject();
            root["id"] = "chatcmpl-stub";
            root["object"] = "chat.completion";
            root["model"] = reply.ServedModel ?? req.Model;
            root["choices"] = new JsonArray((JsonNode)choice);
            root["usage"] = usage;
            return root.ToJsonString();
        }

        private static string BuildAnthropic(StubRequest req, StubReply reply)
        {
            JsonArray content = new JsonArray();
            if (!String.IsNullOrEmpty(reply.Content))
            {
                JsonObject t = new JsonObject();
                t["type"] = "text";
                t["text"] = reply.Content;
                content.Add((JsonNode)t);
            }
            foreach (ToolCall tc in reply.ToolCalls)
            {
                JsonObject u = new JsonObject();
                u["type"] = "tool_use";
                u["id"] = tc.Id;
                u["name"] = tc.Name;
                u["input"] = ArgsNode(tc.ArgumentsJson);
                content.Add((JsonNode)u);
            }
            TokenUsage us = UsageOf(reply);
            JsonObject usage = new JsonObject();
            usage["input_tokens"] = us.InputTokens;
            usage["output_tokens"] = us.OutputTokens;
            JsonObject root = new JsonObject();
            root["id"] = "msg_stub";
            root["type"] = "message";
            root["role"] = "assistant";
            root["model"] = reply.ServedModel ?? req.Model;
            root["content"] = content;
            root["stop_reason"] = reply.ToolCalls.Count > 0 ? "tool_use" : "end_turn";
            root["usage"] = usage;
            return root.ToJsonString();
        }

        private static string BuildGemini(StubRequest req, StubReply reply)
        {
            JsonArray parts = new JsonArray();
            if (!String.IsNullOrEmpty(reply.Content))
            {
                JsonObject t = new JsonObject();
                t["text"] = reply.Content;
                parts.Add((JsonNode)t);
            }
            foreach (ToolCall tc in reply.ToolCalls)
            {
                JsonObject fc = new JsonObject();
                fc["name"] = tc.Name;
                fc["args"] = ArgsNode(tc.ArgumentsJson);
                JsonObject p = new JsonObject();
                p["functionCall"] = fc;
                parts.Add((JsonNode)p);
            }
            JsonObject content = new JsonObject();
            content["role"] = "model";
            content["parts"] = parts;
            JsonObject cand = new JsonObject();
            cand["content"] = content;
            cand["finishReason"] = "STOP";
            TokenUsage us = UsageOf(reply);
            JsonObject usage = new JsonObject();
            usage["promptTokenCount"] = us.InputTokens;
            usage["candidatesTokenCount"] = us.OutputTokens;
            JsonObject root = new JsonObject();
            root["candidates"] = new JsonArray((JsonNode)cand);
            root["usageMetadata"] = usage;
            root["modelVersion"] = reply.ServedModel ?? req.Model;
            return root.ToJsonString();
        }
    }
}
