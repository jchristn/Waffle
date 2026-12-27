namespace Test.Shared.GeneratorsAgent
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Generators.Tools;
    using Waffle.Graders;

    /// <summary>
    /// The toolCallMatch checker.
    /// </summary>
    public static class ToolCallMatchTests
    {
        private const string _Suite = "ToolCallMatch";
        private const string _Expected = "{\"name\":\"Ana Costa\",\"count\":null,\"size\":5,\"flag\":true,\"to\":{\"zip\":\"01299\",\"tags\":[\"a\",\"b\"]},\"items\":[{\"w\":1.5},{\"w\":2}]}";
        private const string _Good = "{\"name\":\"Ana Costa\",\"size\":5,\"flag\":true,\"to\":{\"zip\":\"01299\",\"tags\":[\"a\",\"b\"]},\"items\":[{\"w\":1.5},{\"w\":2}]}";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "The toolCallMatch checker", new List<TestCaseDescriptor>
            {
                Case("Right", "The same values pass, in any order of properties and any notation of a number", () =>
                {
                    Failed(_Good, "");
                    Failed("{\"items\":[{\"w\":1.50},{\"w\":2.0}],\"to\":{\"tags\":[\"a\",\"b\"],\"zip\":\"01299\"},\"flag\":true,\"size\":5e0,\"name\":\"Ana Costa\"}", "");
                    Failed(_Good.Replace("\"size\":5", "\"size\":5,\"note\":null", StringComparison.Ordinal), "");
                    Failed(_Good.Replace("\"zip\"", "\"unit\":null,\"zip\"", StringComparison.Ordinal), "");
                }),
                Case("Wrong", "Each wrong value fails its own argument only", () =>
                {
                    Failed(_Good.Replace("\"size\":5", "\"size\":\"5\"", StringComparison.Ordinal), "size");
                    Failed(_Good.Replace("\"size\":5", "\"size\":5.01", StringComparison.Ordinal), "size");
                    Failed(_Good.Replace("\"size\":5,", "", StringComparison.Ordinal), "size");
                    Failed(_Good.Replace("\"size\":5", "\"size\":null", StringComparison.Ordinal), "size");
                    Failed(_Good.Replace("true", "\"true\"", StringComparison.Ordinal), "flag");
                    Failed(_Good.Replace("true", "false", StringComparison.Ordinal), "flag");
                    Failed(_Good.Replace("\"01299\"", "1299", StringComparison.Ordinal), "to");
                    Failed(_Good.Replace("\"zip\"", "\"unit\":\"\",\"zip\"", StringComparison.Ordinal), "to");
                    Failed(_Good.Replace("[\"a\",\"b\"]", "[\"b\",\"a\"]", StringComparison.Ordinal), "to");
                    Failed(_Good.Replace("[\"a\",\"b\"]", "\"a,b\"", StringComparison.Ordinal), "to");
                    Failed(_Good.Replace("{\"w\":2}", "{\"w\":3}", StringComparison.Ordinal), "items");
                    Failed(_Good.Replace(",{\"w\":2}", "", StringComparison.Ordinal), "items");
                    Failed(_Good.Replace("Ana Costa", "ana costa", StringComparison.Ordinal), "name");
                    Failed(_Good.Replace("\"size\":5", "\"size\":5,\"note\":\"hi\"", StringComparison.Ordinal), "extra");
                }),
                Case("Unreadable", "Arguments that are not a JSON object fail every argument and do not throw", () =>
                {
                    foreach (string json in new List<string> { "[1]", "5", "null", "{\"name\":", "not json" }) Failed(json, "name,size,flag,to,items,extra");
                    foreach (string json in new List<string> { "", "  ", "{}" }) Failed(json, "name,size,flag,to,items");
                }),
                Case("HugeNumbers", "Numbers beyond the decimal range compare without an error", () =>
                {
                    Failed(_Good.Replace("\"size\":5", "\"size\":1e300", StringComparison.Ordinal), "size");
                    Failed(_Good.Replace("\"size\":5", "\"size\":-1e999", StringComparison.Ordinal), "size");
                }),
                Case("Loose", "Loose texts ignore case and spaces, on their path only", () =>
                {
                    string json = "{\"name\":\"  ANA   costa \",\"to\":{\"city\":\"rome\"}}";
                    CheckSpec s = Spec("{\"name\":\"Ana Costa\",\"to\":{\"city\":\"Rome\"}}");
                    CoreAssert.Equal("name,to", Bad(s, json), "strict");
                    s.Args!["loose"] = "name";
                    CoreAssert.Equal("to", Bad(s, json), "one path");
                    s.Args["loose"] = "name, to.city";
                    CoreAssert.Equal("", Bad(s, json), "both paths");
                    CoreAssert.Equal("name", Bad(s, "{\"name\":\"Ana Kosta\",\"to\":{\"city\":\"Rome\"}}"), "another name");
                }),
                Case("Unordered", "Unordered lists compare as sets with repeats", () =>
                {
                    CheckSpec s = Spec("{\"list\":[1,1,2]}");
                    CoreAssert.Equal("list", Bad(s, "{\"list\":[2,1,1]}"), "ordered by default");
                    s.Args!["unordered"] = "list";
                    CoreAssert.Equal("", Bad(s, "{\"list\":[2,1,1]}"), "any order");
                    CoreAssert.Equal("list", Bad(s, "{\"list\":[2,2,1]}"), "other repeats");
                    CoreAssert.Equal("list", Bad(s, "{\"list\":[2,1]}"), "too short");
                }),
                Case("Calls", "No call and too many calls fail the count, and the best call is compared", () =>
                {
                    CheckSpec s = Spec("{\"a\":1,\"b\":2}");
                    CoreAssert.Equal("count,a,b,extra", Bad(s), "no call");
                    CoreAssert.Equal("count", Bad(s, "{\"a\":1}", "{\"a\":1,\"b\":2}", "bad"), "three calls, one right");
                    s.Args!["maxCalls"] = "3";
                    CoreAssert.Equal("", Bad(s, "{\"a\":1}", "{\"a\":1,\"b\":2}", "bad"), "three calls allowed");
                    CoreAssert.Equal("b", Bad(s, "{\"a\":1}", "{\"b\":2,\"a\":1,\"c\":3}".Replace("\"b\":2", "\"b\":9", StringComparison.Ordinal)), "never right");
                }),
                Case("TurnAndTool", "Only calls of the tool, and of the turn when one is set, count", () =>
                {
                    CheckSpec s = Spec("{\"a\":1}");
                    SessionTranscript t = new SessionTranscript();
                    t.ToolCalls.Add(new ToolCallRecord { Name = "other", ArgumentsJson = "{\"a\":1}" });
                    CoreAssert.Equal("count,a,extra", Names(s, t), "another tool");
                    t.ToolCalls.Add(new ToolCallRecord { Name = "send", ArgumentsJson = "{\"a\":1}", Turn = 1 });
                    CoreAssert.Equal("", Names(s, t), "any turn");
                    s.Turn = 0;
                    CoreAssert.Equal("count,a,extra", Names(s, t), "another turn");
                    s.Turn = 1;
                    CoreAssert.Equal("", Names(s, t), "its turn");
                }),
                Case("Evidence", "The evidence says which value is wrong and why", () =>
                {
                    CheckSpec s = Spec("{\"to\":{\"zip\":\"01299\"}}");
                    SessionTranscript t = new SessionTranscript();
                    t.ToolCalls.Add(new ToolCallRecord { Name = "send", ArgumentsJson = "{\"to\":{\"zip\":1299}}" });
                    CheckResult r = new ToolCallMatchChecker().Check(new CheckerContext { Check = s, Session = t }).First(x => x.Id == "c.to");
                    CoreAssert.Equal("to.zip is number 1299, expected text \"01299\"", r.Evidence, "evidence");
                }),
                Case("InvalidSpecs", "A check that cannot work is an error of the check", () =>
                {
                    SessionTranscript t = new SessionTranscript();
                    foreach (string? expected in new List<string?> { null, "", "[]", "{}", "{\"a\":null}", "{", "{\"count\":1}", "{\"extra\":1}" })
                        CoreAssert.Throws<GraderException>(() => Names(Spec(expected!), t), "expected " + expected);
                    foreach (string max in new List<string> { "0", "-1", "101", "x", "", "1.5" })
                    {
                        CheckSpec s = Spec("{\"a\":1}");
                        s.Args!["maxCalls"] = max;
                        CoreAssert.Throws<GraderException>(() => Names(s, t), "maxCalls " + max);
                    }
                    CheckSpec noTool = Spec("{\"a\":1}");
                    noTool.Args!["tool"] = " ";
                    CoreAssert.Throws<GraderException>(() => Names(noTool, t), "no tool");
                    CoreAssert.Throws<GraderException>(() => Names(new CheckSpec { Id = "c" }, t), "no arguments");
                    CoreAssert.Throws<ArgumentNullException>(() => new ToolCallMatchChecker().Check(null!), "no context");
                }),
                Case("DifferenceGuards", "Difference refuses null and undefined values", () =>
                {
                    using (JsonDocument d = JsonDocument.Parse("1"))
                    {
                        JsonElement one = d.RootElement;
                        List<string> none = new List<string>();
                        CoreAssert.True(ToolCallMatchChecker.Difference(one, one, "a", none, none) == null, "equal");
                        CoreAssert.Throws<ArgumentNullException>(() => ToolCallMatchChecker.Difference(one, one, null!, none, none), "path");
                        CoreAssert.Throws<ArgumentNullException>(() => ToolCallMatchChecker.Difference(one, one, "a", null!, none), "loose");
                        CoreAssert.Throws<ArgumentNullException>(() => ToolCallMatchChecker.Difference(one, one, "a", none, null!), "unordered");
                        CoreAssert.Throws<ArgumentException>(() => ToolCallMatchChecker.Difference(one, one, "a", new List<string> { null! }, none), "null in a set");
                        CoreAssert.Throws<ArgumentException>(() => ToolCallMatchChecker.Difference(default(JsonElement), one, "a", none, none), "undefined value");
                        CoreAssert.Throws<ArgumentException>(() => ToolCallMatchChecker.Difference(one, default(JsonElement), "a", none, none), "undefined expected value");
                    }
                })
            });
        }

        private static CheckSpec Spec(string expected)
        {
            return new CheckSpec { Id = "c", Checker = ToolCallMatchChecker.CheckerName, Args = new Dictionary<string, string> { { "tool", "send" }, { "expected", expected } } };
        }

        private static void Failed(string json, string expected)
        {
            CoreAssert.Equal(expected, Bad(Spec(_Expected.Replace("\"count\":null,", "", StringComparison.Ordinal)), json), json);
        }

        private static string Bad(CheckSpec spec, params string[] calls)
        {
            SessionTranscript t = new SessionTranscript();
            foreach (string json in calls) t.ToolCalls.Add(new ToolCallRecord { Name = "send", ArgumentsJson = json });
            return Names(spec, t);
        }

        // Names of the failed results, without the id of the check.
        private static string Names(CheckSpec spec, SessionTranscript session)
        {
            return String.Join(",", new ToolCallMatchChecker().Check(new CheckerContext { Check = spec, Session = session }).Where(r => r.Status != CheckStatusEnum.Passed).Select(r => r.Id.Substring(2)));
        }

        private static TestCaseDescriptor Case(string id, string name, Action body)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                ct.ThrowIfCancellationRequested();
                body();
                return Task.CompletedTask;
            });
        }
    }
}
