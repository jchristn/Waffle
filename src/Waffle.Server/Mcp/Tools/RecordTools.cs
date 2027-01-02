namespace Waffle.Server.Mcp.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// Tools that read or delete one record of any kind. One tool deletes everything, so that a client can ask its user each time that tool is called.
    /// </summary>
    internal static class RecordTools
    {
        private const string _Group = "Records";

        /// <summary>Kinds with a tool of their own, which says more about them.</summary>
        private static readonly string[] _Own = new string[] { "subject", "pack", "profile", "run", "comparison" };

        /// <summary>
        /// Every kind.
        /// </summary>
        public static IReadOnlyList<McpRecordKind> Kinds { get; } = new List<McpRecordKind>
        {
            new McpRecordKind("subject", "subject", RoleEnum.Viewer, async (c, id) => McpShape.Object(await c.Services.Subjects.ReadSubjectAsync(c.Caller, id, c.Token).ConfigureAwait(false)), RoleEnum.TenantAdministrator, (c, id) => c.Services.Subjects.DeleteSubjectAsync(c.Caller, id, c.Token)),
            new McpRecordKind("judge", "judge", RoleEnum.Viewer, async (c, id) => McpShape.Object(await c.Services.Subjects.ReadJudgeAsync(c.Caller, id, c.Token).ConfigureAwait(false)), RoleEnum.TenantAdministrator, (c, id) => c.Services.Subjects.DeleteJudgeAsync(c.Caller, id, c.Token)),
            new McpRecordKind("runner", "runner", RoleEnum.Viewer, async (c, id) => McpShape.Object(await c.Services.Runners.ReadAsync(c.Caller, id, c.Token).ConfigureAwait(false)), RoleEnum.TenantAdministrator, (c, id) => c.Services.Runners.DeleteAsync(c.Caller, id, c.Token)) { Loss = "its events. Its runs stay" },
            new McpRecordKind("suite", "suite", RoleEnum.Viewer, async (c, id) => McpShape.Object(await c.Services.Catalog.ReadSuiteAsync(c.Caller, id, c.Token).ConfigureAwait(false)), RoleEnum.TenantAdministrator, (c, id) => c.Services.Catalog.DeleteSuiteAsync(c.Caller, id, c.Token)) { Loss = "every test in it. Results of runs that used it stay" },
            new McpRecordKind("pack", "task pack", RoleEnum.Viewer, async (c, id) => McpShape.Object(await c.Services.Catalog.ReadPackAsync(c.Caller, id, c.Token).ConfigureAwait(false)), RoleEnum.TenantAdministrator, (c, id) => c.Services.Catalog.DeletePackAsync(c.Caller, id, c.Token)) { Loss = "every task and file in it. Results of runs that used it stay" },
            new McpRecordKind("profile", "run profile", RoleEnum.Viewer, async (c, id) => McpShape.Object(await c.Services.Profiles.ReadAsync(c.Caller, id, c.Token).ConfigureAwait(false)), RoleEnum.TenantAdministrator, (c, id) => c.Services.Profiles.DeleteAsync(c.Caller, id, c.Token)),
            new McpRecordKind("run", "run", RoleEnum.Viewer, async (c, id) => McpShape.Object(await c.Services.Runs.ReadAsync(c.Caller, id, c.Token).ConfigureAwait(false)), RoleEnum.TenantAdministrator, (c, id) => c.Services.Runs.DeleteAsync(c.Caller, id, c.Token)) { Loss = "its results, captured content and comparisons" },
            new McpRecordKind("baseline", "baseline", RoleEnum.Viewer, async (c, id) => McpShape.Object(await c.Services.Analysis.ReadBaselineAsync(c.Caller, id, c.Token).ConfigureAwait(false)), RoleEnum.TenantAdministrator, (c, id) => c.Services.Analysis.DeleteBaselineAsync(c.Caller, id, c.Token)),
            new McpRecordKind("comparison", "comparison", RoleEnum.Viewer, async (c, id) => McpShape.Object(await c.Services.Analysis.ReadComparisonAsync(c.Caller, id, c.Token).ConfigureAwait(false)), RoleEnum.TenantAdministrator, (c, id) => c.Services.Analysis.DeleteComparisonAsync(c.Caller, id, c.Token)),
            new McpRecordKind("job", "job", RoleEnum.Viewer, async (c, id) => McpShape.Object(await c.Services.Jobs.ReadAsync(c.Caller, id, c.Token).ConfigureAwait(false))) { Title = "kind" },
            new McpRecordKind("secret", "secret", RoleEnum.TenantAdministrator, async (c, id) => McpShape.Object(await c.Services.Subjects.ReadSecretAsync(c.Caller, id, c.Token).ConfigureAwait(false)), RoleEnum.TenantAdministrator, (c, id) => c.Services.Subjects.DeleteSecretAsync(c.Caller, id, c.Token)) { Loss = "its value, which nobody can read back" },
            new McpRecordKind("user", "user", RoleEnum.TenantAdministrator, async (c, id) => McpShape.Object(await c.Services.Identity.ReadUserAsync(c.Caller, id, c.Token).ConfigureAwait(false)), RoleEnum.TenantAdministrator, (c, id) => c.Services.Identity.DeleteUserAsync(c.Caller, id, c.Token)) { Title = "email", Loss = "their sign-ins and access keys" },
            new McpRecordKind("credential", "access key", RoleEnum.TenantAdministrator, async (c, id) => McpShape.Object(await c.Services.Identity.ReadCredentialAsync(c.Caller, id, c.Token).ConfigureAwait(false)), RoleEnum.TenantAdministrator, (c, id) => c.Services.Identity.DeleteCredentialAsync(c.Caller, id, c.Token)) { Loss = "the access of every program that uses it" },
            new McpRecordKind("auditEvent", "audit event", RoleEnum.TenantAdministrator, async (c, id) => McpShape.Object(await c.Services.Audit.ReadAsync(c.Caller, id, c.Token).ConfigureAwait(false))) { Title = "eventType" },
            new McpRecordKind("apiRequest", "recorded API request", RoleEnum.TenantAdministrator, async (c, id) => McpShape.Object(await c.Services.History.ReadAsync(c.Caller, id, c.Token).ConfigureAwait(false)), RoleEnum.TenantAdministrator, (c, id) => c.Services.History.DeleteAsync(c.Caller, id, c.Token)) { Title = "path" },
            new McpRecordKind("tenant", "tenant", RoleEnum.SystemAdministrator, async (c, id) => McpShape.Object(await c.Services.Identity.ReadTenantAsync(c.Caller, id, c.Token).ConfigureAwait(false)), RoleEnum.SystemAdministrator, (c, id) => c.Services.Identity.DeleteTenantAsync(c.Caller, id, c.Token)) { Loss = "everything in it" }
        };

        /// <summary>
        /// Every tool of the group.
        /// </summary>
        /// <returns>Tools.</returns>
        public static IEnumerable<McpTool> All()
        {
            yield return new McpTool(_Group, "waffle_get_record", "Get a record", RoleEnum.Viewer,
                "Returns every field of one record. Subjects, packs, profiles, runs and comparisons have tools of their own. The kinds secret, user, credential, auditEvent and apiRequest need the role tenantAdministrator, and tenant needs systemAdministrator. Values of secrets, passwords and keys are never returned.",
                new List<McpParameter>
                {
                    McpParameter.Choice("kind", "Kind of the record.", Kinds.Select(k => k.Name).Except(_Own, StringComparer.Ordinal).ToList(), null, true),
                    McpParameter.Id("id", "Record, from the waffle_enumerate_ tool of its kind.")
                },
                call =>
                {
                    McpRecordKind kind = Find(call);
                    call.Caller.Demand(kind.ReadRole);
                    return kind.Read(call, call.Id("id"));
                })
            {
                HasContent = true, Errors = new List<string> { ErrorCodes.NotFound }
            };
            yield return new McpTool(_Group, "waffle_delete_record", "Delete a record", RoleEnum.TenantAdministrator,
                "Deletes one record for good. It cannot be brought back. Repeat its id in confirm after the user agreed. A call with another confirm deletes nothing and says what would be lost. Tests, cases and tasks of packs have tools of their own. The kind tenant needs the role systemAdministrator. Built-in and protected records cannot be deleted. A run must have ended, must not be pinned and must not be the run of a baseline. Revoke a runner before you delete it.",
                new List<McpParameter>
                {
                    McpParameter.Choice("kind", "Kind of the record.", Kinds.Where(k => k.Delete != null).Select(k => k.Name).ToList(), null, true),
                    McpParameter.Id("id", "Record, from the waffle_enumerate_ tool of its kind."),
                    McpParameter.Confirm("the id of the record once more")
                }, DeleteAsync)
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.BuiltIn, ErrorCodes.Protected, ErrorCodes.InUse, ErrorCodes.InvalidState, ErrorCodes.Pinned, ErrorCodes.Conflict }
            };
        }

        private static McpRecordKind Find(McpCall call)
        {
            string name = call.Id("kind");
            return Kinds.First(k => k.Name == name);
        }

        private static async Task<JsonObject> DeleteAsync(McpCall call)
        {
            McpRecordKind kind = Find(call);
            call.Caller.Demand(kind.DeleteRole);
            string id = call.Id("id");
            JsonObject record = await kind.Read(call, id).ConfigureAwait(false);
            string? title = record[kind.Title]?.GetValue<string>();
            call.Confirm(id, "delete the " + kind.Words + " " + title + (kind.Loss == null ? "" : " with " + kind.Loss));
            await kind.Delete!(call, id).ConfigureAwait(false);
            return new JsonObject { ["kind"] = kind.Name, ["id"] = id, ["name"] = title, ["deleted"] = true };
        }
    }
}
