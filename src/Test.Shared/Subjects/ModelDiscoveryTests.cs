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
