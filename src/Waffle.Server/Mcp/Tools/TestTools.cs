namespace Waffle.Server.Mcp.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Tools for the single cases of tests, for changes of the tests that ship with Waffle, and for several tests at once.
    /// </summary>
    internal static class TestTools
    {
        private const string _Group = "Catalog";
        private const string _Hash = "testHash that was read with the test or the case. The call fails when the test changed since.";
        private const string _Case = "The whole case: prompt or turns, reference (the correct answer) and graders with type and checks. Other fields are name, system, kind, parameters, tools, referenceToolCalls and hints. waffle_get_test_case returns an example.";
        private static readonly string[] _Place = new string[] { "suiteId", "testId" };
        private static readonly List<string> _Writes = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict };

        /// <summary>
        /// Every tool of the group.
        /// </summary>
        /// <returns>Tools.</returns>
        public static IEnumerable<McpTool> All()
        {
            yield return McpLists.Create<TestCaseFilter, TestCaseInfo>(_Group, "waffle_enumerate_test_cases", "List the cases of a test",
                "Lists the cases that a test asks: those its generator makes, those of them that were changed, and own ones. A generated case that was left out has enabled false.",
                Test(null).Concat(new McpParameter[]
                {
                    McpParameter.Choice("origin", "Only cases of this origin.", Enum.GetValues<TestCaseOriginEnum>().Select(o => ServerJson.EnumText(o)).ToList()),
                    McpParameter.Flag("enabled", "Only cases that runs ask, or only those that are left out."),
                    McpParameter.Whole("seed", "Seed of the generated cases.", Int32.MinValue, Int32.MaxValue, 1),
                    McpParameter.Text("search", "Text that must appear in the id, name, question or answer, ignoring case.", 256)
                }).ToList(), _Place, null, "waffle_get_test_case returns the whole case for a key.", false,
                (call, filter) => call.Services.TestCases.ListAsync(call.Caller, call.Id("suiteId"), call.Id("testId"), filter, call.Token), true);
            yield return new McpTool(_Group, "waffle_get_test_case", "Get a case of a test", RoleEnum.Viewer,
                "Returns one case as a definition that waffle_update_test_case can store again with changes. For a changed case it also returns the original. Keep testHash for a change.",
                Test(McpParameter.Text("key", "Key of the case, from waffle_enumerate_test_cases.", 256, true)).Append(McpParameter.Whole("seed", "Seed of a generated case.", Int32.MinValue, Int32.MaxValue, 1)).ToList(),
                async call => McpShape.Object(await call.Services.TestCases.ReadAsync(call.Caller, call.Id("suiteId"), call.Id("testId"), call.Id("key"), call.To<TestCaseFilter>("suiteId", "testId", "key").Seed, call.Token).ConfigureAwait(false)))
            {
                Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return new McpTool(_Group, "waffle_add_test_cases", "Add cases to a test", RoleEnum.TenantAdministrator,
                "Adds a case to a test, or writes out generated cases so that they stay as they are. Give one of definition, from and count. It also works for tests that ship with Waffle: only your tenant sees the change.",
                Test(McpParameter.Text("testHash", _Hash, 256, true)).Concat(new McpParameter[]
                {
                    McpParameter.Json("definition", _Case),
                    McpParameter.Texts("from", "Keys of generated cases to write out.", TestLimits.MaxCases, 256),
                    McpParameter.Whole("count", "Write out this many generated cases, from the first.", 1, TestLimits.MaxCases),
                    McpParameter.Whole("seed", "Seed of the generated cases.", Int32.MinValue, Int32.MaxValue, 1)
                }).ToList(), async call =>
                {
                    TestCaseRequest request = call.To<TestCaseRequest>("suiteId", "testId", "definition");
                    if (call.To<TestCaseUpdateRequest>("suiteId", "testId", "from", "count", "seed").Definition is TestCaseDefinition definition) request.Cases = new List<TestCasePlacement> { new TestCasePlacement { Definition = definition } };
                    return McpShape.Object(await call.Services.TestCases.AddAsync(call.Caller, call.Id("suiteId"), call.Id("testId"), request, call.Token).ConfigureAwait(false));
                })
            {
                Changes = true, Errors = _Writes
            };
            yield return new McpTool(_Group, "waffle_update_test_case", "Change a case of a test", RoleEnum.TenantAdministrator,
                "Replaces a case. A generated case becomes a written one in its place, with the same id. Send the whole definition as waffle_get_test_case returned it, with your changes. Fields you leave out are removed.",
                Test(McpParameter.Text("key", "Key of the case, from waffle_enumerate_test_cases.", 256, true)).Concat(new McpParameter[] { McpParameter.Text("testHash", _Hash, 256, true), McpParameter.Json("definition", _Case, true) }).ToList(),
                async call => McpShape.Object(await call.Services.TestCases.UpdateAsync(call.Caller, call.Id("suiteId"), call.Id("testId"), call.Id("key"), call.To<TestCaseUpdateRequest>("suiteId", "testId", "key"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Destructive = true, Errors = _Writes
            };
            yield return new McpTool(_Group, "waffle_act_on_test_cases", "Remove, restore or copy cases", RoleEnum.TenantAdministrator,
                "Does one thing with several cases of a test. delete removes own cases and leaves generated ones out. restore brings back the generated cases. duplicate makes own copies. The answer has the removed definitions.",
                Test(McpParameter.Text("testHash", _Hash, 256, true)).Concat(new McpParameter[]
                {
                    McpParameter.Texts("keys", "Keys of the cases, from waffle_enumerate_test_cases.", TestLimits.MaxBulk, 256, true),
                    McpParameter.Choice("action", "What to do. Needed.", Enum.GetValues<TestCaseActionEnum>().Select(a => ServerJson.EnumText(a)).ToList()),
                    McpParameter.Whole("seed", "Seed of the generated cases.", Int32.MinValue, Int32.MaxValue, 1)
                }).ToList(),
                async call => McpShape.Object(await call.Services.TestCases.BulkAsync(call.Caller, call.Id("suiteId"), call.Id("testId"), call.To<TestCaseBulkRequest>("suiteId", "testId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Destructive = true, Errors = _Writes
            };
            yield return new McpTool(_Group, "waffle_change_test", "Change how a test is used", RoleEnum.TenantAdministrator,
                "Turns a test on or off, uses its written cases alone, or changes its description or the numbers of its generator. It also works for tests that ship with Waffle: only your tenant sees the change, and scores with it are not ranked with those of the originals.",
                Test(McpParameter.Text("testHash", _Hash, 256, true)).Concat(new McpParameter[]
                {
                    McpParameter.Flag("enabled", "Whether runs use the test."),
                    McpParameter.Flag("casesOnly", "Whether only written cases are asked and none are generated."),
                    McpParameter.Text("description", "What the test is about.", TestLimits.MaxValue),
                    McpParameter.Json("options", "Numbers of the generator by name, each as a list, such as {\"levels\": [2, 4]}. waffle_get_test lists the names in options.")
                }).ToList(), async call =>
                {
                    TestChangeRequest request = call.To<TestChangeRequest>("suiteId", "testId", "options");
                    if (call.Arguments["options"] is JsonObject options) request.Options = Options(options);
                    return McpShape.Object(await call.Services.TestCases.ChangeAsync(call.Caller, call.Id("suiteId"), call.Id("testId"), request, call.Token).ConfigureAwait(false));
                })
            {
                Changes = true, Errors = _Writes
            };
            yield return new McpTool(_Group, "waffle_act_on_tests", "Do one thing with several tests", RoleEnum.TenantAdministrator,
                "Turns tests of one suite on or off, copies or moves them into an own suite, deletes own tests, or restores the originals of tests that ship with Waffle. When one of them has a problem, nothing changes. A deleted or restored test cannot be brought back with a tool.",
                new List<McpParameter>
                {
                    McpParameter.Id("suiteId", "Suite of the tests, from waffle_enumerate_suites."),
                    McpParameter.Map("tests", "Id of each test and its testHash, both from waffle_enumerate_templates. Needed.", TestLimits.MaxBulk, 256),
                    McpParameter.Choice("action", "What to do. Needed.", Enum.GetValues<TestActionEnum>().Where(a => a != TestActionEnum.PutBack).Select(a => ServerJson.EnumText(a)).ToList()),
                    McpParameter.Id("targetSuiteId", "Own suite that gets the tests, for copy and move.", false),
                    McpParameter.Choice("cases", "Which cases a copy of a generated test has: the first, the first count, or all.", Enum.GetValues<TestCopyCasesEnum>().Select(c => ServerJson.EnumText(c)).ToList(), "all"),
                    McpParameter.Whole("count", "Number of cases, with cases count.", 1, TestLimits.MaxCases)
                }, async call =>
                {
                    TestBulkRequest request = call.To<TestBulkRequest>("suiteId", "tests");
                    if (call.Arguments["tests"] is JsonObject tests) request.Tests = tests.Select(t => new TestReference { SuiteId = call.Id("suiteId"), Id = t.Key, TestHash = t.Value!.GetValue<string>() }).ToList();
                    TestBulkResponse done = await call.Services.TestBulk.RunAsync(call.Caller, request, call.Token).ConfigureAwait(false);
                    // The way back can be large, and no tool takes it.
                    foreach (TestBulkResult result in done.Results) result.Undo = null;
                    return McpShape.Object(done);
                })
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict, ErrorCodes.BuiltIn }
            };
            yield return McpLists.Create<EnumerationQuery, TestChange>(_Group, "waffle_enumerate_test_changes", "List changed tests",
                "Lists the tests that ship with Waffle and that your tenant changed or turned off, with what differs from the original. New runs use the changed tests, unless factoryTests is original.",
                new List<McpParameter> { McpParameter.Text("search", "Text that must appear in the id of the test, ignoring case.", 256) }, Array.Empty<string>(), null, "waffle_act_on_tests with the action restore brings the originals back.", false,
                (call, filter) => call.Services.TestBulk.ListChangesAsync(call.Caller, filter, call.Token));
        }

        private static List<McpParameter> Test(McpParameter? next)
        {
            List<McpParameter> ret = new List<McpParameter> { McpParameter.Id("suiteId", "Suite, from waffle_enumerate_suites."), McpParameter.Text("testId", "Test, from waffle_enumerate_templates.", 256, true) };
            if (next != null) ret.Add(next);
            return ret;
        }

        private static List<TestOptionValue> Options(JsonObject options)
        {
            List<TestOptionValue> ret = new List<TestOptionValue>();
            foreach (KeyValuePair<string, JsonNode?> option in options)
            {
                List<int> values = new List<int>();
                foreach (JsonNode? item in option.Value as JsonArray ?? new JsonArray(option.Value?.DeepClone()))
                {
                    if (item is not JsonValue number || !number.TryGetValue(out int value)) throw ServerException.Invalid("options", "invalid", "`options." + option.Key + "` must be a list of whole numbers.");
                    values.Add(value);
                }
                ret.Add(new TestOptionValue { Name = option.Key, Values = values });
            }
            return ret;
        }
    }
}
