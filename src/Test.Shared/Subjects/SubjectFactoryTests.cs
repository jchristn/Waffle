namespace Test.Shared.Subjects
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Exceptions;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using Waffle.Subjects.Command;
    using Waffle.Subjects.Harness;

    /// <summary>
    /// Suite for SubjectFactory.
    /// </summary>
    public static class SubjectFactoryTests
    {
        /// <summary>
        /// Subjects.Factory.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            const string s = "Subjects-Factory";
            return new TestSuiteDescriptor(s, "Subject factory", new List<TestCaseDescriptor>
            {
                SuiteHelper.Case(s, "ApiProviders", "Each provider builds its subject", ApiProviders),
                SuiteHelper.Case(s, "KeyFromEnvironment", "Key from a named variable records its source and is a secret", KeyFromEnv),
                SuiteHelper.Case(s, "FallbackKey", "WAFFLE_API_KEY is the fallback", FallbackKey),
                SuiteHelper.Case(s, "LiteralKeyWarning", "A literal key warns about shell history", LiteralKey),
                SuiteHelper.Case(s, "ConflictingKeys", "Both a key and a key variable is an error", ConflictingKeys),
                SuiteHelper.Case(s, "MissingVariable", "A named variable that is not set is an error", MissingVariable),
                SuiteHelper.Case(s, "Headers", "Headers and header variables are parsed and secret", Headers),
                SuiteHelper.Case(s, "InvalidValues", "Unknown access, provider, auth and endpoint are errors", Invalid),
                SuiteHelper.Case(s, "HarnessNeedsHarness", "Harness access without a harness is an error", HarnessNeedsHarness),
                SuiteHelper.Case(s, "HarnessEnvironment", "Harness environment pairs resolve from variables", HarnessEnvironment),
                SuiteHelper.Case(s, "Command", "Command access builds a command subject", CommandAccess)
            }, null, null);
        }

        private static Func<string, string?> Env(Dictionary<string, string> vars)
        {
            return name =>
            {
                string? v;
                return vars.TryGetValue(name, out v) ? v : null;
            };
        }

        private static Task ApiProviders(CancellationToken ct)
        {
            Dictionary<string, string> vars = new Dictionary<string, string> { { "K", "key-value-1" } };
            SubjectBuildResult a = SubjectFactory.Create(new SubjectSpec { Provider = "anthropic", Model = "m", ApiKeyEnv = "K" }, Env(vars));
            TestAssert.True(a.Subject is AnthropicSubject, "anthropic");
            TestAssert.Equal("header", a.Subject!.Info.Auth!.Mode, "anthropic auth mode");
            SubjectBuildResult g = SubjectFactory.Create(new SubjectSpec { Provider = "gemini", Model = "m", ApiKeyEnv = "K" }, Env(vars));
            TestAssert.True(g.Subject is GeminiSubject, "gemini");
            SubjectBuildResult o = SubjectFactory.Create(new SubjectSpec { Provider = "openai", Model = "m", Endpoint = "http://127.0.0.1:11434/v1" }, Env(vars));
            TestAssert.True(o.Subject is OpenAiCompatibleSubject, "openai");
            TestAssert.Equal("none", o.Subject!.Info.Auth!.Mode, "no key no auth");
            TestAssert.Equal("http://127.0.0.1:11434/v1", o.Subject.Info.Endpoint, "endpoint");
            SubjectBuildResult off = SubjectFactory.Create(new SubjectSpec { Model = "m", EnableTools = false }, Env(vars));
            TestAssert.True(!off.Subject!.Capabilities.SimulatedTools, "tools off");
            a.Subject.Dispose();
            g.Subject!.Dispose();
            o.Subject.Dispose();
            off.Subject.Dispose();
            return Task.CompletedTask;
        }

        private static Task KeyFromEnv(CancellationToken ct)
        {
            SubjectBuildResult r = SubjectFactory.Create(new SubjectSpec { Model = "m", ApiKeyEnv = "OPENAI_API_KEY" }, Env(new Dictionary<string, string> { { "OPENAI_API_KEY", "sk-abc-123" } }));
            TestAssert.Equal("env:OPENAI_API_KEY", r.Subject!.Info.Auth!.Source, "source");
            TestAssert.Equal("bearer", r.Subject.Info.Auth.Mode, "mode");
            TestAssert.True(r.SecretValues.Contains("sk-abc-123"), "secret collected");
            TestAssert.Equal(0, r.Warnings.Count, "no warnings");
            return Task.CompletedTask;
        }

        private static Task FallbackKey(CancellationToken ct)
        {
            SubjectBuildResult r = SubjectFactory.Create(new SubjectSpec { Model = "m" }, Env(new Dictionary<string, string> { { "WAFFLE_API_KEY", "fallback-key" } }));
            TestAssert.Equal("env:WAFFLE_API_KEY", r.Subject!.Info.Auth!.Source, "fallback source");
            TestAssert.True(r.SecretValues.Contains("fallback-key"), "secret collected");
            SubjectBuildResult j = SubjectFactory.Create(new SubjectSpec { Model = "m" }, Env(new Dictionary<string, string> { { "WAFFLE_JUDGE_API_KEY", "judge-key" } }), "WAFFLE_JUDGE_API_KEY");
            TestAssert.Equal("env:WAFFLE_JUDGE_API_KEY", j.Subject!.Info.Auth!.Source, "judge fallback");
            return Task.CompletedTask;
        }

        private static Task LiteralKey(CancellationToken ct)
        {
            SubjectBuildResult r = SubjectFactory.Create(new SubjectSpec { Model = "m", ApiKey = "literal-secret" }, Env(new Dictionary<string, string>()));
            TestAssert.Equal("literal", r.Subject!.Info.Auth!.Source, "literal source");
            TestAssert.True(r.Warnings.Count == 1 && r.Warnings[0].Contains("history", StringComparison.Ordinal), "warning");
            TestAssert.True(r.SecretValues.Contains("literal-secret"), "secret collected");
            return Task.CompletedTask;
        }

        private static Task ConflictingKeys(CancellationToken ct)
        {
            TestAssert.Throws<WaffleConfigurationException>(() => SubjectFactory.Create(new SubjectSpec { Model = "m", ApiKey = "a", ApiKeyEnv = "B" }, Env(new Dictionary<string, string> { { "B", "b" } })), "both keys");
            return Task.CompletedTask;
        }

        private static Task MissingVariable(CancellationToken ct)
        {
            WaffleConfigurationException ex = TestAssert.Throws<WaffleConfigurationException>(() => SubjectFactory.Create(new SubjectSpec { Model = "m", ApiKeyEnv = "NOT_SET" }, Env(new Dictionary<string, string>())), "unset variable");
            TestAssert.Contains(ex.Message, "NOT_SET", "names the variable");
            return Task.CompletedTask;
        }

        private static Task Headers(CancellationToken ct)
        {
            SubjectBuildResult r = SubjectFactory.Create(new SubjectSpec
            {
                Model = "m",
                Headers = new List<string> { "X-One: value one" },
                HeaderEnv = new List<string> { "X-Two=TWO" }
            }, Env(new Dictionary<string, string> { { "TWO", "value-two" } }));
            TestAssert.True(r.SecretValues.Contains("value one") && r.SecretValues.Contains("value-two"), "header secrets");
            TestAssert.Throws<WaffleConfigurationException>(() => SubjectFactory.Create(new SubjectSpec { Model = "m", Headers = new List<string> { "bad header" } }, Env(new Dictionary<string, string>())), "bad header");
            TestAssert.Throws<WaffleConfigurationException>(() => SubjectFactory.Create(new SubjectSpec { Model = "m", HeaderEnv = new List<string> { "X=MISSING" } }, Env(new Dictionary<string, string>())), "missing header variable");
            TestAssert.Throws<WaffleConfigurationException>(() => SubjectFactory.Create(new SubjectSpec { Model = "m", Auth = "header" }, Env(new Dictionary<string, string>())), "header auth without name");
            return Task.CompletedTask;
        }

        private static Task Invalid(CancellationToken ct)
        {
            Func<string, string?> env = Env(new Dictionary<string, string>());
            TestAssert.Throws<WaffleConfigurationException>(() => SubjectFactory.Create(new SubjectSpec { Access = "carrier-pigeon", Model = "m" }, env), "access");
            TestAssert.Throws<WaffleConfigurationException>(() => SubjectFactory.Create(new SubjectSpec { Provider = "nope", Model = "m" }, env), "provider");
            TestAssert.Throws<WaffleConfigurationException>(() => SubjectFactory.Create(new SubjectSpec { Auth = "magic", Model = "m" }, env), "auth");
            TestAssert.Throws<WaffleConfigurationException>(() => SubjectFactory.Create(new SubjectSpec { Endpoint = "not a url", Model = "m" }, env), "endpoint");
            TestAssert.Throws<WaffleConfigurationException>(() => SubjectFactory.Create(new SubjectSpec { Model = "" }, env), "model required");
            return Task.CompletedTask;
        }

        private static Task HarnessNeedsHarness(CancellationToken ct)
        {
            TestAssert.Throws<WaffleConfigurationException>(() => SubjectFactory.Create(new SubjectSpec { Access = "harness", Model = "m" }, Env(new Dictionary<string, string>())), "no harness");
            return Task.CompletedTask;
        }

        private static Task HarnessEnvironment(CancellationToken ct)
        {
            SubjectBuildResult r = SubjectFactory.Create(new SubjectSpec
            {
                Access = "harness",
                Harness = "fake",
                HarnessPath = FakeHarnessPaths.Dll(),
                Model = "m",
                HarnessEnv = new List<string> { "ANTHROPIC_API_KEY=MY_KEY" }
            }, Env(new Dictionary<string, string> { { "MY_KEY", "harness-secret" } }));
            TestAssert.True(r.Subject is HarnessSubject, "harness subject");
            TestAssert.True(r.SecretValues.Contains("harness-secret"), "harness secret collected");
            TestAssert.Throws<WaffleConfigurationException>(() => SubjectFactory.Create(new SubjectSpec { Access = "harness", Harness = "fake", HarnessPath = FakeHarnessPaths.Dll(), Model = "m", HarnessEnv = new List<string> { "A=UNSET" } }, Env(new Dictionary<string, string>())), "unset harness variable");
            r.Subject!.Dispose();
            return Task.CompletedTask;
        }

        private static Task CommandAccess(CancellationToken ct)
        {
            Func<string, string?> env = Env(new Dictionary<string, string>());
            TestAssert.Throws<WaffleConfigurationException>(() => SubjectFactory.Create(new SubjectSpec { Access = "command", Model = "m" }, env), "no command");
            TestAssert.Throws<WaffleConfigurationException>(() => SubjectFactory.Create(new SubjectSpec { Access = "command", Command = "llm", CommandInput = "pigeon" }, env), "bad input");
            SubjectBuildResult r = SubjectFactory.Create(new SubjectSpec { Access = "command", Command = "/usr/bin/llm", CommandArgs = new List<string> { "-m", "mistral" } }, env);
            TestAssert.True(r.Subject is CommandSubject, "command subject");
            TestAssert.Equal("llm", r.Subject!.Info.Model, "model defaults to the command name");
            return Task.CompletedTask;
        }
    }
}
