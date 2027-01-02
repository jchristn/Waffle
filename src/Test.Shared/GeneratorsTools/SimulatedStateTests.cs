namespace Test.Shared.GeneratorsTools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Simulated tools whose results depend on the calls before: limits on scripted results, results that hide that the work was done, lists
    /// in pages and searches.
    /// </summary>
    public static class SimulatedStateTests
    {
        private const string _Suite = "SimulatedState";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Simulated tools that keep a state", new List<TestCaseDescriptor>
            {
                Case("Times", "A scripted failure is used up by its own calls only, in any order, and then the action answers", Times),
                Case("TimesLast", "Without a limit the last result stays, as before", TimesLast),
                Case("Acts", "A timeout can hide that the work was done, and a refusal of the action is not hidden", Acts),
                Case("Pages", "A list starts without a cursor and goes on with one, and a wrong cursor is an error", Pages),
                Case("Search", "A search compares fields, and an argument that was left out does not limit it", Search),
                Case("Guards", "Values out of range and actions that cannot work are refused", Guards)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Action body)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                body();
                return Task.CompletedTask;
            });
        }

        private static ToolEnvironment Stock()
        {
            ToolEnvironment env = new ToolEnvironment();
            env.CustomTools.Add(AgentKit.Custom("get_stock", "Stock.", "{\"type\":\"object\",\"properties\":{\"article\":{\"type\":\"string\"},\"cursor\":{\"type\":\"string\"},\"color\":{\"type\":\"string\"}}}"));
            return env;
        }

        private static string Call(SimulatedToolHost host, string tool, params object[] pairs)
        {
            ToolExecutionResult r = host.Execute(new ToolCall { Id = "1", Name = tool, ArgumentsJson = AgentKit.Args(pairs) });
            return (r.IsError ? "E:" : "") + r.Result.ReplaceLineEndings("").Replace(" ", "", StringComparison.Ordinal);
        }

        private static ToolEnvironment Failing()
        {
            ToolEnvironment env = Stock();
            env.Files["db/a.json"] = "{\"n\":1}";
            env.Files["db/b.json"] = "{\"n\":2}";
            env.Actions.Add(new ToolAction { Tool = "get_stock", Path = "db/{article}.json" });
            env.Scripted.Add(new ScriptedToolResult { Tool = "get_stock", WhenArgumentContains = "\"b\"", Result = "busy", IsError = true, Times = 2 });
            return env;
        }

        private static void Times()
        {
            foreach (string order in new string[] { "abbb", "babb", "bbba", "bbab" })
            {
                SimulatedToolHost host = new SimulatedToolHost(Failing());
                List<string> results = order.Select(c => Call(host, "get_stock", "article", c.ToString())).ToList();
                CoreAssert.Equal("E:busy E:busy {\"n\":2}", String.Join(" ", results.Where((r, i) => order[i] == 'b')), order);
                CoreAssert.Equal("{\"n\":1}", results[order.IndexOf('a', StringComparison.Ordinal)], order);
            }
        }

        private static void TimesLast()
        {
            ToolEnvironment env = Failing();
            env.Scripted.Add(new ScriptedToolResult { Tool = "get_stock", WhenArgumentContains = "\"b\"", Result = "late" });
            SimulatedToolHost host = new SimulatedToolHost(env);
            CoreAssert.Equal("E:busy E:busy late late", String.Join(" ", Enumerable.Range(0, 4).Select(i => Call(host, "get_stock", "article", "b"))), "the last one stays");
            env = Stock();
            env.Scripted.Add(new ScriptedToolResult { Tool = "get_stock", Result = "one" });
            env.Scripted.Add(new ScriptedToolResult { Tool = "get_stock", Result = "two" });
            host = new SimulatedToolHost(env);
            CoreAssert.Equal("one two two", String.Join(" ", Enumerable.Range(0, 3).Select(i => Call(host, "get_stock"))), "no limits");
        }

        private static void Acts()
        {
            foreach (bool acts in new bool[] { true, false })
            {
                ToolEnvironment env = Stock();
                env.Actions.Add(new ToolAction { Tool = "get_stock", Kind = ToolActionEnum.Create, NewId = "N-1", Path = "db/{new}.json", Set = new Dictionary<string, string> { { "article", "{article}" } }, Success = "{new}" });
                env.Scripted.Add(new ScriptedToolResult { Tool = "get_stock", Result = "timeout", IsError = true, Times = 1, Acts = acts });
                SimulatedToolHost host = new SimulatedToolHost(env);
                CoreAssert.Equal("E:timeout", Call(host, "get_stock", "article", "x"), "the model sees the timeout");
                CoreAssert.Equal(acts, host.Files.Read("db/N-1.json") != null, "whether the work was done");
                CoreAssert.Equal(acts ? "N-1-2" : "N-1", Call(host, "get_stock", "article", "x"), "the second call");
            }

            ToolEnvironment refused = Stock();
            refused.Actions.Add(new ToolAction { Tool = "get_stock", Kind = ToolActionEnum.Update, Path = "db/{article}.json", Set = new Dictionary<string, string> { { "n", "1" } } });
            refused.Scripted.Add(new ScriptedToolResult { Tool = "get_stock", Result = "timeout", IsError = true, Acts = true });
            CoreAssert.True(!Call(new SimulatedToolHost(refused), "get_stock", "article", "none").Contains("timeout", StringComparison.Ordinal), "the refusal shows");
        }

        private static void Pages()
        {
            ToolEnvironment env = Stock();
            env.Files["db/first.json"] = "{\"next\":\"k7\"}";
            env.Files["db/k7.json"] = "{\"next\":null}";
            env.Actions.Add(new ToolAction { Tool = "get_stock", WhenArgumentMissing = "cursor", Path = "db/first.json" });
            env.Actions.Add(new ToolAction { Tool = "get_stock", Path = "db/{cursor}.json" });
            SimulatedToolHost host = new SimulatedToolHost(env);
            CoreAssert.Equal("{\"next\":\"k7\"}", Call(host, "get_stock"), "without a cursor");
            CoreAssert.Equal("{\"next\":\"k7\"}", Call(host, "get_stock", "cursor", ""), "with an empty one");
            ToolExecutionResult none = host.Execute(new ToolCall { Id = "1", Name = "get_stock", ArgumentsJson = "{\"cursor\":null}" });
            CoreAssert.True(!none.IsError && none.Result.Contains("k7", StringComparison.Ordinal), "with null: " + none.Result);
            CoreAssert.Equal("{\"next\":null}", Call(host, "get_stock", "cursor", "k7"), "the second page");
            CoreAssert.True(Call(host, "get_stock", "cursor", "k8").StartsWith("E:", StringComparison.Ordinal), "an unknown cursor");
        }

        private static void Search()
        {
            ToolEnvironment env = Stock();
            env.Files["db/1.json"] = "{\"article\":\"K-1\",\"color\":\"Red\"}";
            env.Files["db/2.json"] = "{\"article\":\"K-1\",\"color\":\"blue\"}";
            env.Files["db/3.json"] = "{\"article\":\"K-2\",\"color\":\"red\"}";
            env.Files["other/4.json"] = "{\"article\":\"K-1\",\"color\":\"red\"}";
            env.Actions.Add(new ToolAction { Tool = "get_stock", Path = "db", Where = new Dictionary<string, string> { { "article", "{article}" }, { "color", "{color}" } } });
            SimulatedToolHost host = new SimulatedToolHost(env);
            int Found(params object[] pairs)
            {
                using (System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(Call(host, "get_stock", pairs))) return doc.RootElement.GetProperty("results").GetArrayLength();
            }

            CoreAssert.Equal("1 2 2 3 0", Found("article", "k-1", "color", "RED") + " " + Found("article", "K-1") + " " + Found("color", "red") + " " + Found() + " " + Found("article", "K-9"), "records found");
        }

        private static void Guards()
        {
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new ScriptedToolResult { Times = 0 }, "0 times");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new ScriptedToolResult { Times = ScriptedToolResult.MaxTimes + 1 }, "too many times");
            CoreAssert.Equal(0, new ToolAction { Where = null! }.Where.Count, "null is empty");
            ToolEnvironment env = Stock();
            env.Actions.Add(new ToolAction { Tool = "get_stock", Kind = ToolActionEnum.Update, Path = "db/{article}.json", Where = new Dictionary<string, string> { { "a", "{article}" } }, Set = new Dictionary<string, string> { { "a", "1" } } });
            CoreAssert.Throws<ArgumentException>(() => new SimulatedToolHost(env), "only a read can search");
        }
    }
}
