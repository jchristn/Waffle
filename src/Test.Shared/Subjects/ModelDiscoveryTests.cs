namespace Test.Shared.Subjects
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle.Exceptions;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Suite for ModelDiscovery: listing the models an endpoint serves.
    /// </summary>
    public static class ModelDiscoveryTests
    {
        /// <summary>
        /// Subjects.ModelDiscovery.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            const string s = "Subjects-ModelDiscovery";
            return new TestSuiteDescriptor(s, "Model discovery", new List<TestCaseDescriptor>
            {
                SuiteHelper.Case(s, "OpenAiList", "OpenAI-compatible endpoints list data[].id, sorted, with the bearer key", OpenAiList),
                SuiteHelper.Case(s, "OllamaList", "Ollama lists its models with and without /v1 in the address, and without a key", OllamaList),
                SuiteHelper.Case(s, "OllamaAddress", "Ollama has its own name and default address, and only an address without a path is completed", OllamaAddress),
                SuiteHelper.Case(s, "OllamaCalls", "Calls use the completed address", OllamaCalls),
                SuiteHelper.Case(s, "GeminiList", "Gemini lists models[].name without the models/ prefix", GeminiList),
                SuiteHelper.Case(s, "AnthropicHeaders", "Anthropic listing sends the version header", AnthropicHeaders),
                SuiteHelper.Case(s, "Refusals", "Non-API specs are refused and an unreachable server is a subject error", Refusals)
            }, null, null);
        }

        private static Func<string, string?> Env(string name, string value)
        {
            return n => n == name ? value : null;
        }

        private static async Task OpenAiList(CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(null))
            {
                server.Models = new List<string> { "zeta:1b", "alpha:7b" };
                SubjectSpec spec = new SubjectSpec { Provider = "openai", Endpoint = server.OpenAiEndpoint.ToString(), ApiKeyEnv = "K" };
                List<string> ids = await ModelDiscovery.ListAsync(spec, Env("K", "secret-1"), ct).ConfigureAwait(false);
                TestAssert.Equal("alpha:7b,zeta:1b", String.Join(",", ids), "ids");
                StubRequest req = server.Requests.Last();
                TestAssert.Equal("/v1/models", req.Path, "path");
                TestAssert.Contains(req.Headers["authorization"], "secret-1", "bearer key");
                TestAssert.Equal("", spec.Model, "the caller's spec is not changed");
            }
        }

        private static async Task OllamaList(CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(null))
            {
                server.Models = new List<string> { "gemma3:4b" };
                string full = server.OpenAiEndpoint.ToString().TrimEnd('/');
                string root = server.OpenAiEndpoint.GetLeftPart(UriPartial.Authority);
                foreach (string address in new string[] { full, full + "/", root, root + "/" })
                {
                    List<string> ids = await ModelDiscovery.ListAsync(new SubjectSpec { Provider = "ollama", Endpoint = address }, n => null, ct).ConfigureAwait(false);
                    TestAssert.Equal("gemma3:4b", String.Join(",", ids), address);
                    TestAssert.Equal("/v1/models", server.Requests.Last().Path, "path for " + address);
                    TestAssert.True(!server.Requests.Last().Headers.ContainsKey("authorization"), "no key is sent");
                }
            }
        }

        private static Task OllamaAddress(CancellationToken ct)
        {
            Dictionary<string, string> expected = new Dictionary<string, string>
            {
                { "", "http://127.0.0.1:11434/v1" },
                { "http://host.docker.internal:11434", "http://host.docker.internal:11434/v1" },
                { "https://models.example.com", "https://models.example.com/v1" },
                { "http://[::1]:11434/", "http://[::1]:11434/v1" },
                { "http://proxy.example.com/ollama/v1", "http://proxy.example.com/ollama/v1" }
            };
            foreach (KeyValuePair<string, string> item in expected)
            {
                using (ISubject subject = SubjectFactory.Create(new SubjectSpec { Provider = "Ollama", Endpoint = item.Key, Model = "m" }, n => null).Subject!)
                    TestAssert.True(subject is OllamaSubject && subject.Info.Provider == "ollama" && subject.Info.Endpoint == item.Value && subject.Info.Auth!.Mode == "none", item.Key + " became " + subject.Info.Endpoint);
            }
            using (ISubject other = SubjectFactory.Create(new SubjectSpec { Provider = "openai", Endpoint = "http://127.0.0.1:11434", Model = "m" }, n => null).Subject!)
                TestAssert.True(other.Info.Provider == "openai" && other.Info.Endpoint == "http://127.0.0.1:11434", "openai keeps the address as it is: " + other.Info.Endpoint);
            foreach (string name in ApiProviderNames.All) SubjectFactory.ParseProvider(name);
            TestAssert.Equal(Enum.GetValues<ApiProviderEnum>().Length, ApiProviderNames.All.Count, "every style has a name");
            return Task.CompletedTask;
        }

        private static async Task OllamaCalls(CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(r => StubReply.Text("ready")))
            using (OllamaSubject subject = new OllamaSubject(new ApiSubjectOptions { Model = "m", Endpoint = new Uri(server.OpenAiEndpoint.GetLeftPart(UriPartial.Authority)) }))
            {
                SubjectRequest request = new SubjectRequest();
                request.Messages.Add(new Waffle.Cases.ChatMessage { Role = Waffle.Cases.MessageRoleEnum.User, Content = "Hello" });
                TestAssert.Equal("ready", (await subject.SendAsync(request, ct).ConfigureAwait(false)).Content, "reply");
                TestAssert.Equal("/v1/chat/completions", server.Requests.Last().Path, "path of a call");
            }
        }

        private static async Task GeminiList(CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(null))
            {
                server.Models = new List<string> { "gemini-x" };
                SubjectSpec spec = new SubjectSpec { Provider = "gemini", Endpoint = server.GeminiEndpoint.ToString(), ApiKeyEnv = "K" };
                List<string> ids = await ModelDiscovery.ListAsync(spec, Env("K", "k"), ct).ConfigureAwait(false);
                TestAssert.Equal("gemini-x", String.Join(",", ids), "ids");
            }
        }

        private static async Task AnthropicHeaders(CancellationToken ct)
        {
            using (StubModelServer server = new StubModelServer(null))
            {
                SubjectSpec spec = new SubjectSpec { Provider = "anthropic", Endpoint = server.AnthropicEndpoint.ToString(), ApiKeyEnv = "K" };
                List<string> ids = await ModelDiscovery.ListAsync(spec, Env("K", "k"), ct).ConfigureAwait(false);
                TestAssert.Equal(2, ids.Count, "count");
                TestAssert.True(server.Requests.Last().Headers.ContainsKey("anthropic-version"), "anthropic-version header");
            }
        }

        private static async Task Refusals(CancellationToken ct)
        {
            await TestAssert.ThrowsAsync<WaffleConfigurationException>(() => ModelDiscovery.ListAsync(new SubjectSpec { Access = "command", Command = "x" }, n => null, ct), "command spec").ConfigureAwait(false);
            await TestAssert.ThrowsAsync<SubjectException>(() => ModelDiscovery.ListAsync(new SubjectSpec { Provider = "openai", Endpoint = "http://127.0.0.1:9/v1" }, n => null, ct), "unreachable").ConfigureAwait(false);
        }
    }
}
