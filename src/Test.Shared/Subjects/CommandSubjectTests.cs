namespace Test.Shared.Subjects
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Subjects;
    using Waffle.Subjects.Command;

    /// <summary>
    /// Suite for the command subject, driven by Test.FakeHarness through dotnet.
    /// </summary>
    public static class CommandSubjectTests
    {
        /// <summary>
        /// Subjects.Command.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            const string s = "Subjects-Command";
            return new TestSuiteDescriptor(s, "Command subject", new List<TestCaseDescriptor>
            {
                SuiteHelper.Case(s, "StdinInput", "Prompt through stdin, system prepended", Stdin),
                SuiteHelper.Case(s, "FileInput", "Prompt through a temporary file", FileInput),
                SuiteHelper.Case(s, "ArgInputLiteral", "Arguments with quotes, &, ; and spaces arrive literally", ArgLiteral),
                SuiteHelper.Case(s, "JsonOutputPath", "JSON output read at a dotted path", JsonPath),
                SuiteHelper.Case(s, "JsonPathParsing", "Dotted path parsing with array indexes and errors", JsonPathParsing),
                SuiteHelper.Case(s, "NonZeroExit", "Non-zero exit is a non-transient error", NonZeroExit),
                SuiteHelper.Case(s, "TimeoutKills", "Timeout kills the process and is transient", TimeoutKills),
                SuiteHelper.Case(s, "Capabilities", "Single turn, no tools", Capabilities)
            }, null, null);
        }

        private static CommandSubject Make(string behavior, Action<CommandSubjectOptions>? configure)
        {
            CommandSubjectOptions o = new CommandSubjectOptions
            {
                Command = "dotnet",
                Arguments = new List<string> { FakeHarnessPaths.Dll(), "--behavior", behavior },
                Model = "fake-command",
                TimeoutSeconds = 60
            };
            if (configure != null) configure(o);
            return new CommandSubject(o);
        }

        private static SubjectRequest Request(string text, string? system)
        {
            return new SubjectRequest { System = system, Messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = text } } };
        }

        private static async Task Stdin(CancellationToken ct)
        {
            using (CommandSubject subject = Make("echo", null))
            {
                SubjectResponse resp = await subject.SendAsync(Request("hello there", "SYS"), ct).ConfigureAwait(false);
                TestAssert.Equal("ECHO: SYS\n\nhello there", resp.Content.Replace("\r\n", "\n", StringComparison.Ordinal), "echo");
            }
        }

        private static async Task FileInput(CancellationToken ct)
        {
            string record = Path.Combine(Path.GetTempPath(), "waffle-fake-record-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                using (CommandSubject subject = Make("echo", o =>
                {
                    o.InputMode = CommandInputModeEnum.File;
                    o.Arguments.Add("--prompt-file");
                    o.Arguments.Add("{promptFile}");
                    o.Environment["FAKE_HARNESS_RECORD"] = record;
                }))
                {
                    SubjectResponse resp = await subject.SendAsync(Request("from a file", null), ct).ConfigureAwait(false);
                    TestAssert.Equal("ECHO: from a file", resp.Content, "echo");
                    string rec = File.ReadAllText(record);
                    TestAssert.Contains(rec, "source=file", "prompt source");
                    TestAssert.NotContains(rec, "arg=from a file", "prompt not passed as argument");
                }
            }
            finally
            {
                if (File.Exists(record)) File.Delete(record);
            }
        }

        private static async Task ArgLiteral(CancellationToken ct)
        {
            string tricky = "say \"hi\" & echo pwned; rm -rf / $HOME `x` 'q'";
            using (CommandSubject subject = Make("args", o => o.InputMode = CommandInputModeEnum.Arg))
            {
                SubjectResponse resp = await subject.SendAsync(Request(tricky, null), ct).ConfigureAwait(false);
                TestAssert.Contains(resp.Content, "ARG:" + tricky, "literal argument");
                TestAssert.NotContains(resp.Content, "pwned\n", "no shell interpretation");
            }
            using (CommandSubject subject = Make("args", o =>
            {
                o.InputMode = CommandInputModeEnum.Arg;
                o.Arguments.Add("--x={prompt}");
            }))
            {
                SubjectResponse resp = await subject.SendAsync(Request("a b;c", null), ct).ConfigureAwait(false);
                TestAssert.Contains(resp.Content, "ARG:--x=a b;c", "placeholder substitution");
            }
        }

        private static async Task JsonPath(CancellationToken ct)
        {
            using (CommandSubject subject = Make("json", o =>
            {
                o.OutputMode = CommandOutputModeEnum.Json;
                o.OutputPath = "choices.0.message.content";
            }))
            {
                SubjectResponse resp = await subject.SendAsync(Request("json \"quoted\" text", null), ct).ConfigureAwait(false);
                TestAssert.Equal("json \"quoted\" text", resp.Content, "json path value");
            }
        }

        private static Task JsonPathParsing(CancellationToken ct)
        {
            string json = "{\"a\":[{\"b\":\"x\"},{\"b\":{\"c\":1}}]}";
            TestAssert.Equal("x", CommandSubject.ReadJsonPath(json, "a.0.b"), "string value");
            TestAssert.Equal("{\"c\":1}", CommandSubject.ReadJsonPath(json, "a.1.b"), "raw object");
            TestAssert.Throws<SubjectException>(() => CommandSubject.ReadJsonPath(json, "a.5.b"), "index out of range");
            TestAssert.Throws<SubjectException>(() => CommandSubject.ReadJsonPath(json, "missing"), "missing key");
            TestAssert.Throws<SubjectException>(() => CommandSubject.ReadJsonPath("not json", "a"), "not json");
            TestAssert.Throws<WaffleConfigurationException>(() => new CommandSubject(new CommandSubjectOptions { Command = "x", OutputMode = CommandOutputModeEnum.Json }), "json without path");
            return Task.CompletedTask;
        }

        private static async Task NonZeroExit(CancellationToken ct)
        {
            using (CommandSubject subject = Make("fail-exit", null))
            {
                SubjectException ex = await TestAssert.ThrowsAsync<SubjectException>(() => subject.SendAsync(Request("x", null), ct), "non-zero exit").ConfigureAwait(false);
                TestAssert.True(!ex.IsTransient, "not transient");
                TestAssert.Equal(3, ex.StatusCode, "exit code");
                TestAssert.Contains(ex.Message, "fake harness failure", "stderr in message");
            }
        }

        private static async Task TimeoutKills(CancellationToken ct)
        {
            using (CommandSubject subject = Make("sleep", o => o.TimeoutSeconds = 2))
            {
                Stopwatch sw = Stopwatch.StartNew();
                SubjectException ex = await TestAssert.ThrowsAsync<SubjectException>(() => subject.SendAsync(Request("x", null), ct), "timeout").ConfigureAwait(false);
                TestAssert.True(ex.IsTransient, "timeout transient");
                TestAssert.True(sw.Elapsed < TimeSpan.FromSeconds(30), "killed promptly");
            }
        }

        private static Task Capabilities(CancellationToken ct)
        {
            using (CommandSubject subject = Make("echo", null))
            {
                TestAssert.True(!subject.Capabilities.MultiTurn && !subject.Capabilities.SimulatedTools && !subject.Capabilities.SandboxTools, "capabilities");
                TestAssert.Equal(AccessKindEnum.Command, subject.Info.Access, "access");
                TestAssert.Equal("dotnet", subject.Info.Command, "command");
            }
            return Task.CompletedTask;
        }
    }
}
