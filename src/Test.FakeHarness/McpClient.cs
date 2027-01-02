namespace Test.FakeHarness
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// The smallest MCP client that behaves like those of the real harnesses: it tries the protocol revision without a handshake
    /// first, falls back to initialize, lists the tools, and then plays a script.
    /// The script is the JSON file in FAKE_HARNESS_SCRIPT: an array of turns, each an array of steps. Steps:
    /// {"call":name,"args":value} calls a tool, {"parallel":[calls]} makes several calls at once, {"say":text} adds to the final
    /// message ({last} is the last result, {tools} the names of the tools), {"exit":code} ends at once, {"sleep":seconds} hangs,
    /// {"sleepOnce":seconds} hangs only the first time, {"raw":method} sends another request.
    /// </summary>
    internal sealed class McpClient : IDisposable
    {
        private readonly HttpClient _Http = new HttpClient(new SocketsHttpHandler { UseProxy = false });
        private readonly string _Url;
        private int _Id = 0;
        private bool _Modern = true;
        private string _Last = "";
        private string _Tools = "";

        internal McpClient(string configFile, bool tokenInPath)
        {
            JsonNode config = JsonNode.Parse(File.ReadAllText(configFile))!;
            _Url = (string)config[tokenInPath ? "urlWithToken" : "url"]!;
            if (!tokenInPath) _Http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Environment.GetEnvironmentVariable("CASETOOLS_TOKEN") ?? "");
            _Http.DefaultRequestHeaders.Accept.ParseAdd("application/json, text/event-stream");
        }

        public void Dispose()
        {
            _Http.Dispose();
        }

        internal async Task<int> PlayAsync(string scriptFile)
        {
            await ConnectAsync().ConfigureAwait(false);
            string counter = Path.Combine(".waffle", "fake-turn");
            int turn = File.Exists(counter) ? Int32.Parse(File.ReadAllText(counter), System.Globalization.CultureInfo.InvariantCulture) : 0;
            StringBuilder said = new StringBuilder();
            foreach (JsonNode? step in JsonNode.Parse(File.ReadAllText(scriptFile))!.AsArray()[turn]!.AsArray())
            {
                JsonObject s = step!.AsObject();
                if (s["call"] != null) _Last = await CallAsync(s).ConfigureAwait(false);
                if (s["parallel"] != null) _Last = String.Join("|", await Task.WhenAll(s["parallel"]!.AsArray().Select(c => CallAsync(c!.AsObject()))).ConfigureAwait(false));
                if (s["raw"] != null) _Last = (await SendAsync((string)s["raw"]!, new JsonObject()).ConfigureAwait(false)).ToJsonString();
                if (s["say"] != null) said.Append(((string)s["say"]!).Replace("{last}", _Last, StringComparison.Ordinal).Replace("{tools}", _Tools, StringComparison.Ordinal));
                if (s["exit"] != null) return (int)s["exit"]!;
                if (s["sleep"] != null) Thread.Sleep(TimeSpan.FromSeconds((int)s["sleep"]!));
                if (s["sleepOnce"] != null && !File.Exists("slept"))
                {
                    File.WriteAllText("slept", "");
                    Thread.Sleep(TimeSpan.FromSeconds((int)s["sleepOnce"]!));
                }
            }
            File.WriteAllText(counter, (turn + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
            Console.WriteLine(said.ToString());
            return 0;
        }

        internal async Task ConnectAsync()
        {
            using (HttpResponseMessage probe = await PostAsync("server/discover", new JsonObject()).ConfigureAwait(false))
                if ((int)probe.StatusCode != 400 || (await probe.Content.ReadAsStringAsync().ConfigureAwait(false)).Length > 0) throw new InvalidOperationException("The probe got " + (int)probe.StatusCode + ".");
            _Modern = false;
            JsonNode start = await SendAsync("initialize", new JsonObject { ["protocolVersion"] = "2025-11-25", ["capabilities"] = new JsonObject(), ["clientInfo"] = new JsonObject { ["name"] = "fake", ["version"] = "1" } }).ConfigureAwait(false);
            if (start["result"]?["capabilities"]?["tools"] == null) throw new InvalidOperationException("The server offers no tools.");
            using (HttpResponseMessage ready = await PostAsync("notifications/initialized", null).ConfigureAwait(false))
                if ((int)ready.StatusCode != 202) throw new InvalidOperationException("The notification got " + (int)ready.StatusCode + ".");
            using (HttpResponseMessage stream = await _Http.GetAsync(_Url).ConfigureAwait(false))
                if ((int)stream.StatusCode != 405) throw new InvalidOperationException("The stream got " + (int)stream.StatusCode + ".");
            JsonNode list = await SendAsync("tools/list", new JsonObject()).ConfigureAwait(false);
            _Tools = String.Join(",", list["result"]!["tools"]!.AsArray().Select(t => (string)t!["name"]!));
        }

        private async Task<string> CallAsync(JsonObject call)
        {
            JsonNode answer = await SendAsync("tools/call", new JsonObject { ["name"] = (string)call["call"]!, ["arguments"] = call["args"]?.DeepClone() }).ConfigureAwait(false);
            JsonNode? result = answer["result"];
            if (result == null) return "rpc " + answer["error"]!.ToJsonString();
            return ((bool)result["isError"]! ? "E:" : "") + (string)result["content"]![0]!["text"]!;
        }

        private async Task<JsonNode> SendAsync(string method, JsonObject parameters)
        {
            using (HttpResponseMessage response = await PostAsync(method, parameters).ConfigureAwait(false))
            {
                string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (!response.IsSuccessStatusCode) throw new InvalidOperationException(method + " got " + (int)response.StatusCode + " " + body);
                return JsonNode.Parse(body)!;
            }
        }

        private async Task<HttpResponseMessage> PostAsync(string method, JsonObject? parameters)
        {
            JsonObject message = new JsonObject { ["jsonrpc"] = "2.0", ["method"] = method };
            if (parameters != null)
            {
                message["id"] = Interlocked.Increment(ref _Id);
                message["params"] = parameters;
            }
            using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, _Url))
            {
                request.Content = new StringContent(message.ToJsonString(), Encoding.UTF8, "application/json");
                request.Headers.Add("MCP-Protocol-Version", _Modern ? "2026-07-28" : "2025-11-25");
                return await _Http.SendAsync(request).ConfigureAwait(false);
            }
        }
    }
}
