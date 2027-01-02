namespace Waffle.Server.Mcp.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Services;

    /// <summary>
    /// Tools that store suites and run profiles, check them and show what tests can use.
    /// </summary>
    internal static class CatalogAdminTools
    {
        private const string _Group = "Catalog";

        /// <summary>
        /// Every tool of the group.
        /// </summary>
        /// <returns>Tools.</returns>
        public static IEnumerable<McpTool> All()
        {
            yield return new McpTool(_Group, "waffle_get_suite_file", "Get a file of a suite", RoleEnum.Viewer,
                "Returns one file of a suite with its text, which is the JSON that defines its tests. waffle_get_test returns a single test in a form that can be changed.",
                new List<McpParameter>
                {
                    McpParameter.Id("suiteId", "Suite, from waffle_enumerate_suites."),
                    McpParameter.Id("fileId", "File, from waffle_enumerate_suite_files.")
                },
                async call => McpShape.Object(await call.Services.Catalog.ReadSuiteFileAsync(call.Caller, call.Id("suiteId"), call.Id("fileId"), call.Token).ConfigureAwait(false)))
            {
                Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return McpLists.Create<SuiteFileFilter, SuiteFile>(_Group, "waffle_enumerate_suite_files", "List files of a suite",
                "Lists the JSON files that define the tests of a suite, with path, size and hash.",
                new List<McpParameter> { McpParameter.Id("suiteId", "Suite, from waffle_enumerate_suites.") }.Concat(McpLists.Common(new string[] { "created", "name" }, "the path")).ToList(),
                new string[] { "suiteId" }, new string[] { "id", "path", "hash", "sizeBytes" }, "waffle_get_suite_file returns the text of a file.", false,
                (call, filter) => call.Services.Catalog.ListSuiteFilesAsync(call.Caller, call.Id("suiteId"), filter, call.Token), true, RoleEnum.Viewer);
            yield return new McpTool(_Group, "waffle_create_suite", "Create a suite", RoleEnum.TenantAdministrator,
                "Makes a suite of own tests. Without files it is empty, and waffle_create_test adds tests to it. With files it holds the suite files you send. A run uses it when suiteIds names it.",
                new List<McpParameter>
                {
                    McpParameter.Text("name", "Name of the suite.", 128, true),
                    McpParameter.Text("description", "What its tests are about.", 1024),
                    McpParameter.Map("files", "Suite files: paths that end in .json with the text of each.", FileSet.MaxFiles, TestLimits.MaxText),
                    McpParameter.Id("tenantId", "Tenant for the new record. Only a system administrator of a server with several tenants needs it.", false)
                },
                CreateSuiteAsync)
            {
                Changes = true, Errors = new List<string> { ErrorCodes.Conflict, ErrorCodes.UploadInvalid, ErrorCodes.TenantNotFound }
            };
            yield return new McpTool(_Group, "waffle_update_suite", "Change a suite", RoleEnum.TenantAdministrator,
                "Changes the name, description or files of an own suite. files replaces every file of the suite, so send all of them. To change one test, use waffle_update_test instead.",
                new List<McpParameter>
                {
                    McpParameter.Id("suiteId", "Own suite, from waffle_enumerate_suites."),
                    McpParameter.Text("name", "Name of the suite.", 128),
                    McpParameter.Text("description", "What its tests are about. An empty text clears it.", 1024),
                    McpParameter.Map("files", "Every file of the suite: paths that end in .json with the text of each.", FileSet.MaxFiles, TestLimits.MaxText)
                },
                UpdateSuiteAsync)
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict, ErrorCodes.UploadInvalid, ErrorCodes.BuiltIn }
            };
            yield return new McpTool(_Group, "waffle_validate_suite", "Validate a suite", RoleEnum.Viewer,
                "Checks a stored suite, or files that are not stored, and plays the correct answer of every test through its checks. Stores nothing and calls no model.",
                new List<McpParameter>
                {
                    McpParameter.Id("suiteId", "Stored suite. Give this or files.", false),
                    McpParameter.Map("files", "Suite files to check: paths that end in .json with the text of each.", FileSet.MaxFiles, TestLimits.MaxText)
                },
                ValidateSuiteAsync)
            {
                Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.UploadInvalid }
            };
            yield return new McpTool(_Group, "waffle_validate_pack", "Validate a task pack", RoleEnum.Viewer,
                "Checks a stored task pack, or the files of one that is not stored. Starts no command and stores nothing.",
                new List<McpParameter>
                {
                    McpParameter.Id("packId", "Stored pack. Give this or files.", false),
                    McpParameter.Map("files", "Every file of the pack, with waffle-pack.json.", FileSet.MaxFiles, TestLimits.MaxText)
                },
                ValidatePackAsync)
            {
                Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.UploadInvalid }
            };
            yield return McpLists.Create<PackFileFilter, PackFile>(_Group, "waffle_enumerate_pack_files", "List files of a pack",
                "Lists the files of a task pack, its starting files included, with path, size and hash.",
                new List<McpParameter> { McpParameter.Id("packId", "Pack, from waffle_enumerate_packs.") }.Concat(McpLists.Common(new string[] { "created", "name" }, "the path")).ToList(),
                new string[] { "packId" }, new string[] { "id", "path", "hash", "sizeBytes" }, "waffle_get_pack_file returns the text of a file.", false,
                (call, filter) => call.Services.Catalog.ListPackFilesAsync(call.Caller, call.Id("packId"), filter, call.Token), true, RoleEnum.Viewer);
            yield return new McpTool(_Group, "waffle_create_profile", "Create a run profile", RoleEnum.TenantAdministrator,
                "Stores a run profile: settings and limits that runs can share. waffle_get_profile of a built-in profile shows the form of the document, and waffle_resolve_profile lists every setting.",
                new List<McpParameter>
                {
                    McpParameter.Text("name", "Name of the profile.", 128, true),
                    McpParameter.Text("description", "What it is for.", 1024),
                    McpParameter.Json("document", "Profile document, such as {\"schemaVersion\": \"1.0\", \"name\": \"nightly\", \"defaults\": {\"trials\": 3}}.", true),
                    McpParameter.Id("tenantId", "Tenant for the new record. Only a system administrator of a server with several tenants needs it.", false)
                },
                async call => McpShape.Object(await call.Services.Profiles.CreateAsync(await call.InTenantAsync().ConfigureAwait(false), call.To<ProfileRequest>("tenantId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.Conflict, ErrorCodes.ProfileInvalid, ErrorCodes.TenantNotFound }
            };
            yield return new McpTool(_Group, "waffle_update_profile", "Change a run profile", RoleEnum.TenantAdministrator,
                "Changes an own run profile. document replaces the whole document, so send all of it. Runs from before keep the settings they used.",
                new List<McpParameter>
                {
                    McpParameter.Id("profileId", "Own profile, from waffle_enumerate_profiles."),
                    McpParameter.Text("name", "Name of the profile.", 128),
                    McpParameter.Text("description", "What it is for. An empty text clears it.", 1024),
                    McpParameter.Json("document", "The whole profile document.")
                },
                async call => McpShape.Object(await call.Services.Profiles.UpdateAsync(call.Caller, call.Id("profileId"), call.To<ProfileRequest>("profileId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict, ErrorCodes.ProfileInvalid, ErrorCodes.BuiltIn }
            };
            yield return new McpTool(_Group, "waffle_validate_profile", "Validate a run profile", RoleEnum.Viewer,
                "Checks a profile document without storing it, and names each setting that is wrong.",
                new List<McpParameter>
                {
                    McpParameter.Json("document", "Profile document.", true)
                },
                call => Task.FromResult(McpShape.Object(ProfileService.Validate(call.To<ProfileRequest>()))));
            yield return new McpTool(_Group, "waffle_preview_template", "Preview cases of a template", RoleEnum.Viewer,
                "Makes sample cases of a template as a run would: prompts, tools and checks. Calls no model.",
                new List<McpParameter>
                {
                    McpParameter.Text("templateId", "Template, from waffle_enumerate_templates.", 256, true),
                    McpParameter.Whole("seed", "Seed of the cases.", Int32.MinValue, Int32.MaxValue),
                    McpParameter.Whole("variants", "Number of variants.", 1, 20),
                    McpParameter.Texts("suiteIds", "Stored suites to load beside the built-in ones.", 32, 64),
                    McpParameter.Choice("factoryTests", "For a test that ships with Waffle: with the changes of your tenant, or the original.", Enum.GetValues<FactoryTestsEnum>().Select(v => ServerJson.EnumText(v)).ToList())
                },
                async call => McpShape.Object(await call.Services.Catalog.PreviewAsync(call.Caller, call.Id("templateId"), call.To<TemplatePreviewRequest>("templateId"), call.Token).ConfigureAwait(false)))
            {
                Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return McpLists.Create<EnumerationQuery, GraderInfo>(_Group, "waffle_enumerate_graders", "List graders",
                "Lists the graders that tests can use, and whether code or a judge decides.",
                new List<McpParameter>(),
                Array.Empty<string>(), null, null, false,
                (call, filter) => Task.FromResult(call.Services.Catalog.ListGraders(filter)), false, RoleEnum.Viewer);
            yield return McpLists.Create<TelemetryFieldFilter, TelemetryField>(_Group, "waffle_enumerate_telemetry_fields", "List recorded fields",
                "Lists every field that runs record, with its unit, meaning and sensitivity.",
                new List<McpParameter> { McpParameter.Text("recordKind", "Only fields of this kind of record, such as modelRequest.", 128) },
                Array.Empty<string>(), null, null, false,
                (call, filter) => Task.FromResult(call.Services.Catalog.ListTelemetryFields(filter)), false, RoleEnum.Viewer);
            yield return new McpTool(_Group, "waffle_get_test_changes_summary", "Count changed tests", RoleEnum.Viewer,
                "Counts the tests that ship with Waffle and that your tenant changed or turned off. Keep changesHash for waffle_restore_all_tests.",
                Array.Empty<McpParameter>(),
                async call => McpShape.Object(await call.Services.TestBulk.SummaryAsync(call.Caller, call.Token).ConfigureAwait(false)));
            yield return new McpTool(_Group, "waffle_restore_all_tests", "Restore every shipped test", RoleEnum.TenantAdministrator,
                "Takes back every change of your tenant to the tests that ship with Waffle. The changes cannot be brought back. Own suites stay. To restore some tests, use waffle_act_on_tests.",
                new List<McpParameter>
                {
                    McpParameter.Text("changesHash", "changesHash from waffle_get_test_changes_summary. The call fails when a test changed since.", 256, true),
                    McpParameter.Confirm("the word restore")
                },
                RestoreAsync)
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.Conflict }
            };
        }

        /// <summary>
        /// Files of an upload from the argument <c>files</c>.
        /// </summary>
        /// <param name="call">Call.</param>
        /// <returns>Files, or null when none were sent.</returns>
        internal static List<UploadFile>? Files(McpCall call)
        {
            Require.NotNull(call, nameof(call));
            return call.Arguments["files"] is JsonObject files ? files.Select(f => new UploadFile { Path = f.Key, Content = f.Value!.GetValue<string>() }).ToList() : null;
        }

        private static async Task<JsonObject> CreateSuiteAsync(McpCall call)
        {
            SuiteRequest request = call.To<SuiteRequest>("tenantId", "files");
            request.Files = Files(call) ?? new List<UploadFile>();
            return McpShape.Object(await call.Services.Catalog.CreateSuiteAsync(await call.InTenantAsync().ConfigureAwait(false), request, call.Token).ConfigureAwait(false));
        }

        private static async Task<JsonObject> UpdateSuiteAsync(McpCall call)
        {
            SuiteRequest request = call.To<SuiteRequest>("suiteId", "files");
            request.Files = Files(call);
            return McpShape.Object(await call.Services.Catalog.UpdateSuiteAsync(call.Caller, call.Id("suiteId"), request, call.Token).ConfigureAwait(false));
        }

        private static async Task<JsonObject> ValidateSuiteAsync(McpCall call)
        {
            string? id = call.Text("suiteId");
            List<UploadFile>? files = Files(call);
            if ((id == null) == (files == null)) throw ServerException.Invalid("suiteId", files == null ? "required" : "invalid", "Give either `suiteId` or `files`.");
            ValidationResponse ret = id != null ? await call.Services.Catalog.ValidateSuiteAsync(call.Caller, id, call.Token).ConfigureAwait(false) : await call.Services.Catalog.ValidateSuiteAsync(new SuiteRequest { Files = files }, call.Token).ConfigureAwait(false);
            return McpShape.Object(ret);
        }

        private static async Task<JsonObject> ValidatePackAsync(McpCall call)
        {
            string? id = call.Text("packId");
            List<UploadFile>? files = Files(call);
            if ((id == null) == (files == null)) throw ServerException.Invalid("packId", files == null ? "required" : "invalid", "Give either `packId` or `files`.");
            ValidationResponse ret = id != null ? await call.Services.Catalog.ValidatePackAsync(call.Caller, id, call.Token).ConfigureAwait(false) : call.Services.Catalog.ValidatePack(new PackRequest { Files = files });
            return McpShape.Object(ret);
        }

        private static async Task<JsonObject> RestoreAsync(McpCall call)
        {
            TestChangesSummary summary = await call.Services.TestBulk.SummaryAsync(call.Caller, call.Token).ConfigureAwait(false);
            call.Confirm("restore", "take back the changes of " + summary.ChangedTests.ToString(System.Globalization.CultureInfo.InvariantCulture) + " tests for good");
            return McpShape.Object(await call.Services.TestBulk.RestoreAllAsync(call.Caller, call.Id("changesHash"), call.Token).ConfigureAwait(false));
        }
    }
}
