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
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Tools about what can be measured and with which settings.
    /// </summary>
    internal static class CatalogTools
    {
        private const string _Group = "Catalog";
        private const string _Definition = "The whole test: dimension, subDimension, kind (trap, control or standard), prompt or turns, reference (the correct answer) and graders with type and checks. Other fields are requires, description, system, paraphrases, parameters, tools, referenceToolCalls and hints. waffle_copy_test returns a working example.";
        private static readonly string[] _None = Array.Empty<string>();
        private static readonly string[] _Named = new string[] { "created", "name" };

        /// <summary>
        /// Every tool of the group.
        /// </summary>
        /// <returns>Tools.</returns>
        public static IEnumerable<McpTool> All()
        {
            yield return McpLists.Create<EnumerationQuery, DimensionInfo>(_Group, "waffle_enumerate_dimensions", "List dimensions",
                "Lists the dimensions Waffle measures, with their selection groups and number of templates. Use an id or a group in the selection of waffle_plan_run and waffle_start_run.",
                new List<McpParameter> { McpParameter.Text("search", "Text that must appear in the id, name or description, ignoring case.", 256) }, _None, null, null, false,
                (call, filter) => call.Services.Catalog.ListDimensionsAsync(filter, call.Token));
            yield return McpLists.Create<TemplateFilter, TemplateInfo>(_Group, "waffle_enumerate_templates", "List case templates",
                "Lists the case templates of the built-in suites, of the own suites, of both, or of one stored suite. A template id can be used in the selection of a run, with the suite in suiteIds for one of an own suite.",
                new List<McpParameter>
                {
                    McpParameter.Id("suiteId", "Stored suite to list, whatever origin says. Default: the suites of origin.", false),
                    McpParameter.Choice("origin", "Whose suites to list.", new string[] { "all", "builtIn", "own" }, "builtIn"),
                    McpParameter.Text("dimension", "Only this dimension id.", 128),
                    McpParameter.Text("subDimension", "Only this sub-dimension id.", 128),
                    McpParameter.Choice("kind", "Only this kind.", new string[] { "trap", "control", "standard" }),
                    McpParameter.Flag("enabled", "Only tests that are on, or only those that were turned off."),
                    McpParameter.Flag("changed", "Only tests of the built-in suites that your tenant changed, or only the originals."),
                    McpParameter.Text("search", "Text that must appear in the id or description, ignoring case.", 256)
                }, _None, null, null, false, (call, filter) => call.Services.Catalog.ListTemplatesAsync(call.Caller, filter, call.Token), true);
            yield return McpLists.Create<SuiteFilter, Suite>(_Group, "waffle_enumerate_suites", "List suites",
                "Lists suites, which are sets of case templates. Pass the id of a stored suite in suiteIds of a run to use it beside the built-in ones.",
                McpLists.Common(_Named, "the name or description").Prepend(McpParameter.Flag("valid", "Only suites that passed validation, or only ones that did not.")).Prepend(McpParameter.Flag("builtIn", "Only built-in suites, or only stored ones.")).ToList(),
                _None, new string[] { "id", "name", "description", "builtIn", "valid", "suiteCount", "templateCount", "dimensions", "errors", "updatedUtc" }, "waffle_enumerate_templates with suiteId lists the templates of a suite.", false,
                (call, filter) => call.Services.Catalog.ListSuitesAsync(call.Caller, filter, call.Token));
            yield return McpLists.Create<PackFilter, Pack>(_Group, "waffle_enumerate_packs", "List task packs",
                "Lists task packs: own ones, or with origin also those that ship with Waffle, which can be read and copied but not run. The server itself does not run packs. A run with packIds needs a runner that approved the hash of the pack, and gets noExecutor without one.",
                McpLists.Common(_Named, "the name or description").Prepend(McpParameter.Flag("valid", "Only packs that passed validation, or only ones that did not.")).Prepend(McpParameter.Text("language", "Only packs about this, such as code.", 128)).Prepend(McpParameter.Choice("origin", "Whose packs to list.", new string[] { "own", "builtIn", "all" }, "own")).ToList(),
                _None, new string[] { "id", "name", "description", "builtIn", "version", "language", "hash", "taskCount", "valid", "errors", "updatedUtc" }, "waffle_get_pack returns the tasks and values of a pack.", false,
                (call, filter) => call.Services.Catalog.ListPacksAsync(call.Caller, filter, call.Token));
            yield return McpLists.Create<ProfileFilter, Profile>(_Group, "waffle_enumerate_profiles", "List run profiles",
                "Lists run profiles, which hold the settings and limits of a run. The built-in profiles quick, standard and thorough differ in trials and cases for each dimension, and set no token or cost limit.",
                McpLists.Common(_Named, "the name or description").Prepend(McpParameter.Flag("builtIn", "Only built-in profiles, or only stored ones.")).ToList(),
                _None, new string[] { "id", "name", "description", "builtIn", "updatedUtc" }, "waffle_get_profile returns the document of a profile.", false,
                (call, filter) => call.Services.Profiles.ListAsync(call.Caller, filter, call.Token));
            yield return new McpTool(_Group, "waffle_get_profile", "Get a run profile", RoleEnum.Viewer,
                "Returns one run profile with its document. To see the value every setting gets, use waffle_resolve_profile.",
                new List<McpParameter> { McpParameter.Id("profileId", "Profile, from waffle_enumerate_profiles.") },
                async call => McpShape.Object(await call.Services.Profiles.ReadAsync(call.Caller, call.Id("profileId"), call.Token).ConfigureAwait(false)))
            {
                Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return new McpTool(_Group, "waffle_resolve_profile", "Resolve run settings", RoleEnum.Viewer,
                "Returns the settings a run would use, each with its unit, value and where the value came from. By default it leaves out settings without a value. Give dimension, subDimension or template to see the values for that scope.",
                new List<McpParameter>
                {
                    McpParameter.Id("profileId", "Profile. Default: none, which shows the standard values.", false),
                    McpParameter.Json("settings", "Run settings that replace those of the profile, such as {\"trials\": 5, \"limits\": {\"maxCostUsd\": 2}}."),
                    McpParameter.Text("dimension", "Dimension to resolve for.", 128),
                    McpParameter.Text("subDimension", "Sub-dimension to resolve for.", 128),
                    McpParameter.Text("template", "Template to resolve for.", 256),
                    McpParameter.Choice("step", "Only settings of this step.", new string[] { "behavior", "judging", "performance", "packs" }),
                    McpParameter.Flag("includeUnset", "Include settings that have no value.", false)
                }.Concat(McpLists.Paging()).ToList(),
                async call =>
                {
                    ProfileResolveResponse all = await call.Services.Profiles.ResolveAsync(call.Caller, call.To<ProfileResolveRequest>("step", "includeUnset", "maxResults", "skip", "continuationToken"), call.Token).ConfigureAwait(false);
                    string? step = call.Text("step");
                    bool unset = call.Flag("includeUnset");
                    List<ResolvedSetting> settings = all.Settings.Where(s => (step == null || s.Step == step) && (unset || s.Value != null)).ToList();
                    return McpShape.Page(McpShape.PageOf(settings, call), McpShape.FieldsOf(typeof(ResolvedSetting)), null);
                })
            {
                IsList = true,
                Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.ProfileInvalid, ErrorCodes.InvalidContinuationToken }
            };
            yield return new McpTool(_Group, "waffle_get_test", "Get a test", RoleEnum.Viewer,
                "Returns one test of a suite: its definition, what is wrong with it, and whether it can be changed or copied. Keep suiteHash for waffle_update_test and testHash for the other tools. The common text of a built-in or generated test cannot be changed, but its cases and its use can: see waffle_enumerate_test_cases and waffle_change_test.",
                new List<McpParameter> { McpParameter.Id("suiteId", "Suite, from waffle_enumerate_suites."), McpParameter.Text("testId", "Test, an id from waffle_enumerate_templates.", 256, true) },
                async call => McpShape.Object(await call.Services.Tests.ReadAsync(call.Caller, call.Id("suiteId"), call.Id("testId"), call.Token).ConfigureAwait(false)))
            {
                Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return new McpTool(_Group, "waffle_check_test", "Check a test", RoleEnum.Viewer,
                "Tries a written test without storing it: problems with their place, up to five example cases, and whether the correct answer passes each check. With a reply it also grades that text. Calls no model and no judge.",
                new List<McpParameter>
                {
                    McpParameter.Json("definition", _Definition, true),
                    McpParameter.Json("case", "One case of the test, as waffle_get_test_case returns it, to try that alone."),
                    McpParameter.Id("suiteId", "Stored suite the test is or will be in, whose phrase lists and files it can use.", false),
                    McpParameter.Whole("seed", "Seed of the examples.", Int32.MinValue, Int32.MaxValue, 1),
                    McpParameter.Text("reply", "A reply to grade, for a test with one turn and no tools.", TestLimits.MaxText),
                    McpParameter.Whole("example", "Example that the reply answers.", 0, 4, 0)
                },
                async call => McpShape.Object(await call.Services.Tests.CheckAsync(call.Caller, call.To<TestCheckRequest>(), call.Token).ConfigureAwait(false)))
            {
                Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return new McpTool(_Group, "waffle_explain_patterns", "Explain patterns", RoleEnum.Viewer,
                "Explains regular expressions of a test by texts that fit them, and tries them on a sample with the options of the graders. A pattern that starts with re: is a keyword, which ignores case.",
                new List<McpParameter>
                {
                    McpParameter.Texts("patterns", "Patterns as a test writes them.", TestLimits.MaxItems, TestLimits.MaxValue, true),
                    McpParameter.Text("sample", "Text to try them on.", TestLimits.MaxText)
                },
                async call => McpShape.Object(await call.Services.Tests.PatternsAsync(call.Caller, call.To<TestPatternRequest>(), call.Token).ConfigureAwait(false)));
            yield return new McpTool(_Group, "waffle_copy_test", "Copy a test", RoleEnum.Viewer,
                "Turns a case of any template into the definition of a written test, which waffle_create_test can store. A written test is copied whole. Stores nothing. When copyable is false, copyBlock says why, and fittingCases how many cases fit.",
                new List<McpParameter>
                {
                    McpParameter.Text("templateId", "Template, from waffle_enumerate_templates.", 256, true),
                    McpParameter.Whole("seed", "Seed of the case.", Int32.MinValue, Int32.MaxValue, 1),
                    McpParameter.Whole("variant", "Variant of the case.", 0, 19, 0),
                    McpParameter.Text("caseId", "Case, for a template that makes several of one variant. Default: the first.", 512),
                    McpParameter.Choice("cases", "How many cases the copy has: one, as many as count says, or all of the standard plan.", Enum.GetValues<TestCopyCasesEnum>().Select(c => ServerJson.EnumText(c)).ToList(), "one"),
                    McpParameter.Whole("count", "Number of cases, with cases count.", 1, TestLimits.MaxCases),
                    McpParameter.Choice("factoryTests", "For a test that ships with Waffle: with the changes of your tenant, or the original. Default: with its changes.", Enum.GetValues<FactoryTestsEnum>().Select(f => ServerJson.EnumText(f)).ToList()),
                    McpParameter.Texts("suiteIds", "Stored suites to load beside the built-in ones. Needed for a template of an own suite.", 32, 64)
                },
                async call => McpShape.Object(await call.Services.Tests.CopyAsync(call.Caller, call.Id("templateId"), call.To<TestCopyRequest>("templateId"), call.Token).ConfigureAwait(false)))
            {
                Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return new McpTool(_Group, "waffle_create_test", "Create a test", RoleEnum.TenantAdministrator,
                "Adds a written test to an own suite. The server makes its id from the name and the dimension. Refuses a test with problems, so try it with waffle_check_test first. A run uses it when suiteIds names its suite.",
                new List<McpParameter>
                {
                    McpParameter.Id("suiteId", "Own suite, from waffle_enumerate_suites."),
                    McpParameter.Text("name", "Name, from which the id is made.", 128, true),
                    McpParameter.Json("definition", _Definition, true)
                },
                async call => McpShape.Object(await call.Services.Tests.CreateAsync(call.Caller, call.Id("suiteId"), call.To<TestRequest>("suiteId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict, ErrorCodes.BuiltIn }
            };
            yield return new McpTool(_Group, "waffle_update_test", "Change a test", RoleEnum.TenantAdministrator,
                "Replaces the definition of a written test in an own suite. Send the whole definition as waffle_get_test returned it, with your changes. Fields you leave out are removed from the test, except its cases, which have tools of their own.",
                new List<McpParameter>
                {
                    McpParameter.Id("suiteId", "Own suite, from waffle_enumerate_suites."),
                    McpParameter.Text("testId", "Test, from waffle_enumerate_templates.", 256, true),
                    McpParameter.Json("definition", _Definition, true),
                    McpParameter.Text("suiteHash", "suiteHash from waffle_get_test. The call fails when the suite changed since.", 256, true)
                },
                async call => McpShape.Object(await call.Services.Tests.UpdateAsync(call.Caller, call.Id("suiteId"), call.Id("testId"), call.To<TestRequest>("suiteId", "testId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict, ErrorCodes.BuiltIn, ErrorCodes.InvalidState }
            };
            yield return new McpTool(_Group, "waffle_delete_test", "Delete a test", RoleEnum.TenantAdministrator,
                "Deletes a test from an own suite. It cannot be brought back. Results of runs that used it stay.",
                new List<McpParameter>
                {
                    McpParameter.Id("suiteId", "Own suite, from waffle_enumerate_suites."),
                    McpParameter.Text("testId", "Test, from waffle_enumerate_templates.", 256, true),
                    McpParameter.Text("suiteHash", "suiteHash from waffle_get_test. The call fails when the suite changed since.", 256, true)
                },
                async call =>
                {
                    await call.Services.Tests.DeleteAsync(call.Caller, call.Id("suiteId"), call.Id("testId"), call.Id("suiteHash"), call.Token).ConfigureAwait(false);
                    return new JsonObject { ["id"] = call.Id("testId"), ["deleted"] = true };
                })
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict, ErrorCodes.BuiltIn }
            };
        }
    }
}
