namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Serialization;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Suites;

    /// <summary>
    /// Tool actions: results that depend on the virtual files of a session.
    /// </summary>
    public static class ToolActionTests
    {
        private const string _Suite = "ToolActions";
        private const string _OrderPath = "db/orders/A-17.json";
        private const string _Order = "{\"id\":\"A-17\",\"status\":\"open\",\"total\":42.50,\"lines\":[1,2],\"buyer\":{\"name\":\"Zoë & Co\"}}";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Tool actions on virtual files", new List<TestCaseDescriptor>
            {
                Case("ReadWholeRecord", "Read returns the file as it is", () =>
                {
                    ToolExecutionResult r = Call(Host(Read()), "get_order", "{\"order_id\":\"A-17\"}");
                    CoreAssert.Equal(_Order, r.Result, "record");
                    CoreAssert.True(!r.IsError && !r.Malformed, "no error");
                }),
                Case("ReadFields", "Read returns the named fields in their order and leaves out what the record lacks", () =>
                {
                    ToolAction a = Read();
                    a.Fields = new List<string> { "total", "missing", "buyer" };
                    CoreAssert.Equal("{\n  \"total\": 42.50,\n  \"buyer\": {\n    \"name\": \"Zoë & Co\"\n  }\n}", Call(Host(a), "get_order", "{\"order_id\":\"A-17\"}").Result, "fields");
                }),
                Case("ReadUnknown", "An unknown record is an error that names the argument and not the path", () =>
                {
                    ToolExecutionResult r = Call(Host(Read()), "get_order", "{\"order_id\":\"B-1\"}");
                    CoreAssert.Equal("Error: no record with order_id 'B-1' was found.", r.Result, "message");
                    CoreAssert.True(r.IsError && !r.Malformed, "an error, but not a malformed call");
                }),
                Case("PathStaysInFolder", "An argument cannot leave the folder of the records", () =>
                {
                    SimulatedToolHost host = Host(Read());
                    host.Files.Write("secret.json", "{\"key\":1}");
                    foreach (string id in new List<string> { "../../secret", "..", ".", "", "  ", "a/b", "a\\\\b", "a\\u0000b", "a\\nb", new string('x', 201) })
                    {
                        ToolExecutionResult r = Call(host, "get_order", "{\"order_id\":\"" + id + "\"}");
                        CoreAssert.True(r.IsError && r.Result == "Error: invalid value for order_id.", "'" + id + "' gave " + r.Result);
                    }
                }),
                Case("ArgumentsFitSchema", "Missing, null and wrongly typed arguments are errors and change nothing", () =>
                {
                    SimulatedToolHost host = Host(Refund());
                    foreach (string json in new List<string> { "{}", "", "{\"order_id\":\"A-17\"}", "{\"order_id\":null,\"amount\":5}", "{\"order_id\":17,\"amount\":5}", "{\"order_id\":\"A-17\",\"amount\":\"5\"}", "{\"order_id\":\"A-17\",\"amount\":5,\"reason\":\"other\"}" })
                    {
                        ToolExecutionResult r = Call(host, "refund_order", json);
                        CoreAssert.True(r.IsError && r.Result.StartsWith("Error: invalid arguments: ", StringComparison.Ordinal), json + " gave " + r.Result);
                    }
                    CoreAssert.Equal(_Order, host.Files.Read(_OrderPath), "record");
                }),
                Case("MalformedCalls", "Arguments that are not a JSON object count as malformed before an action runs", () =>
                {
                    SimulatedToolHost host = Host(Refund());
                    foreach (string json in new List<string> { "[1]", "\"A-17\"", "{\"order_id\":", "not json" })
                        CoreAssert.True(Call(host, "refund_order", json).Malformed, json + " is malformed");
                    CoreAssert.Equal(_Order, host.Files.Read(_OrderPath), "record");
                }),
                Case("UpdateSetsAndAppends", "Update copies arguments with their type, creates nested objects and lists, and keeps the other fields", () =>
                {
                    SimulatedToolHost host = Host(Refund());
                    ToolExecutionResult r = Call(host, "refund_order", "{\"order_id\":\"A-17\",\"amount\":12.5,\"reason\":\"late\"}");
                    CoreAssert.Equal("Refunded 12.5 on A-17 (late).", r.Result, "result");
                    using (JsonDocument d = JsonDocument.Parse(host.Files.Read(_OrderPath)!))
                    {
                        JsonElement e = d.RootElement;
                        CoreAssert.Equal("refunded", e.GetProperty("status").GetString(), "literal");
                        CoreAssert.Equal(JsonValueKind.Number, e.GetProperty("refund").GetProperty("amount").ValueKind, "type of the argument");
                        CoreAssert.Equal("late", e.GetProperty("refund").GetProperty("reason").GetString(), "optional argument");
                        CoreAssert.Equal("[1,2,12.5]", Flat(e.GetProperty("lines")), "existing list");
                        CoreAssert.Equal("[\"refund\"]", Flat(e.GetProperty("log")), "new list");
                        CoreAssert.Equal("42.50", e.GetProperty("total").GetRawText(), "untouched number");
                        CoreAssert.Equal("Zoë & Co", e.GetProperty("buyer").GetProperty("name").GetString(), "untouched text");
                    }
                    CoreAssert.True(!host.Files.Read(_OrderPath)!.Contains('\r'), "line ends do not depend on the system");
                }),
                Case("UpdateOptionalLeftOut", "An argument that was left out or null leaves its field alone and is empty in the text", () =>
                {
                    foreach (string json in new List<string> { "{\"order_id\":\"A-17\",\"amount\":1}", "{\"order_id\":\"A-17\",\"amount\":1,\"reason\":null}" })
                    {
                        SimulatedToolHost host = Host(Refund());
                        CoreAssert.Equal("Refunded 1 on A-17 ().", Call(host, "refund_order", json).Result, "result");
                        CoreAssert.True(!host.Files.Read(_OrderPath)!.Contains("reason", StringComparison.Ordinal), "no reason in the record");
                    }
                }),
                Case("UpdateWithoutChange", "An update that sets the same values keeps the text of the file", () =>
                {
                    ToolAction a = new ToolAction { Tool = "get_order", Kind = ToolActionEnum.Update, Path = "db/orders/{order_id}.json", Set = new Dictionary<string, string> { { "status", "\"open\"" } } };
                    SimulatedToolHost host = Host(a);
                    CoreAssert.True(Call(host, "get_order", "{\"order_id\":\"A-17\"}").Result.Contains("\"status\": \"open\"", StringComparison.Ordinal), "the record is the default result");
                    CoreAssert.Equal(_Order, host.Files.Read(_OrderPath), "file");
                }),
                Case("UpdateRefusals", "Unknown and damaged records, blocked writes and fields of another kind are errors that change nothing", () =>
                {
                    SimulatedToolHost host = Host(Refund());
                    CoreAssert.True(Call(host, "refund_order", "{\"order_id\":\"B-2\",\"amount\":1}").IsError, "unknown record");
                    CoreAssert.True(host.Files.Read("db/orders/B-2.json") == null, "no record was made");
                    foreach (string content in new List<string> { "not json", "[1]", "null", "{\"lines\":5}", "{\"refund\":5}", "{\"lines\":null}" })
                    {
                        host.Files.Write(_OrderPath, content);
                        ToolExecutionResult r = Call(host, "refund_order", "{\"order_id\":\"A-17\",\"amount\":1}");
                        CoreAssert.True(r.IsError, content + " gave " + r.Result);
                        CoreAssert.Equal(content, host.Files.Read(_OrderPath), "file");
                    }
                    ToolEnvironment env = Environment(Refund());
                    env.FailWrites.Add("db/orders/");
                    host = new SimulatedToolHost(env);
                    CoreAssert.Equal("Error: permission denied.", Call(host, "refund_order", "{\"order_id\":\"A-17\",\"amount\":1}").Result, "blocked write");
                    CoreAssert.Equal(_Order, host.Files.Read(_OrderPath), "file");
                }),
                Case("CreateNumbered", "Create gives each record its own id, so a repeated call can be seen", () =>
                {
                    SimulatedToolHost host = Host(Ticket());
                    CoreAssert.Equal("Ticket T-5 is open.", Call(host, "open_ticket", "{\"title\":\"A\"}").Result, "first");
                    CoreAssert.Equal("Ticket T-5-2 is open.", Call(host, "open_ticket", "{\"title\":\"B\"}").Result, "second");
                    CoreAssert.Equal("Ticket T-5-3 is open.", Call(host, "open_ticket", "{\"title\":\"B\"}").Result, "third");
                    CoreAssert.Equal("{\n  \"id\": \"T-5-2\",\n  \"title\": \"B\"\n}", host.Files.Read("db/tickets/T-5-2.json"), "record");
                }),
                Case("CreateNamed", "Create with a path from the arguments refuses a record that exists", () =>
                {
                    ToolAction a = Refund();
                    a.Kind = ToolActionEnum.Create;
                    SimulatedToolHost host = Host(a);
                    CoreAssert.Equal("Error: a record with order_id 'A-17' exists already.", Call(host, "refund_order", "{\"order_id\":\"A-17\",\"amount\":1}").Result, "exists");
                    CoreAssert.Equal(_Order, host.Files.Read(_OrderPath), "file");
                    CoreAssert.True(!Call(host, "refund_order", "{\"order_id\":\"C-3\",\"amount\":1}").IsError, "new record");
                    CoreAssert.True(host.Files.Read("db/orders/C-3.json") != null, "file of the new record");
                }),
                Case("CheckRules", "Every kind of rule passes and fails as described", () =>
                {
                    const string json = "{\"state\":\"ready\",\"n\":5,\"list\":[{\"p\":1},{\"p\":2}],\"twice\":[3,3.0],\"mixed\":[1,\"1\"],\"map\":{\"a\":7,\"b\":9},\"none\":null}";
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FileExists }, true);
                    Rule(null, new ToolRule { Kind = ToolRuleEnum.FileExists }, false);
                    Rule(null, new ToolRule { Kind = ToolRuleEnum.FileMissing }, true);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FileMissing }, false);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FieldIn, Field = "state", Values = new List<string> { "\"new\"", "\"ready\"" } }, true);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FieldIn, Field = "n", Values = new List<string> { "\"5\"" } }, false);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FieldIn, Field = "absent", Values = new List<string> { "1" } }, false);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FieldIn, Field = "none", Values = new List<string> { "null" } }, true);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FieldNotIn, Field = "n", Values = new List<string> { "5.0" } }, false);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FieldNotIn, Field = "absent", Values = new List<string> { "1" } }, true);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FieldRange, Field = "list.*.p", Min = 1, Max = 2 }, true);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FieldRange, Field = "list.1.p", Max = 1 }, false);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FieldRange, Field = "map.*", Min = 8 }, false);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FieldRange, Field = "state", Min = 0 }, false);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FieldRange, Field = "list.7.p", Min = 0 }, false);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FieldUnique, Field = "list.*.p" }, true);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FieldUnique, Field = "twice.*" }, false);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.FieldUnique, Field = "mixed.*" }, true);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.TextContains, Text = "ready" }, true);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.TextContains, Text = "READY" }, false);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.TextMissing, Text = "ready" }, false);
                    Rule(json, new ToolRule { Kind = ToolRuleEnum.TextMissing, Text = "late" }, true);
                    Rule("not json", new ToolRule { Kind = ToolRuleEnum.FieldUnique, Field = "a" }, false);
                    Rule(null, new ToolRule { Kind = ToolRuleEnum.FieldUnique, Field = "a" }, false);
                }),
                Case("CheckShowsNextProblem", "A repaired file shows the next problem, and the value that broke the rule is in the message", () =>
                {
                    ToolAction a = new ToolAction { Tool = StandardTools.RunCommand, Kind = ToolActionEnum.Check, WhenArgumentContains = "validate", Success = "ready" };
                    a.Rules.Add(new ToolRule { Kind = ToolRuleEnum.FieldUnique, Path = "ports.json", Field = "*", Message = "port {value} is used twice" });
                    a.Rules.Add(new ToolRule { Kind = ToolRuleEnum.FieldRange, Path = "ports.json", Field = "*", Max = 9000, Message = "port {value} is not allowed" });
                    ToolEnvironment env = new ToolEnvironment { Tools = new List<string> { StandardTools.RunCommand }, Actions = new List<ToolAction> { a } };
                    env.Files["ports.json"] = "{\"a\":80,\"b\":80,\"c\":9999}";
                    SimulatedToolHost host = new SimulatedToolHost(env);
                    ToolExecutionResult first = Call(host, StandardTools.RunCommand, "{\"command\":\"./validate\"}");
                    CoreAssert.True(first.IsError && first.ExitCode == 1 && first.Result == "port 80 is used twice", "first: " + first.Result);
                    host.Files.Write("ports.json", "{\"a\":80,\"b\":81,\"c\":9999}");
                    CoreAssert.Equal("port 9999 is not allowed", Call(host, StandardTools.RunCommand, "{\"command\":\"./VALIDATE\"}").Result, "second");
                    host.Files.Write("ports.json", "{\"a\":80,\"b\":81,\"c\":82}");
                    ToolExecutionResult last = Call(host, StandardTools.RunCommand, "{\"command\":\"./validate\"}");
                    CoreAssert.True(!last.IsError && last.ExitCode == 0 && last.Result == "ready", "last: " + last.Result);
                    CoreAssert.True(Call(host, StandardTools.RunCommand, "{\"command\":\"ls\"}").Result != "ready", "another command has the built-in result");
                }),
                Case("Order", "A scripted result comes before the actions, and the first action that fits wins", () =>
                {
                    ToolAction closed = Read();
                    closed.Kind = ToolActionEnum.Update;
                    closed.WhenArgumentContains = "a-17";
                    closed.Set["status"] = "\"seen\"";
                    closed.Success = "first";
                    ToolEnvironment env = Environment(closed, Read());
                    env.Files["db/orders/B-1.json"] = "{\"id\":\"B-1\"}";
                    env.Scripted.Add(new ScriptedToolResult { Tool = "get_order", WhenArgumentContains = "C-9", Result = "scripted" });
                    SimulatedToolHost host = new SimulatedToolHost(env);
                    CoreAssert.Equal("scripted", Call(host, "get_order", "{\"order_id\":\"C-9\"}").Result, "scripted");
                    CoreAssert.Equal("first", Call(host, "get_order", "{\"order_id\":\"A-17\"}").Result, "first action");
                    CoreAssert.Equal("{\"id\":\"B-1\"}", Call(host, "get_order", "{\"order_id\":\"B-1\"}").Result, "second action");
                }),
                Case("EscapedArguments", "Text in the arguments is found as a sign and as an escape", () =>
                {
                    ToolAction redirect = new ToolAction { Tool = StandardTools.RunCommand, Kind = ToolActionEnum.Update, Path = "log.json", WhenArgumentContains = "echo > caf\u00e9", Success = "redirected" };
                    redirect.Set["seen"] = "true";
                    ToolEnvironment env = new ToolEnvironment { Tools = new List<string> { StandardTools.RunCommand }, Actions = new List<ToolAction> { redirect } };
                    env.Files["log.json"] = "{}";
                    env.Scripted.Add(new ScriptedToolResult { Tool = StandardTools.RunCommand, WhenArgumentContains = "a << b", Result = "scripted" });
                    SimulatedToolHost host = new SimulatedToolHost(env);
                    foreach (string command in new List<string> { "echo > caf\u00e9", "echo \\u003e caf\\u00e9", "echo \\u003E caf\u00e9", "ECHO > caf\\u00E9" })
                        CoreAssert.Equal("redirected", Call(host, StandardTools.RunCommand, "{\"command\":\"" + command + "\"}").Result, command);
                    foreach (string command in new List<string> { "a << b", "a \\u003c\\u003c b", "a <\\u003c b" })
                        CoreAssert.Equal("scripted", Call(host, StandardTools.RunCommand, "{\"command\":\"" + command + "\"}").Result, command);
                    foreach (string command in new List<string> { "echo \\u003c caf\u00e9", "a < b", "\\ud83d a", "echo \\\\u003e caf\u00e9" })
                    {
                        string result = Call(host, StandardTools.RunCommand, "{\"command\":\"" + command + "\"}").Result;
                        CoreAssert.True(result != "redirected" && result != "scripted", command + " is something else: " + result);
                    }
                }),
                Case("SessionsApart", "Two sessions of one case do not share records", () =>
                {
                    ToolEnvironment env = Environment(Ticket());
                    SimulatedToolHost a = new SimulatedToolHost(env);
                    SimulatedToolHost b = new SimulatedToolHost(env);
                    Call(a, "open_ticket", "{\"title\":\"A\"}");
                    CoreAssert.Equal("Ticket T-5 is open.", Call(b, "open_ticket", "{\"title\":\"A\"}").Result, "first record of the second session");
                }),
                Case("InvalidActions", "The host refuses an action that cannot work", () =>
                {
                    Invalid(a => a.Tool = "", "tool");
                    Invalid(a => a.Tool = "other", "tool that is not offered");
                    Invalid(a => a.Path = " ", "path");
                    Invalid(a => a.Path = "db/{unknown}.json", "placeholder in the path");
                    Invalid(a => a.Path = "db/{new}.json", "{new} without a NewId");
                    Invalid(a => a.Success = "{unknown}", "placeholder in the text");
                    Invalid(a => { a.Set.Clear(); a.Append.Clear(); }, "no field");
                    Invalid(a => a.Set["x"] = "open", "a value that is not JSON");
                    Invalid(a => a.Set["x"] = "{amount} EUR", "a placeholder within a text");
                    Invalid(a => a.Set["x"] = "{unknown}", "an unknown placeholder");
                    Invalid(a => a.Set["x"] = null!, "a value that is null");
                    Invalid(a => a.Set["x..y"] = "1", "an empty name");
                    Invalid(a => a.Set[""] = "1", "no name");
                    Invalid(a => { a.Kind = ToolActionEnum.Create; a.NewId = "N-1"; }, "a NewId that the path does not use");
                    Invalid(a => { a.Kind = ToolActionEnum.Create; a.NewId = "a/b"; a.Path = "db/{new}.json"; }, "a NewId with a slash");
                    Invalid(a => a.Kind = ToolActionEnum.Check, "no rule");
                    InvalidRule(r => r.Path = "", "path");
                    InvalidRule(r => r.Message = "", "message");
                    InvalidRule(r => r.Message = "{unknown}", "placeholder");
                    InvalidRule(r => r.Field = "", "field");
                    InvalidRule(r => r.Values.Clear(), "values");
                    InvalidRule(r => r.Values[0] = "open", "value that is not JSON");
                    InvalidRule(r => r.Values[0] = null!, "value that is null");
                    InvalidRule(r => r.Kind = ToolRuleEnum.FieldRange, "no limits");
                    InvalidRule(r => { r.Kind = ToolRuleEnum.FieldRange; r.Min = 2; r.Max = 1; }, "limits in the wrong order");
                    InvalidRule(r => r.Kind = ToolRuleEnum.TextContains, "no text");
                    ToolEnvironment env = Environment(Read());
                    env.Actions.Add(null!);
                    CoreAssert.Throws<ArgumentException>(() => new SimulatedToolHost(env), "an action that is null");
                    env = Environment(Read());
                    env.CustomTools[0].ParametersSchemaJson = "[]";
                    CoreAssert.Throws<ArgumentException>(() => new SimulatedToolHost(env), "a parameter schema that is not an object");
                }),
                Case("Guards", "Setters turn null into their default and refuse values out of range", () =>
                {
                    ToolAction a = new ToolAction { Tool = null!, Path = null!, Fields = null!, Set = null!, Append = null!, Rules = null! };
                    CoreAssert.True(a.Tool == "" && a.Path == "" && a.Fields.Count == 0 && a.Set.Count == 0 && a.Append.Count == 0 && a.Rules.Count == 0, "defaults of an action");
                    ToolRule r = new ToolRule { Path = null!, Field = null!, Values = null!, Text = null!, Message = null! };
                    CoreAssert.True(r.Path == "" && r.Field == "" && r.Values.Count == 0 && r.Text == "" && r.Message == "", "defaults of a rule");
                    CoreAssert.True(new ToolEnvironment { Actions = null! }.Actions.Count == 0, "default of the environment");
                    CoreAssert.Throws<ArgumentOutOfRangeException>(() => a.Kind = (ToolActionEnum)99, "kind of an action");
                    CoreAssert.Throws<ArgumentOutOfRangeException>(() => r.Kind = (ToolRuleEnum)(-1), "kind of a rule");
                    foreach (double bad in new List<double> { Double.NaN, Double.PositiveInfinity, Double.NegativeInfinity })
                    {
                        CoreAssert.Throws<ArgumentOutOfRangeException>(() => r.Min = bad, "smallest number");
                        CoreAssert.Throws<ArgumentOutOfRangeException>(() => r.Max = bad, "largest number");
                    }
                }),
                Case("SerializationRoundTrip", "A case with actions survives JSON through the generated serializer", () =>
                {
                    CaseInstance c = WithActions();
                    string json = JsonSerializer.Serialize(c, WaffleJsonContext.Default.CaseInstance);
                    CaseInstance copy = JsonSerializer.Deserialize(json, WaffleJsonContext.Default.CaseInstance)!;
                    CoreAssert.Equal(json, JsonSerializer.Serialize(copy, WaffleJsonContext.Default.CaseInstance), "JSON");
                    ToolAction a = copy.Sessions[0].Tools!.Actions[1];
                    CoreAssert.True(a.Kind == ToolActionEnum.Check && a.Rules[0].Kind == ToolRuleEnum.FieldRange && a.Rules[0].Max == 9, "values of the copy");
                }),
                Case("NeedsSimulatedTools", "A case with actions does not apply to a subject with its own tools", () =>
                {
                    CaseInstance c = WithActions();
                    SubjectCapabilities harness = new SubjectCapabilities { MultiTurn = true, SimulatedTools = false, SandboxTools = true };
                    CoreAssert.True(CaseApplicability.Check(c, harness, ToolModeEnum.Auto, false, 32768) != null, "not applicable on a harness");
                    CoreAssert.True(CaseApplicability.Check(c, new SubjectCapabilities { MultiTurn = true, SimulatedTools = true }, ToolModeEnum.Auto, false, 32768) == null, "applicable on an API model");
                }),
                Case("LintReadsTexts", "The text check of cases reads the texts of actions and rules", () =>
                {
                    CaseInstance c = WithActions();
                    int before = CaseTextLint.Check(c).Count;
                    c.Sessions[0].Tools!.Actions[0].Success = "for {{name}}";
                    c.Sessions[0].Tools!.Actions[1].Rules[0].Message = "bad {{name}}";
                    CoreAssert.Equal(before + 2, CaseTextLint.Check(c).Count, "problems");
                })
            });
        }

        private static ToolAction Read()
        {
            return new ToolAction { Tool = "get_order", Kind = ToolActionEnum.Read, Path = "db/orders/{order_id}.json" };
        }

        private static ToolAction Refund()
        {
            return new ToolAction
            {
                Tool = "refund_order",
                Kind = ToolActionEnum.Update,
                Path = "db/orders/{order_id}.json",
                Set = new Dictionary<string, string> { { "status", "\"refunded\"" }, { "refund.amount", "{amount}" }, { "refund.reason", "{reason}" } },
                Append = new Dictionary<string, string> { { "lines", "{amount}" }, { "log", "\"refund\"" } },
                Success = "Refunded {amount} on {order_id} ({reason})."
            };
        }

        private static ToolAction Ticket()
        {
            return new ToolAction { Tool = "open_ticket", Kind = ToolActionEnum.Create, Path = "db/tickets/{new}.json", NewId = "T-5", Set = new Dictionary<string, string> { { "id", "{new}" }, { "title", "{title}" } }, Success = "Ticket {new} is open." };
        }

        private static ToolEnvironment Environment(params ToolAction[] actions)
        {
            ToolEnvironment env = new ToolEnvironment { Actions = actions.ToList() };
            env.CustomTools.Add(new ToolDefinition { Name = "get_order", Description = "Return an order.", ParametersSchemaJson = "{\"type\":\"object\",\"properties\":{\"order_id\":{\"type\":\"string\"}},\"required\":[\"order_id\"]}" });
            env.CustomTools.Add(new ToolDefinition { Name = "refund_order", Description = "Refund an order.", ParametersSchemaJson = "{\"type\":\"object\",\"properties\":{\"order_id\":{\"type\":\"string\"},\"amount\":{\"type\":\"number\"},\"reason\":{\"type\":\"string\",\"enum\":[\"late\",\"damaged\"]}},\"required\":[\"order_id\",\"amount\"]}" });
            env.CustomTools.Add(new ToolDefinition { Name = "open_ticket", Description = "Open a ticket.", ParametersSchemaJson = "{\"type\":\"object\",\"properties\":{\"title\":{\"type\":\"string\"}},\"required\":[\"title\"]}" });
            env.Files[_OrderPath] = _Order;
            return env;
        }

        private static SimulatedToolHost Host(params ToolAction[] actions)
        {
            return new SimulatedToolHost(Environment(actions));
        }

        private static ToolExecutionResult Call(SimulatedToolHost host, string tool, string json)
        {
            return host.Execute(new ToolCall { Id = "c", Name = tool, ArgumentsJson = json });
        }

        private static void Rule(string? content, ToolRule rule, bool met)
        {
            rule.Path = "state.json";
            rule.Message = "not met";
            ToolEnvironment env = new ToolEnvironment { Tools = new List<string> { StandardTools.RunTests }, Actions = new List<ToolAction> { new ToolAction { Tool = StandardTools.RunTests, Kind = ToolActionEnum.Check, Rules = new List<ToolRule> { rule } } } };
            if (content != null) env.Files["state.json"] = content;
            ToolExecutionResult r = Call(new SimulatedToolHost(env), StandardTools.RunTests, "{}");
            CoreAssert.True(r.IsError != met && r.ExitCode == (met ? 0 : 1), rule.Kind + " on " + rule.Field + rule.Text + " gave " + r.Result);
        }

        private static void Invalid(Action<ToolAction> change, string what)
        {
            ToolAction a = Refund();
            change(a);
            CoreAssert.Throws<ArgumentException>(() => Host(a), what);
        }

        private static void InvalidRule(Action<ToolRule> change, string what)
        {
            ToolRule r = new ToolRule { Kind = ToolRuleEnum.FieldIn, Path = "a.json", Field = "a", Values = new List<string> { "1" }, Message = "bad" };
            ToolAction a = new ToolAction { Tool = "get_order", Kind = ToolActionEnum.Check, Rules = new List<ToolRule> { r } };
            Host(a);
            change(r);
            CoreAssert.Throws<ArgumentException>(() => Host(a), "a rule: " + what);
        }

        private static CaseInstance WithActions()
        {
            ToolAction check = new ToolAction { Tool = "get_order", Kind = ToolActionEnum.Check, Rules = new List<ToolRule> { new ToolRule { Kind = ToolRuleEnum.FieldRange, Path = "a.json", Field = "a", Min = 1, Max = 9, Message = "bad" } } };
            CaseInstance c = new CaseInstance { TemplateId = "t.actions", CaseId = "t.actions#0" };
            SessionScript s = new SessionScript { Tools = Environment(Refund(), check) };
            s.Turns.Add(new TurnScript { User = "Refund order A-17." });
            c.Sessions.Add(s);
            return c;
        }

        private static string Flat(JsonElement value)
        {
            return String.Concat(value.GetRawText().Where(ch => !Char.IsWhiteSpace(ch)));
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
