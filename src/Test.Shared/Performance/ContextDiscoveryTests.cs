namespace Test.Shared.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Hosting;
    using Touchstone.Core;
    using Waffle.Performance;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Context discovery against the response shapes of the supported servers.
    /// </summary>
    public static class ContextDiscoveryTests
    {
        private const string _Suite = "ContextDiscovery";
        private const string _Model = "org/model-a";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Context window discovery", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "ModelList", "A limit in the model list needs no other request", ModelListAsync),
                new TestCaseDescriptor(_Suite, "Ollama", "Ollama: the loaded size wins over num_ctx, which wins over the model's maximum", OllamaAsync),
                new TestCaseDescriptor(_Suite, "LlamaCpp", "llama.cpp: the slot size of /props wins over the training size", LlamaCppAsync),
                new TestCaseDescriptor(_Suite, "LmStudio", "LM Studio: the loaded length wins over the maximum", LmStudioAsync),
                new TestCaseDescriptor(_Suite, "TextGenerationInference", "text-generation-inference: /info gives the total", TextGenerationAsync),
                new TestCaseDescriptor(_Suite, "Nothing", "An endpoint that says nothing, or nonsense, gives a reason", NothingAsync),
                new TestCaseDescriptor(_Suite, "ModelMatch", "Another model's limit is never used", ModelMatchAsync),
                new TestCaseDescriptor(_Suite, "BadNumbers", "Zero, negative, text and huge sizes are ignored", BadNumbersAsync),
                new TestCaseDescriptor(_Suite, "Authentication", "Lookups carry the key, and no reason repeats it", AuthenticationAsync),
                new TestCaseDescriptor(_Suite, "Cancel", "Canceling is a cancellation, not an empty report", CancelAsync),
                new TestCaseDescriptor(_Suite, "DetectUnchanged", "DetectContextWindowAsync keeps its 0.1.0 answer and requests", DetectUnchangedAsync)
            });
        }

        private static OpenAiCompatibleSubject Subject(PacedModelServer server)
        {
            return new OpenAiCompatibleSubject(new ApiSubjectOptions { Endpoint = new Uri(server.BaseUrl + "/v1"), Model = _Model, ApiKey = "canary-key-123456" });
        }

        private static async Task<string> DiscoverAsync(Dictionary<string, string> routes, string requests, CancellationToken token, bool ollama = false)
        {
            using (PacedModelServer server = new PacedModelServer(r => routes.ContainsKey(r.Path) ? PacedReply.Json(200, routes[r.Path]) : PacedReply.Json(404, "{\"error\":\"not found\"}")))
            using (OpenAiCompatibleSubject subject = ollama ? new OllamaSubject(new ApiSubjectOptions { Endpoint = new Uri(server.BaseUrl), Model = _Model }) : Subject(server))
            {
                ContextWindowReport report = await subject.DiscoverContextWindowAsync(token).ConfigureAwait(false);
                CoreAssert.Equal(requests, String.Join(" ", server.Requests.Select(q => q.Method + q.Path)), "requests");
                CoreAssert.Equal(report.Findings.Count < 1, report.Reason != null, "a report has either findings or a reason");
                ContextWindowFinding? f = report.Effective();
                return f == null ? report.Reason! : f.Kind + " " + f.Tokens + " " + f.Source;
            }
        }

        private static async Task ModelListAsync(CancellationToken token)
        {
            Dictionary<string, string> shapes = new Dictionary<string, string>
            {
                { "\"max_model_len\":8192", "Served 8192 /v1/models max_model_len" },
                { "\"context_window\":131072", "Served 131072 /v1/models context_window" },
                { "\"context_length\":200000,\"top_provider\":{\"context_length\":65536}", "Served 65536 /v1/models top_provider.context_length" }
            };
            foreach (KeyValuePair<string, string> s in shapes)
            {
                string list = "{\"data\":[{\"id\":\"other\",\"max_model_len\":1},{\"id\":\"" + _Model + "\"," + s.Key + "}]}";
                CoreAssert.Equal(s.Value, await DiscoverAsync(new Dictionary<string, string> { { "/v1/models", list } }, "GET/v1/models", token).ConfigureAwait(false), s.Key);
            }
        }

        private static async Task OllamaAsync(CancellationToken token)
        {
            const string requests = "GET/v1/models POST/api/show GET/api/ps";
            string info = "\"model_info\":{\"general.architecture\":\"qwen3\",\"qwen3.context_length\":262144}";
            Dictionary<string, string> routes = new Dictionary<string, string>
            {
                { "/v1/models", "{\"data\":[{\"id\":\"" + _Model + "\"}]}" },
                { "/api/show", "{" + info + "}" },
                { "/api/ps", "{\"models\":[]}" }
            };
            CoreAssert.Equal("ModelMaximum 262144 /api/show qwen3.context_length", await DiscoverAsync(routes, requests, token).ConfigureAwait(false), "maximum");
            routes["/api/show"] = "{\"parameters\":\"stop \\\"<x>\\\"\\nnum_ctx    16384\\ntemperature 0.6\"," + info + "}";
            CoreAssert.Equal("Setting 16384 /api/show num_ctx", await DiscoverAsync(routes, requests, token).ConfigureAwait(false), "setting");
            routes["/api/ps"] = "{\"models\":[{\"name\":\"other:latest\",\"context_length\":1},{\"name\":\"" + _Model + ":latest\",\"context_length\":32768}]}";
            CoreAssert.Equal("Served 32768 /api/ps context_length", await DiscoverAsync(routes, requests, token).ConfigureAwait(false), "loaded");
            CoreAssert.Equal("Served 32768 /api/ps context_length", await DiscoverAsync(routes, requests, token, true).ConfigureAwait(false), "the Ollama style with an address without a path");
            routes["/api/ps"] = "{\"models\":[{\"name\":\"" + _Model + ":8b\",\"context_length\":32768}]}";
            CoreAssert.Equal("Setting 16384 /api/show num_ctx", await DiscoverAsync(routes, requests, token).ConfigureAwait(false), "another tag is another model");
        }

        private static async Task LlamaCppAsync(CancellationToken token)
        {
            Dictionary<string, string> routes = new Dictionary<string, string>
            {
                { "/v1/models", "{\"data\":[{\"id\":\"/models/a.gguf\",\"meta\":{\"n_ctx_train\":131072}}]}" },
                { "/props", "{\"default_generation_settings\":{\"n_ctx\":4096},\"total_slots\":4}" }
            };
            CoreAssert.Equal("Served 4096 /props default_generation_settings.n_ctx", await DiscoverAsync(routes, "GET/v1/models POST/api/show GET/props", token).ConfigureAwait(false), "slot size");
        }

        private static async Task LmStudioAsync(CancellationToken token)
        {
            string path = "/api/v0/models/" + Uri.EscapeDataString(_Model);
            Dictionary<string, string> routes = new Dictionary<string, string> { { path, "{\"id\":\"" + _Model + "\",\"max_context_length\":32768,\"loaded_context_length\":8192}" } };
            CoreAssert.Equal("Served 8192 /api/v0/models loaded_context_length", await DiscoverAsync(routes, "GET/v1/models POST/api/show GET/props GET" + path, token).ConfigureAwait(false), "loaded length");
        }

        private static async Task TextGenerationAsync(CancellationToken token)
        {
            string all = "GET/v1/models POST/api/show GET/props GET/api/v0/models/" + Uri.EscapeDataString(_Model) + " GET/info";
            Dictionary<string, string> routes = new Dictionary<string, string> { { "/info", "{\"model_id\":\"" + _Model + "\",\"max_input_tokens\":4095,\"max_total_tokens\":4096}" } };
            CoreAssert.Equal("Served 4096 /info max_total_tokens", await DiscoverAsync(routes, all, token).ConfigureAwait(false), "total");
            routes["/info"] = "{\"max_total_tokens\":4096}";
            CoreAssert.True((await DiscoverAsync(routes, all, token).ConfigureAwait(false)).Contains("does not report", StringComparison.Ordinal), "an unrelated /info page was trusted");
        }

        private static async Task NothingAsync(CancellationToken token)
        {
            foreach (string body in new string[] { "{}", "<html>welcome</html>", "[]", "", "{\"data\":{},\"models\":5,\"parameters\":7,\"model_info\":[],\"default_generation_settings\":\"x\"}", "{\"data\":[null,3,{\"id\":5}],\"models\":[null,{}]}" })
            {
                using (PacedModelServer server = new PacedModelServer(r => PacedReply.Json(200, body)))
                using (OpenAiCompatibleSubject subject = Subject(server))
                {
                    ContextWindowReport report = await subject.DiscoverContextWindowAsync(token).ConfigureAwait(false);
                    CoreAssert.True(report.Findings.Count == 0 && report.Effective() == null && report.Reason!.Contains("does not report", StringComparison.Ordinal), "body " + body + ": " + report.Reason);
                }
            }
        }

        private static async Task ModelMatchAsync(CancellationToken token)
        {
            using (PacedModelServer server = new PacedModelServer(r => r.Path == "/v1/models" ? PacedReply.Json(200, "{\"data\":[{\"id\":\"x\",\"max_model_len\":10},{\"id\":\"y\",\"max_model_len\":20}]}") : PacedReply.Json(404, "{}")))
            using (OpenAiCompatibleSubject subject = Subject(server))
            {
                CoreAssert.Equal(0, (await subject.DiscoverContextWindowAsync(token).ConfigureAwait(false)).Findings.Count, "findings of other models");
            }
        }

        private static async Task BadNumbersAsync(CancellationToken token)
        {
            foreach (string value in new string[] { "0", "-1", "\"8192\"", "null", "99999999999", "4096.5", "true" })
            {
                using (PacedModelServer server = new PacedModelServer(r => r.Path == "/v1/models" ? PacedReply.Json(200, "{\"data\":[{\"id\":\"" + _Model + "\",\"max_model_len\":" + value + "}]}") : PacedReply.Json(404, "{}")))
                using (OpenAiCompatibleSubject subject = Subject(server))
                {
                    CoreAssert.Equal(0, (await subject.DiscoverContextWindowAsync(token).ConfigureAwait(false)).Findings.Count, "accepted " + value);
                }
            }
        }

        private static async Task AuthenticationAsync(CancellationToken token)
        {
            string url;
            using (PacedModelServer server = new PacedModelServer(r => PacedReply.Json(401, "{\"error\":\"bad key canary-key-123456\"}")))
            using (OpenAiCompatibleSubject subject = Subject(server))
            {
                url = server.BaseUrl;
                ContextWindowReport report = await subject.DiscoverContextWindowAsync(token).ConfigureAwait(false);
                CoreAssert.True(server.Requests.All(q => q.Headers.Contains("Authorization: Bearer canary-key-123456", StringComparison.OrdinalIgnoreCase)), "a lookup was sent without the key");
                CoreAssert.True(!report.Reason!.Contains("canary", StringComparison.Ordinal), report.Reason);
            }
            using (OpenAiCompatibleSubject subject = new OpenAiCompatibleSubject(new ApiSubjectOptions { Endpoint = new Uri(url + "/v1"), Model = _Model }))
            {
                CoreAssert.True((await subject.DiscoverContextWindowAsync(token).ConfigureAwait(false)).Reason!.StartsWith("the endpoint could not be reached", StringComparison.Ordinal), "a closed port");
            }
        }

        private static async Task CancelAsync(CancellationToken token)
        {
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (PacedModelServer server = new PacedModelServer(r => new PacedReply(200, "application/json", 0, new List<ScriptedChunk> { ScriptedChunk.Text("{", -1) })))
            using (OpenAiCompatibleSubject subject = Subject(server))
            {
                cts.CancelAfter(100);
                bool canceled = false;
                try
                {
                    await subject.DiscoverContextWindowAsync(cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    canceled = true;
                }
                CoreAssert.True(canceled, "no cancellation");
            }
        }

        private static async Task DetectUnchangedAsync(CancellationToken token)
        {
            Dictionary<string, string> routes = new Dictionary<string, string>
            {
                { "/v1/models", "{\"data\":[{\"id\":\"" + _Model + "\",\"max_model_len\":5}]}" },
                { "/api/show", "{\"parameters\":\"num_ctx 16384\",\"model_info\":{\"a.context_length\":262144}}" }
            };
            using (PacedModelServer server = new PacedModelServer(r => routes.ContainsKey(r.Path) ? PacedReply.Json(200, routes[r.Path]) : PacedReply.Json(404, "{}")))
            using (OpenAiCompatibleSubject subject = Subject(server))
            {
                CoreAssert.Equal((int?)262144, await subject.DetectContextWindowAsync(token).ConfigureAwait(false), "model size first");
                routes["/api/show"] = "{\"parameters\":\"num_ctx 16384\"}";
                CoreAssert.Equal((int?)16384, await subject.DetectContextWindowAsync(token).ConfigureAwait(false), "then num_ctx");
                routes.Remove("/api/show");
                CoreAssert.True(await subject.DetectContextWindowAsync(token).ConfigureAwait(false) == null, "no other route, which would change the cases of an existing run");
                CoreAssert.True(server.Requests.All(q => q.Path == "/api/show"), "extra requests");
            }
        }
    }
}
