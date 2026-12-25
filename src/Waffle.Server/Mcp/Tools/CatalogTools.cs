namespace Waffle.Server.Mcp.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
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
                "Lists the case templates of the built-in suites or of one stored suite. A template id can be used in the selection of a run.",
                new List<McpParameter>
                {
                    McpParameter.Id("suiteId", "Stored suite to list. Default: the built-in suites.", false),
                    McpParameter.Text("dimension", "Only this dimension id.", 128),
                    McpParameter.Text("subDimension", "Only this sub-dimension id.", 128),
                    McpParameter.Choice("kind", "Only this kind.", new string[] { "trap", "control", "standard" }),
                    McpParameter.Text("search", "Text that must appear in the id or description, ignoring case.", 256)
                }, _None, null, null, false, (call, filter) => call.Services.Catalog.ListTemplatesAsync(call.Caller, filter, call.Token), true);
            yield return McpLists.Create<SuiteFilter, Suite>(_Group, "waffle_enumerate_suites", "List suites",
                "Lists suites, which are sets of case templates. Pass the id of a stored suite in suiteIds of a run to use it beside the built-in ones.",
                McpLists.Common(_Named, "the name or description").Prepend(McpParameter.Flag("valid", "Only suites that passed validation, or only ones that did not.")).Prepend(McpParameter.Flag("builtIn", "Only built-in suites, or only stored ones.")).ToList(),
                _None, new string[] { "id", "name", "description", "builtIn", "valid", "suiteCount", "templateCount", "dimensions", "errors", "updatedUtc" }, "waffle_enumerate_templates with suiteId lists the templates of a suite.", false,
                (call, filter) => call.Services.Catalog.ListSuitesAsync(call.Caller, filter, call.Token));
            yield return McpLists.Create<PackFilter, Pack>(_Group, "waffle_enumerate_packs", "List task packs",
                "Lists stored task packs. The server itself does not run packs. A run with packIds needs a runner that approved the hash of the pack, and gets noExecutor without one.",
                McpLists.Common(_Named, "the name or description").Prepend(McpParameter.Flag("valid", "Only packs that passed validation, or only ones that did not.")).Prepend(McpParameter.Text("language", "Only this toolchain or language.", 128)).ToList(),
                _None, new string[] { "id", "name", "description", "version", "language", "hash", "taskCount", "valid", "errors", "updatedUtc" }, null, false,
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
        }
    }
}
