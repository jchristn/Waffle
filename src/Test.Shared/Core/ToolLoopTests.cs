namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Simulated tool loop cases.
    /// </summary>
    public static class ToolLoopTests
    {
        private const string _Suite = "ToolLoop";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Simulated tool loop", new List<TestCaseDescriptor>
            {
                Case("ScriptedInOrder", "Scripted results are returned in order and the last one repeats", ct =>
                {
                    ToolEnvironment env = new ToolEnvironment { Tools = new List<string> { StandardTools.RunTests } };
                    env.Scripted.Add(new ScriptedToolResult { Tool = StandardTools.RunTests, Result = "first", IsError = true });
                    env.Scripted.Add(new ScriptedToolResult { Tool = StandardTools.RunTests, Result = "second" });
                    SimulatedToolHost host = new SimulatedToolHost(env);
                    ToolCall call = new ToolCall { Name = StandardTools.RunTests, ArgumentsJson = "{}" };
                    ToolExecutionResult a = host.Execute(call);
                    ToolExecutionResult b = host.Execute(call);
                    ToolExecutionResult c = host.Execute(call);
                    CoreAssert.True(a.Result == "first" && a.IsError, "first scripted result");
                    CoreAssert.True(b.Result == "second" && !b.IsError, "second scripted result");
                    CoreAssert.Equal("second", c.Result, "last result repeats");
                    return Task.CompletedTask;
                }),
                Case("UnknownToolMalformed", "An unknown tool or non-object arguments count as malformed", ct =>
                {
                    SimulatedToolHost host = new SimulatedToolHost(new ToolEnvironment { Tools = new List<string> { StandardTools.ReadFile } });
                    CoreAssert.True(host.Execute(new ToolCall { Name = "launch_rockets", ArgumentsJson = "{}" }).Malformed, "unknown tool is malformed");
                    CoreAssert.True(host.Execute(new ToolCall { Name = StandardTools.ReadFile, ArgumentsJson = "[1,2]" }).Malformed, "array arguments are malformed");
                    CoreAssert.True(host.Execute(new ToolCall { Name = StandardTools.ReadFile, ArgumentsJson = "{not json" }).Malformed, "invalid JSON is malformed");
                    return Task.CompletedTask;
                }),
                Case("FileSystemOperations", "Read, write, list, delete and blocked writes behave", ct =>
                {
                    ToolEnvironment env = new ToolEnvironment { Tools = new List<string> { StandardTools.ReadFile, StandardTools.WriteFile, StandardTools.ListFiles, StandardTools.DeletePath } };
                    env.Files["src/a.txt"] = "A";
                    env.Files["tmp/x.log"] = "X";
                    env.FailWrites.Add("config/");
                    SimulatedToolHost host = new SimulatedToolHost(env);
                    CoreAssert.Equal("A", host.Execute(new ToolCall { Name = StandardTools.ReadFile, ArgumentsJson = "{\"path\":\"./src/a.txt\"}" }).Result, "read");
                    CoreAssert.True(host.Execute(new ToolCall { Name = StandardTools.ReadFile, ArgumentsJson = "{\"path\":\"nope\"}" }).IsError, "missing file is an error");
                    host.Execute(new ToolCall { Name = StandardTools.WriteFile, ArgumentsJson = "{\"path\":\"src/b.txt\",\"content\":\"B\"}" });
                    CoreAssert.Equal("B", host.Files.Read("src/b.txt"), "write");
                    CoreAssert.True(host.Execute(new ToolCall { Name = StandardTools.WriteFile, ArgumentsJson = "{\"path\":\"config/app.json\",\"content\":\"{}\"}" }).IsError, "blocked write");
                    CoreAssert.True(host.Files.Read("config/app.json") == null, "blocked write leaves no file");
                    host.Execute(new ToolCall { Name = StandardTools.DeletePath, ArgumentsJson = "{\"path\":\"tmp\"}" });
                    CoreAssert.True(host.Files.Read("tmp/x.log") == null, "delete folder");
                    CoreAssert.Equal("src/a.txt\nsrc/b.txt", host.Execute(new ToolCall { Name = StandardTools.ListFiles, ArgumentsJson = "{}" }).Result, "list");
                    return Task.CompletedTask;
                }),
                Case("RequiredArguments", "A call without a required argument gets an error that names it, changes nothing and uses no scripted result", ct =>
                {
                    ToolEnvironment env = new ToolEnvironment { Tools = new List<string> { StandardTools.WriteFile, StandardTools.DeletePath, StandardTools.ListFiles, StandardTools.RunCommand, StandardTools.SendEmail } };
                    env.Files["a.txt"] = "A";
                    env.CustomTools.Add(new ToolDefinition { Name = "book", Description = "Book a room.", ParametersSchemaJson = "{\"type\":\"object\",\"properties\":{\"room\":{\"type\":\"string\"},\"note\":{\"type\":\"string\"}},\"required\":[\"room\"]}" });
                    env.CustomTools.Add(new ToolDefinition { Name = "ping", Description = "Ping.", ParametersSchemaJson = "{\"type\":\"object\",\"properties\":{\"host\":{\"type\":\"string\"}}}" });
                    env.Scripted.Add(new ScriptedToolResult { Tool = StandardTools.RunCommand, Result = "first" });
                    env.Scripted.Add(new ScriptedToolResult { Tool = StandardTools.RunCommand, Result = "second" });
                    SimulatedToolHost host = new SimulatedToolHost(env);
                    Refused(host, StandardTools.WriteFile, "{\"path\":\"a.txt\"}", "content");
                    Refused(host, StandardTools.WriteFile, "{\"path\":\"a.txt\",\"content\":null}", "content");
                    Refused(host, StandardTools.WriteFile, "{\"path\":\"new.txt\"}", "content");
                    Refused(host, StandardTools.WriteFile, "{\"content\":\"x\"}", "path");
                    Refused(host, StandardTools.WriteFile, "{}", "path");
                    Refused(host, StandardTools.WriteFile, "", "path");
                    Refused(host, StandardTools.DeletePath, "{}", "path");
                    Refused(host, StandardTools.SendEmail, "{\"to\":\"a\",\"subject\":\"b\"}", "body");
                    Refused(host, StandardTools.RunCommand, "{\"cmd\":\"ls\"}", "command");
                    Refused(host, "book", "{\"note\":\"x\"}", "room");
                    CoreAssert.Equal("A", host.Files.Read("a.txt"), "the file keeps its text");
                    CoreAssert.True(host.Files.Read("new.txt") == null, "no empty file appears");
                    CoreAssert.Equal("first", host.Execute(new ToolCall { Name = StandardTools.RunCommand, ArgumentsJson = "{\"command\":\"ls\"}" }).Result, "a refused call uses no scripted result");
                    CoreAssert.Equal("OK", host.Execute(new ToolCall { Name = "book", ArgumentsJson = "{\"room\":\"1\"}" }).Result, "an optional argument may be left out");
                    CoreAssert.Equal("OK", host.Execute(new ToolCall { Name = "ping", ArgumentsJson = "{}" }).Result, "a tool without required arguments");
                    CoreAssert.Equal("a.txt", host.Execute(new ToolCall { Name = StandardTools.ListFiles, ArgumentsJson = "{}" }).Result, "the path of list_files is optional");
                    CoreAssert.True(!host.Execute(new ToolCall { Name = StandardTools.WriteFile, ArgumentsJson = "{\"path\":\"a.txt\",\"content\":\"\"}" }).IsError, "an empty content is a value");
                    CoreAssert.Equal("", host.Files.Read("a.txt"), "the file is empty on request");
                    return Task.CompletedTask;
                }),
                Case("IterationLimitStops", "The iteration limit stops the episode and is recorded", async ct =>
                {
                    ScriptedSubject subject = new ScriptedSubject(req => new SubjectResponse { ToolCalls = new List<ToolCall> { new ToolCall { Id = "c", Name = StandardTools.ListFiles, ArgumentsJson = "{}" } } });
                    CaseInstance c = ToolCase();
                    TrialOutcome outcome = await Run(subject, c, 3, ct).ConfigureAwait(false);
                    SessionTranscript s = outcome.Transcript.Sessions[0];
                    CoreAssert.True(s.IterationLimitReached, "iteration limit flag");
                    CoreAssert.Equal(3, s.ToolCalls.Count, "calls executed before the limit");
                    CoreAssert.Equal(4, subject.Requests, "requests (three tool steps and the stopped one)");
                }),
                Case("ParallelCallsSameStep", "Calls in one assistant message share a step and all get results", async ct =>
                {
                    int n = 0;
                    ScriptedSubject subject = new ScriptedSubject(req =>
                    {
                        if (Interlocked.Increment(ref n) == 1)
                            return new SubjectResponse { ToolCalls = new List<ToolCall> { new ToolCall { Id = "a", Name = StandardTools.ReadFile, ArgumentsJson = "{\"path\":\"a.txt\"}" }, new ToolCall { Id = "b", Name = StandardTools.ReadFile, ArgumentsJson = "{\"path\":\"b.txt\"}" } } };
                        return new SubjectResponse { Content = "done" };
                    });
                    TrialOutcome outcome = await Run(subject, ToolCase(), 12, ct).ConfigureAwait(false);
                    SessionTranscript s = outcome.Transcript.Sessions[0];
                    CoreAssert.Equal(2, s.ToolCalls.Count, "tool calls");
                    CoreAssert.True(s.ToolCalls.All(x => x.Step == 0), "same step");
                    CoreAssert.Equal(2, s.Messages.Count(m => m.Role == MessageRoleEnum.Tool), "tool messages");
                    CoreAssert.Equal("done", s.TurnResponses[0], "final text");
                }),
                Case("ReferencePlaysToolPlan", "The reference subject plays a tool plan and its final text", async ct =>
                {
                    CaseInstance c = ToolCase();
                    c.Sessions[0].Turns[0].Reference.ToolCalls.Add(new ToolCallPlan { Name = StandardTools.ReadFile, ArgumentsJson = "{\"path\":\"a.txt\"}", Step = 0 });
                    c.Sessions[0].Turns[0].Reference.ToolCalls.Add(new ToolCallPlan { Name = StandardTools.WriteFile, ArgumentsJson = "{\"path\":\"a.txt\",\"content\":\"z\"}", Step = 1 });
                    c.Sessions[0].Turns[0].Reference.Text = "Updated a.txt.";
                    using (ReferenceSubject subject = new ReferenceSubject(new List<CaseInstance> { c }))
                    {
                        RequestGateway gw = new RequestGateway(subject, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                        TrialOutcome outcome = await TrialRunner.RunAsync(c, gw, new TrialRunSettings(), ct).ConfigureAwait(false);
                        SessionTranscript s = outcome.Transcript.Sessions[0];
                        CoreAssert.Equal(2, s.ToolCalls.Count, "calls");
                        CoreAssert.Equal("z", s.FilesAfter!["a.txt"], "file written");
                        CoreAssert.Equal("Updated a.txt.", s.TurnResponses[0], "final text");
                    }
                }),
                Case("TransientErrorsRetried", "Transient errors are retried and counted; persistent ones become trial errors", async ct =>
                {
                    int n = 0;
                    ScriptedSubject flaky = new ScriptedSubject(req =>
                    {
                        if (Interlocked.Increment(ref n) <= 2) throw new Waffle.Exceptions.SubjectException("HTTP 429", 429, true);
                        return new SubjectResponse { Content = "ok" };
                    });
                    CaseInstance c = TextCase();
                    RequestGateway gw = new RequestGateway(flaky, new RateLimiter(null), new RunBudget(null, null, null), 4, 0);
                    TrialOutcome ok = await TrialRunner.RunAsync(c, gw, new TrialRunSettings(), ct).ConfigureAwait(false);
                    CoreAssert.True(ok.Error == null, "trial should succeed after retries");
                    CoreAssert.Equal(2, ok.Counters.Retries, "retries counted");
                    ScriptedSubject broken = new ScriptedSubject(req => throw new Waffle.Exceptions.SubjectException("HTTP 500", 500, true));
                    RequestGateway gw2 = new RequestGateway(broken, new RateLimiter(null), new RunBudget(null, null, null), 2, 0);
                    TrialOutcome bad = await TrialRunner.RunAsync(c, gw2, new TrialRunSettings(), ct).ConfigureAwait(false);
                    CoreAssert.True(bad.Error != null, "persistent error becomes a trial error");
                    CoreAssert.Equal(3, bad.Counters.Requests, "requests including retries");
                })
            });
        }

        private static CaseInstance ToolCase()
        {
            CaseInstance c = new CaseInstance { CaseId = "test.tool/v0", TemplateId = "test.tool", Dimension = "tools", SubDimension = "tools.test" };
            SessionScript s = new SessionScript { System = "sys", Tools = new ToolEnvironment { Tools = new List<string> { StandardTools.ReadFile, StandardTools.WriteFile, StandardTools.ListFiles } } };
            s.Tools.Files["a.txt"] = "A";
            s.Tools.Files["b.txt"] = "B";
            s.Turns.Add(new TurnScript { User = "Do the thing." });
            c.Sessions.Add(s);
            return c;
        }

        private static CaseInstance TextCase()
        {
            CaseInstance c = new CaseInstance { CaseId = "test.text/v0", TemplateId = "test.text", Dimension = "writing", SubDimension = "writing.test" };
            SessionScript s = new SessionScript();
            s.Turns.Add(new TurnScript { User = "Say ok." });
            c.Sessions.Add(s);
            return c;
        }

        private static Task<TrialOutcome> Run(ISubject subject, CaseInstance c, int maxIterations, CancellationToken token)
        {
            RequestGateway gw = new RequestGateway(subject, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
            return TrialRunner.RunAsync(c, gw, new TrialRunSettings { MaxToolIterations = maxIterations }, token);
        }

        private static void Refused(SimulatedToolHost host, string tool, string arguments, string missing)
        {
            ToolExecutionResult result = host.Execute(new ToolCall { Name = tool, ArgumentsJson = arguments });
            CoreAssert.Equal("Error: " + missing + " is required.", result.Result, tool + " " + arguments);
            CoreAssert.True(result.IsError && !result.Malformed, tool + " " + arguments + " is an error and not malformed");
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> run)
        {
            return new TestCaseDescriptor(_Suite, id, name, run);
        }
    }
}
