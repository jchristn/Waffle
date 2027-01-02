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
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Tools for users, access keys, secrets, tenants, settings, the audit log and the request history.
    /// </summary>
    internal static class AdministrationTools
    {
        private const string _Group = "Administration";
        private static readonly string[] _Methods = new string[] { "GET", "POST", "PUT", "PATCH", "DELETE" };
        private static readonly string[] _SettingFields = new string[] { "name", "title", "description", "type", "value", "defaultValue", "unit", "minimum", "maximum", "allowedValues", "secret", "isSet", "applies", "overridden", "environmentVariable", "pendingRestart" };

        /// <summary>
        /// Every tool of the group.
        /// </summary>
        /// <returns>Tools.</returns>
        public static IEnumerable<McpTool> All()
        {
            yield return McpLists.Create<UserFilter, User>(_Group, "waffle_enumerate_users", "List users",
                "Lists the users of the tenant with role and last sign-in.",
                new List<McpParameter> { McpParameter.Choice("role", "Only this role.", Enum.GetValues<RoleEnum>().Select(v => ServerJson.EnumText(v)).ToList()), McpParameter.Flag("active", "Only users that can sign in, or only ones that cannot.") }.Concat(McpLists.Common(new string[] { "created", "name" }, "the email or name")).ToList(),
                Array.Empty<string>(), new string[] { "id", "tenantId", "email", "firstName", "lastName", "role", "active", "protected", "lastLoginUtc", "createdUtc" }, null, false,
                (call, filter) => call.Services.Identity.ListUsersAsync(call.Caller, filter, call.Token), false, RoleEnum.TenantAdministrator);
            yield return new McpTool(_Group, "waffle_create_user", "Create a user", RoleEnum.TenantAdministrator,
                "Adds a user who can sign in to the dashboard. The password is never returned or recorded.",
                new List<McpParameter>
                {
                    McpParameter.Text("email", "Email address for the sign-in.", 256, true),
                    McpParameter.Text("password", "Password with at least 8 characters. Ask the user for it, and do not repeat it.", 1024, true),
                    McpParameter.Text("firstName", "First name.", 128),
                    McpParameter.Text("lastName", "Last name.", 128),
                    McpParameter.Choice("role", "Role. It cannot be above your own.", Enum.GetValues<RoleEnum>().Select(v => ServerJson.EnumText(v)).ToList()),
                    McpParameter.Flag("active", "Whether the user can sign in."),
                    McpParameter.Id("tenantId", "Tenant for the new record. Only a system administrator of a server with several tenants needs it.", false)
                },
                async call => McpShape.Object(await call.Services.Identity.CreateUserAsync(await call.InTenantAsync().ConfigureAwait(false), call.To<UserRequest>("tenantId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.Conflict, ErrorCodes.RoleTooHigh, ErrorCodes.TenantNotFound }
            };
            yield return new McpTool(_Group, "waffle_update_user", "Change a user", RoleEnum.TenantAdministrator,
                "Changes a user, also the password. A new password or role ends sign-ins from before. Fields you leave out keep their value. An empty text clears an optional one.",
                new List<McpParameter>
                {
                    McpParameter.Id("userId", "User, from waffle_enumerate_users."),
                    McpParameter.Text("email", "Email address for the sign-in.", 256),
                    McpParameter.Text("password", "Password with at least 8 characters. Ask the user for it, and do not repeat it.", 1024),
                    McpParameter.Text("firstName", "First name.", 128),
                    McpParameter.Text("lastName", "Last name.", 128),
                    McpParameter.Choice("role", "Role. It cannot be above your own.", Enum.GetValues<RoleEnum>().Select(v => ServerJson.EnumText(v)).ToList()),
                    McpParameter.Flag("active", "Whether the user can sign in.")
                },
                async call => McpShape.Object(await call.Services.Identity.UpdateUserAsync(call.Caller, call.Id("userId"), call.To<UserRequest>("userId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict, ErrorCodes.RoleTooHigh, ErrorCodes.Protected }
            };
            yield return McpLists.Create<CredentialFilter, Credential>(_Group, "waffle_enumerate_credentials", "List access keys",
                "Lists access keys of programs with role, expiry and last use. It never returns a secret key.",
                new List<McpParameter> { McpParameter.Id("userId", "Only access keys of this user.", false), McpParameter.Choice("role", "Only this role.", Enum.GetValues<RoleEnum>().Select(v => ServerJson.EnumText(v)).ToList()), McpParameter.Flag("active", "Only access keys that work, or only ones that were turned off.") }.Concat(McpLists.Common(new string[] { "created", "name" }, "the name or access key")).ToList(),
                Array.Empty<string>(), new string[] { "id", "tenantId", "userId", "name", "accessKey", "role", "active", "expiresUtc", "lastUsedUtc", "createdUtc" }, null, false,
                (call, filter) => call.Services.Identity.ListCredentialsAsync(call.Caller, filter, call.Token), false, RoleEnum.TenantAdministrator);
            yield return new McpTool(_Group, "waffle_create_credential", "Create an access key", RoleEnum.TenantAdministrator,
                "Makes an access key for a program. secretKey is returned only here: give it to the user at once, because nobody can read it again.",
                new List<McpParameter>
                {
                    McpParameter.Text("name", "What the access key is for.", 128, true),
                    McpParameter.Choice("role", "Role of programs that use it. It cannot be above that of the user.", Enum.GetValues<RoleEnum>().Select(v => ServerJson.EnumText(v)).ToList()),
                    McpParameter.Flag("active", "Whether it works."),
                    McpParameter.Time("expiresUtc", "When it stops working. Default: never."),
                    McpParameter.Id("userId", "User it belongs to. Default: you.", false)
                },
                async call => McpShape.Object(await call.Services.Identity.CreateCredentialAsync(call.Caller, call.To<CredentialRequest>(), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.Conflict, ErrorCodes.RoleTooHigh, ErrorCodes.TenantNotFound }
            };
            yield return new McpTool(_Group, "waffle_update_credential", "Change an access key", RoleEnum.TenantAdministrator,
                "Renames an access key, turns it on or off, or changes its role or expiry. The secret key stays the same.",
                new List<McpParameter>
                {
                    McpParameter.Id("credentialId", "Access key, from waffle_enumerate_credentials."),
                    McpParameter.Text("name", "What the access key is for.", 128),
                    McpParameter.Choice("role", "Role of programs that use it. It cannot be above that of the user.", Enum.GetValues<RoleEnum>().Select(v => ServerJson.EnumText(v)).ToList()),
                    McpParameter.Flag("active", "Whether it works."),
                    McpParameter.Time("expiresUtc", "When it stops working. Default: never.")
                },
                async call => McpShape.Object(await call.Services.Identity.UpdateCredentialAsync(call.Caller, call.Id("credentialId"), call.To<CredentialRequest>("credentialId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict, ErrorCodes.RoleTooHigh }
            };
            yield return McpLists.Create<SecretFilter, Secret>(_Group, "waffle_enumerate_secrets", "List secrets",
                "Lists stored secrets, such as keys of model endpoints, by name and last four characters. No tool returns the value of a secret.",
                McpLists.Common(new string[] { "created", "name" }, "the name or description"),
                Array.Empty<string>(), new string[] { "id", "tenantId", "name", "description", "last4", "keyState", "updatedUtc", "createdUtc" }, null, false,
                (call, filter) => call.Services.Subjects.ListSecretsAsync(call.Caller, filter, call.Token), false, RoleEnum.TenantAdministrator);
            yield return new McpTool(_Group, "waffle_create_secret", "Store a secret", RoleEnum.TenantAdministrator,
                "Stores a key that subjects can use, encrypted. Its value is never returned or recorded afterwards. Ask the user for the value, and do not repeat it.",
                new List<McpParameter>
                {
                    McpParameter.Text("name", "Name of the secret.", 128, true),
                    McpParameter.Text("description", "What it opens.", 1024),
                    McpParameter.Text("value", "The key itself.", 65536, true),
                    McpParameter.Id("tenantId", "Tenant for the new record. Only a system administrator of a server with several tenants needs it.", false)
                },
                async call => McpShape.Object(await call.Services.Subjects.CreateSecretAsync(await call.InTenantAsync().ConfigureAwait(false), call.To<SecretRequest>("tenantId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.Conflict, ErrorCodes.TenantNotFound }
            };
            yield return new McpTool(_Group, "waffle_update_secret", "Change a secret", RoleEnum.TenantAdministrator,
                "Renames a secret or replaces its value. Subjects that use it get the new value at once. Fields you leave out keep their value. An empty text clears an optional one.",
                new List<McpParameter>
                {
                    McpParameter.Id("secretId", "Secret, from waffle_enumerate_secrets."),
                    McpParameter.Text("name", "Name of the secret.", 128),
                    McpParameter.Text("description", "What it opens.", 1024),
                    McpParameter.Text("value", "The new key. Leave it out to keep the one that is stored.", 65536)
                },
                async call => McpShape.Object(await call.Services.Subjects.UpdateSecretAsync(call.Caller, call.Id("secretId"), call.To<SecretRequest>("secretId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict }
            };
            yield return McpLists.Create<TenantFilter, Tenant>(_Group, "waffle_enumerate_tenants", "List tenants",
                "Lists the tenants of the server. Each has users, subjects and runs of its own.",
                new List<McpParameter> { McpParameter.Flag("active", "Only tenants whose users can sign in, or only ones whose users cannot.") }.Concat(McpLists.Common(new string[] { "created", "name" }, "the name")).ToList(),
                Array.Empty<string>(), null, null, false,
                (call, filter) => call.Services.Identity.ListTenantsAsync(call.Caller, filter, call.Token), false, RoleEnum.SystemAdministrator);
            yield return new McpTool(_Group, "waffle_create_tenant", "Create a tenant", RoleEnum.SystemAdministrator,
                "Adds a tenant. Then add its first user with waffle_create_user and tenantId.",
                new List<McpParameter>
                {
                    McpParameter.Text("name", "Name of the tenant.", 128, true),
                    McpParameter.Flag("active", "Whether its users can sign in."),
                    McpParameter.Flag("allowViewerContent", "Whether viewers may read captured prompts and answers.")
                },
                async call => McpShape.Object(await call.Services.Identity.CreateTenantAsync(call.Caller, call.To<TenantRequest>(), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.Conflict }
            };
            yield return new McpTool(_Group, "waffle_update_tenant", "Change a tenant", RoleEnum.SystemAdministrator,
                "Renames a tenant, turns it on or off, or changes whether its viewers may read captured content. Fields you leave out keep their value.",
                new List<McpParameter>
                {
                    McpParameter.Id("tenantId", "Tenant, from waffle_enumerate_tenants."),
                    McpParameter.Text("name", "Name of the tenant.", 128),
                    McpParameter.Flag("active", "Whether its users can sign in."),
                    McpParameter.Flag("allowViewerContent", "Whether viewers may read captured prompts and answers.")
                },
                async call => McpShape.Object(await call.Services.Identity.UpdateTenantAsync(call.Caller, call.Id("tenantId"), call.To<TenantRequest>("tenantId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.Conflict }
            };
            yield return new McpTool(_Group, "waffle_enumerate_settings", "List server settings", RoleEnum.SystemAdministrator,
                "Lists the settings of the server with value, default, unit, limits and whether a change needs a restart. Secret settings show only whether they are set.",
                new List<McpParameter>
                {
                    McpParameter.Choice("group", "Only settings of this group.", SettingsCatalog.All.Select(s => s.Group).Distinct(StringComparer.Ordinal).ToList()),
                    McpParameter.Flag("pendingRestart", "Only settings that wait for a restart, or only ones that do not."),
                    McpParameter.Text("search", "Text that must appear in the name, title or description, ignoring case.", 256)
                }.Concat(McpLists.Paging()).ToList(), SettingsAsync)
            {
                IsList = true, Errors = new List<string> { ErrorCodes.InvalidContinuationToken }
            };
            yield return new McpTool(_Group, "waffle_update_settings", "Change server settings", RoleEnum.SystemAdministrator,
                "Changes settings of the server. Every value is saved or none. Returns the changed settings. Those with applies restart take effect after waffle_restart_server.",
                new List<McpParameter>
                {
                    McpParameter.Json("values", "Setting names with their new values as text, such as {\"runs.maxActive\": \"2\"}. null returns a setting to its default. waffle_enumerate_settings lists the names.", true)
                },
                UpdateSettingsAsync)
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.SettingOverridden }
            };
            yield return new McpTool(_Group, "waffle_restart_server", "Restart the server", RoleEnum.SystemAdministrator,
                "Stops the server, so that Docker or another supervisor starts it again. Without one it stays off. Connections end, and active runs go on after the start. Send the word restart in confirm after the user agreed.",
                new List<McpParameter>
                {
                    McpParameter.Confirm("the word restart")
                },
                RestartAsync)
            {
                Changes = true, Destructive = true
            };
            yield return McpLists.Create<AuditEventFilter, AuditEvent>(_Group, "waffle_enumerate_audit_events", "List audit events",
                "Lists who did what: sign-ins, refused access, changes of records and settings, and reads of captured content, newest first.",
                new List<McpParameter> { McpParameter.Text("eventType", "Only this event, such as loginFailed, accessDenied or settingsChanged.", 128), McpParameter.Choice("outcome", "Only this outcome.", new string[] { "success", "failure", "denied" }), McpParameter.Id("userId", "Only actions of this user.", false), McpParameter.Text("resourceType", "Only actions on this kind of record, such as secret.", 64), McpParameter.Id("resourceId", "Only actions on this record.", false) }.Concat(McpLists.Common(new string[] { "created" }, "the user, record, reason or event")).ToList(),
                Array.Empty<string>(), new string[] { "id", "createdUtc", "eventType", "outcome", "principal", "method", "path", "resourceType", "resourceId", "resourceName", "reason", "statusCode", "sourceIp" }, "waffle_get_record with kind auditEvent returns every field.", false,
                (call, filter) => call.Services.Audit.ListAsync(call.Caller, filter, call.Token), false, RoleEnum.TenantAdministrator);
            yield return McpLists.Create<RequestHistoryEntryFilter, RequestHistoryEntry>(_Group, "waffle_enumerate_api_requests", "List requests to this server",
                "Lists recorded requests to the REST and MCP interfaces of this server, newest first. Requests to models are in waffle_enumerate_requests.",
                new List<McpParameter> { McpParameter.Id("userId", "Only requests of this user.", false), McpParameter.Choice("method", "Only this method.", _Methods), McpParameter.Whole("statusCode", "Only this status code.", 100, 599), McpParameter.Whole("minStatusCode", "Only this status code or higher, such as 400 for errors.", 100, 599), McpParameter.Whole("maxStatusCode", "Only this status code or lower.", 100, 599), McpParameter.Text("requestId", "Only the request with this X-Request-Id.", 128), McpParameter.Text("traceId", "Only requests of this trace.", 64) }.Concat(McpLists.Common(new string[] { "created", "duration" }, "the path")).ToList(),
                Array.Empty<string>(), new string[] { "id", "createdUtc", "method", "path", "statusCode", "durationMs", "principal", "sourceIp", "requestId", "requestBodyBytes", "responseBodyBytes" }, "waffle_get_record with kind apiRequest returns headers and bodies, without keys.", false,
                (call, filter) => call.Services.History.ListAsync(call.Caller, filter, call.Token), false, RoleEnum.TenantAdministrator);
            yield return new McpTool(_Group, "waffle_get_api_request_summary", "Count requests to this server", RoleEnum.TenantAdministrator,
                "Counts requests to this server over time, with failures and average duration. More than 1,000 buckets is an error.",
                new List<McpParameter>
                {
                    McpParameter.Time("fromUtc", "Start. Default: 24 hours before the end."),
                    McpParameter.Time("toUtc", "End. Default: now."),
                    McpParameter.Whole("bucketMinutes", "Minutes in one bucket.", 1, 1440),
                    McpParameter.Id("userId", "Only requests of this user.", false),
                    McpParameter.Choice("method", "Only this method.", _Methods),
                    McpParameter.Whole("statusCode", "Only this status code.", 100, 599),
                    McpParameter.Text("search", "Text that must appear in the path, ignoring case.", 256)
                },
                async call => McpShape.Object(await call.Services.History.SummarizeAsync(call.Caller, call.To<RequestHistorySummaryQuery>(), call.Token).ConfigureAwait(false)));
            yield return new McpTool(_Group, "waffle_delete_api_requests", "Delete recorded requests", RoleEnum.TenantAdministrator,
                "Deletes every recorded request to this server that matches the filters. At least one filter is required. Send the word delete in confirm after the user agreed. The audit log stays.",
                new List<McpParameter>
                {
                    McpParameter.Id("userId", "Only requests of this user.", false),
                    McpParameter.Choice("method", "Only this method.", _Methods),
                    McpParameter.Whole("statusCode", "Only this status code.", 100, 599),
                    McpParameter.Whole("minStatusCode", "Only this status code or higher, such as 400 for errors.", 100, 599),
                    McpParameter.Whole("maxStatusCode", "Only this status code or lower.", 100, 599),
                    McpParameter.Text("requestId", "Only the request with this X-Request-Id.", 128),
                    McpParameter.Text("traceId", "Only requests of this trace.", 64),
                    McpParameter.Time("createdAfterUtc", "Only requests at or after this time."),
                    McpParameter.Time("createdBeforeUtc", "Only requests before this time."),
                    McpParameter.Confirm("the word delete")
                },
                DeleteRequestsAsync)
            {
                Changes = true, Destructive = true
            };
        }

        private static Task<JsonObject> SettingsAsync(McpCall call)
        {
            SettingsResponse all = call.Services.Settings.Describe();
            string? group = call.Text("group");
            string search = call.Text("search") ?? "";
            bool? pending = call.Arguments["pendingRestart"]?.GetValue<bool>();
            List<SettingInfo> settings = all.Settings.Where(s => (group == null || s.Group == group) && (pending == null || s.PendingRestart == pending) && (s.Name + "\n" + s.Title + "\n" + s.Description).Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
            JsonObject ret = McpShape.Page(McpShape.PageOf(settings, call), _SettingFields, null);
            ret["restartRequired"] = all.RestartRequired;
            return Task.FromResult(ret);
        }

        private static async Task<JsonObject> UpdateSettingsAsync(McpCall call)
        {
            SettingsUpdateRequest request = call.To<SettingsUpdateRequest>();
            SettingsResponse all = await call.Services.UpdateSettingsAsync(call.Caller, request, call.Token).ConfigureAwait(false);
            return new JsonObject
            {
                ["restartRequired"] = all.RestartRequired,
                ["settings"] = McpShape.Small(all.Settings.Where(s => request.Values!.ContainsKey(s.Name)), _SettingFields)
            };
        }

        private static async Task<JsonObject> RestartAsync(McpCall call)
        {
            call.Confirm("restart", "stop the server, which ends every connection");
            return McpShape.Object(await call.Services.RestartAsync(call.Server, call.Caller, call.Token).ConfigureAwait(false));
        }

        private static async Task<JsonObject> DeleteRequestsAsync(McpCall call)
        {
            RequestHistoryEntryFilter filter = call.To<RequestHistoryEntryFilter>("confirm");
            long count = (await call.Services.History.ListAsync(call.Caller, filter, call.Token).ConfigureAwait(false)).TotalRecords;
            call.Confirm("delete", "delete " + count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " recorded requests");
            return McpShape.Object(await call.Services.History.DeleteManyAsync(call.Caller, call.To<RequestHistoryEntryFilter>("confirm"), call.Token).ConfigureAwait(false));
        }
    }
}
