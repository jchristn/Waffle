namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// System, sign-in, identity, audit and request history routes over HTTP.
    /// </summary>
    public static class IdentityApiTests
    {
        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerIdentityApi", "Sign-in and identity routes", kind);
            suite.Add("Health", "Health, readiness, metrics and OpenAPI need no sign-in", HealthAsync);
            suite.Add("Headers", "Request ids, traces and CORS headers are right", HeadersAsync);
            suite.Add("Errors", "Unknown routes, bad JSON, bad parameters and large bodies use the error shape", ErrorsAsync);
            suite.Add("FirstBoot", "The first start creates the administrator, asks for no password change and says nothing about one", FirstBootAsync);
            suite.Add("Login", "Wrong passwords and unknown addresses look the same, and every credential form works", LoginAsync);
            suite.Add("Lockout", "Too many wrong passwords lock the account for a while", LockoutAsync);
            suite.Add("PasswordChange", "A changed password ends other sessions and survives a restart", PasswordChangeAsync);
            suite.Add("SameAddress", "An address in two tenants needs the tenant only after the password is right", SameAddressAsync);
            suite.Add("Tenants", "Tenants can be created, changed, disabled and deleted by system administrators", TenantsAsync);
            suite.Add("Users", "Users can be managed within the tenant and up to the own role", UsersAsync);
            suite.Add("LastAdministrator", "The protected administrator cannot be removed", LastAdministratorAsync);
            suite.Add("Credentials", "Credentials work until they expire, are disabled or their owner loses the role", CredentialsAsync);
            suite.Add("Audit", "Security events are recorded without secrets", AuditAsync);
            suite.Add("AuditNames", "An audit event has the name of its record, also after the record is gone, and never a secret value", AuditNamesAsync);
            suite.Add("History", "Requests are recorded without secrets and can be searched, summarized and deleted", HistoryAsync);
            suite.Add("Settings", "Settings are listed with limits, changed at once and never show secrets", SettingsAsync);
            return suite.Build();
        }

        private static async Task HealthAsync(ServerHost host, CancellationToken ct)
        {
            CoreAssert.Equal("healthy", (await host.Anonymous.GetAsync("/health", ct).ConfigureAwait(false)).Expect(200).As<HealthResponse>().Status, "health");
            HealthResponse ready = (await host.Anonymous.GetAsync("/ready", ct).ConfigureAwait(false)).Expect(200).As<HealthResponse>();
            CoreAssert.True(ready.Status == "ready" && ready.Checks["database"] == "ok", "ready");
            await host.Viewer.GetAsync("/api/v1/server/info", ct).ConfigureAwait(false);
            string metrics = (await host.Anonymous.GetAsync("/metrics", ct).ConfigureAwait(false)).Expect(200).Text;
            CoreAssert.True(metrics.Contains("waffle_http_requests", StringComparison.Ordinal) && metrics.Contains("route=\"/api/v1/server/info\"", StringComparison.Ordinal), "metrics by route: " + metrics.Substring(0, Math.Min(400, metrics.Length)));
            JsonElement openApi = (await host.Anonymous.GetAsync("/openapi.json", ct).ConfigureAwait(false)).Expect(200).Json;
            CoreAssert.True(openApi.GetProperty("paths").GetProperty("/api/v1/users/{id}").TryGetProperty("put", out _), "a route in OpenAPI");
            ServerInfo info = (await host.Viewer.GetAsync("/api/v1/server/info", ct).ConfigureAwait(false)).Expect(200).As<ServerInfo>();
            CoreAssert.True(info.Product == "Waffle" && info.DevelopmentKeys && info.SchemaVersion == 6 && info.Version.StartsWith("0.", StringComparison.Ordinal) && info.InstanceId.Length > 0, "server info");
        }

        private static async Task HeadersAsync(ServerHost host, CancellationToken ct)
        {
            ApiClient client = new ApiClient(host.Server.BaseUrl);
            CoreAssert.Equal(32, (await client.GetAsync("/health", ct).ConfigureAwait(false)).Headers["x-request-id"].Length, "made request id");
            client.Headers["x-request-id"] = "my-id.1";
            client.Headers["traceparent"] = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01";
            client.Headers["origin"] = "http://127.0.0.1:8841";
            ApiReply reply = await client.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false);
            ErrorResponse error = reply.Fails(401, "notAuthenticated");
            CoreAssert.Equal("my-id.1", error.RequestId, "given request id");
            CoreAssert.Equal("0af7651916cd43dd8448eb211c80319c", error.TraceId, "given trace");
            CoreAssert.Equal("http://127.0.0.1:8841", reply.Headers["access-control-allow-origin"], "allowed origin");
            CoreAssert.Equal("no-store", reply.Headers["cache-control"], "no caching");
            CoreAssert.True(!reply.Headers.ContainsKey("access-control-allow-credentials"), "cookies are not used");
            client.Headers["x-request-id"] = "bad id<script>";
            client.Headers["origin"] = "http://evil.example";
            reply = await client.GetAsync("/health", ct).ConfigureAwait(false);
            CoreAssert.Equal(32, reply.Headers["x-request-id"].Length, "an unsafe request id is replaced");
            CoreAssert.True(!reply.Headers.ContainsKey("access-control-allow-origin"), "another origin gets no header");
            client.Headers["origin"] = "http://localhost:8841";
            client.Headers["access-control-request-method"] = "PUT";
            reply = (await client.SendAsync("OPTIONS", "/api/v1/runs", null, ct).ConfigureAwait(false)).Expect(204);
            CoreAssert.True(reply.Headers["access-control-allow-methods"].Contains("PATCH", StringComparison.Ordinal) && reply.Headers["access-control-allow-headers"].Contains("authorization", StringComparison.Ordinal) && reply.Headers["access-control-allow-origin"] == "http://localhost:8841", "preflight");
        }

        private static async Task ErrorsAsync(ServerHost host, CancellationToken ct)
        {
            (await host.System.GetAsync("/api/v1/nothing", ct).ConfigureAwait(false)).Fails(404, "routeNotFound");
            (await host.System.SendAsync("PATCH", "/api/v1/users", new { }, ct).ConfigureAwait(false)).Fails(404, "routeNotFound");
            foreach (string path in new string[] { "/api/v1/runners/", "/api/v1/runs/", "/api/v1/runs//trials", "/api/v1/runs/%20", "/api/v1/runs/%20/trials", "/api/v1/users/", "/api/v1/runs/r/trials/" }) (await host.System.GetAsync(path, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "id");
            (await host.System.DeleteAsync("/api/v1/users/", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "id");
            (await host.System.PostAsync("/api/v1/runs//cancel", null, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "id");
            foreach (string bad in new string[] { "{", "[]", "null", "5", "{\"email\":}", "{} x" }) (await host.Admin.PostAsync("/api/v1/users", bad, ct).ConfigureAwait(false)).Fails(400, "invalidJson");
            foreach (KeyValuePair<string, string> bad in new Dictionary<string, string> { { "email", "{\"email\":5}" }, { "role", "{\"role\":\"king\"}" }, { "active", "{\"active\":\"yes\"}" }, { "emial", "{\"emial\":\"a@b\"}" }, { "Role", "{\"Role\":1}" } })
                (await host.Admin.PostAsync("/api/v1/users", bad.Value, ct).ConfigureAwait(false)).Fails(400, "validationFailed", bad.Key);
            ErrorResponse several = (await host.Admin.PostAsync("/api/v1/users", "{\"email\":5,\"role\":\"king\",\"frstName\":\"x\"}", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "email");
            CoreAssert.Equal("email role frstName", String.Join(" ", several.Fields.Select(f => f.Field)), "every bad field is named");
            CoreAssert.True(several.Fields[1].Message.Contains("viewer", StringComparison.Ordinal) && several.Fields[2].Code == "unknown" && several.Fields[2].Message.Contains("`firstName`", StringComparison.Ordinal), "what is possible: " + several.Message);
            (await host.Admin.PostAsync("/api/v1/users/enumerate", new { emial = "x" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "emial");
            (await host.Admin.PostAsync("/api/v1/exports", new { format = "pdf" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "format");
            // A client may send back all of what it read.
            JsonObject whole = JsonNode.Parse((await host.Admin.GetAsync("/api/v1/users/" + host.Viewer.UserId, ct).ConfigureAwait(false)).Expect(200).Text)!.AsObject();
            whole["firstName"] = "whole record";
            CoreAssert.Equal("whole record", (await host.Admin.PutAsync("/api/v1/users/" + host.Viewer.UserId, whole.ToJsonString(), ct).ConfigureAwait(false)).Expect(200).As<User>().FirstName, "read, change, send");
            whole["frstName"] = "x";
            (await host.Admin.PutAsync("/api/v1/users/" + host.Viewer.UserId, whole.ToJsonString(), ct).ConfigureAwait(false)).Fails(400, "validationFailed", "frstName");
            (await host.Admin.GetAsync("/api/v1/users?emial=x", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "emial");
            ErrorResponse many = (await host.Admin.GetAsync("/api/v1/users?maxResults=x&active=maybe&createdAfterUtc=yesterday&ordering=up", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "maxResults");
            CoreAssert.Equal(4, many.Fields.Count, "every bad parameter is named");
            (await host.Admin.GetAsync("/api/v1/users?skip=1&skip=2", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "skip");
            (await host.Admin.PostAsync("/api/v1/users/enumerate?search=x", new { }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "search");
            (await host.Admin.GetAsync("/api/v1/users?ordering=scoreAscending", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "ordering");
            (await host.Admin.GetAsync("/api/v1/users?continuationToken=x", ct).ConfigureAwait(false)).Fails(400, "invalidContinuationToken");
            (await host.Admin.PostAsync("/api/v1/users", new { email = new string('x', 300) + "@b" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "email");
            (await host.Admin.PostAsync("/api/v1/users", "{\"email\":\"" + new string('x', 5000000) + "\"}", ct).ConfigureAwait(false)).Fails(413, "tooLarge");
            EnumerationResult<User> clamped = (await host.Admin.GetAsync("/api/v1/users?maxResults=99999999999&skip=-5&search=", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<User>>();
            CoreAssert.True(clamped.MaxResults == 1000 && clamped.Skip == 0 && clamped.Objects.Count == 2, "clamped paging");
        }

        private static async Task FirstBootAsync(ServerHost host, CancellationToken ct)
        {
            ApiReply login = (await host.Anonymous.PostAsync("/api/v1/auth/login", new { email = "ADMIN@waffle ", password = "password" }, ct).ConfigureAwait(false)).Expect(200);
            ApiReply me = (await host.System.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false)).Expect(200);
            foreach (string text in new string[] { login.Text, me.Text })
            {
                foreach (string word in new string[] { "mustChange", "changePassword", "passwordHash", "passwordExpired", "defaultPassword", "tokenHash" }) CoreAssert.True(!text.Contains(word, StringComparison.OrdinalIgnoreCase), "a response has the field " + word + ": " + text);
            }
            IdentityResponse identity = me.As<IdentityResponse>();
            CoreAssert.True(identity.User.Email == "admin@waffle" && identity.User.Protected && identity.Tenant.Name == "default" && identity.CanReadContent && identity.SessionId != null, "administrator");
            (await host.System.GetAsync("/api/v1/settings", ct).ConfigureAwait(false)).Expect(200);
        }

        private static async Task LoginAsync(ServerHost host, CancellationToken ct)
        {
            ErrorResponse wrong = (await host.Anonymous.PostAsync("/api/v1/auth/login", new { email = "viewer@a", password = "nope" }, ct).ConfigureAwait(false)).Fails(401, "invalidCredentials");
            ErrorResponse unknown = (await host.Anonymous.PostAsync("/api/v1/auth/login", new { email = "nobody@a", password = "nope" }, ct).ConfigureAwait(false)).Fails(401, "invalidCredentials");
            CoreAssert.Equal(wrong.Message, unknown.Message, "same message");
            (await host.Anonymous.PostAsync("/api/v1/auth/login", new { password = "x" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "email");
            (await host.Anonymous.PostAsync("/api/v1/auth/login", new { email = "x" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "password");
            ApiClient session = await ApiClient.LoginAsync(host.Server.BaseUrl, "viewer@a", ServerHost.Password, ct).ConfigureAwait(false);
            ApiClient header = new ApiClient(host.Server.BaseUrl);
            header.Headers["x-token"] = session.Token!;
            (await header.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false)).Expect(200);
            foreach (string bad in new string[] { "Bearer", "Bearer ", "Bearer x", "Bearer a:b", "Basic " + session.Token, "Bearer " + session.Token + "x" })
            {
                ApiClient client = new ApiClient(host.Server.BaseUrl);
                client.Headers["authorization"] = bad;
                ApiReply reply = await client.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false);
                reply.Fails(401, "notAuthenticated");
                CoreAssert.Equal("Bearer", reply.Headers["www-authenticate"], "challenge");
            }
            (await session.PostAsync("/api/v1/auth/logout", null, ct).ConfigureAwait(false)).Expect(204);
            (await session.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false)).Fails(401, "notAuthenticated");
            (await host.Anonymous.GetAsync("/api/v1/auth/me?token=" + host.Viewer.Token, ct).ConfigureAwait(false)).Fails(401, "notAuthenticated");
        }

        private static async Task<User> NewUserAsync(ServerHost host, string email, string role, CancellationToken ct)
        {
            return (await host.Admin.PostAsync("/api/v1/users", new { email, password = ServerHost.Password, role }, ct).ConfigureAwait(false)).Expect(201).As<User>();
        }

        private static async Task LockoutAsync(ServerHost host, CancellationToken ct)
        {
            await NewUserAsync(host, "locked@a", "viewer", ct).ConfigureAwait(false);
            for (int i = 0; i < 10; i++) (await host.Anonymous.PostAsync("/api/v1/auth/login", new { email = "locked@a", password = "nope" }, ct).ConfigureAwait(false)).Fails(401, "invalidCredentials");
            ApiReply reply = await host.Anonymous.PostAsync("/api/v1/auth/login", new { email = "locked@a", password = ServerHost.Password }, ct).ConfigureAwait(false);
            reply.Fails(429, "tooManyAttempts");
            CoreAssert.True(Int32.Parse(reply.Headers["retry-after"], System.Globalization.CultureInfo.InvariantCulture) > 800, "retry after about 15 minutes");
            await ApiClient.LoginAsync(host.Server.BaseUrl, "viewer@a", ServerHost.Password, ct).ConfigureAwait(false);
        }

        private static async Task PasswordChangeAsync(ServerHost host, CancellationToken ct)
        {
            ApiClient first = await ApiClient.LoginAsync(host.Server.BaseUrl, "admin@waffle", "password", ct).ConfigureAwait(false);
            ApiClient second = await ApiClient.LoginAsync(host.Server.BaseUrl, "admin@waffle", "password", ct).ConfigureAwait(false);
            (await first.PostAsync("/api/v1/auth/password", new { currentPassword = "nope", newPassword = "new password" }, ct).ConfigureAwait(false)).Fails(400, "invalidCredentials", "currentPassword");
            CoreAssert.True(await DefaultSignInAsync(host, ct).ConfigureAwait(false), "the first password still works");
            (await first.PostAsync("/api/v1/auth/password", new { currentPassword = "password", newPassword = "short" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "newPassword");
            (await first.PostAsync("/api/v1/auth/password", new { newPassword = "new password" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "currentPassword");
            (await first.PostAsync("/api/v1/auth/password", new { currentPassword = "password", newPassword = "new password" }, ct).ConfigureAwait(false)).Expect(204);
            CoreAssert.True(!await DefaultSignInAsync(host, ct).ConfigureAwait(false), "the first password was changed");
            (await first.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false)).Expect(200);
            (await second.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false)).Fails(401, "notAuthenticated");
            await host.RestartAsync(ct).ConfigureAwait(false);
            (await host.Anonymous.PostAsync("/api/v1/auth/login", new { email = "admin@waffle", password = "password" }, ct).ConfigureAwait(false)).Fails(401, "invalidCredentials");
            ApiClient again = await ApiClient.LoginAsync(host.Server.BaseUrl, "admin@waffle", "new password", ct).ConfigureAwait(false);
            (await again.PostAsync("/api/v1/auth/password", new { currentPassword = "new password", newPassword = "password" }, ct).ConfigureAwait(false)).Expect(204);
            CoreAssert.True(await DefaultSignInAsync(host, ct).ConfigureAwait(false), "the first password works again");
            await host.SignInSystemAsync(ct).ConfigureAwait(false);
        }

        private static async Task<bool> DefaultSignInAsync(ServerHost host, CancellationToken ct)
        {
            ApiReply reply = (await host.Anonymous.GetAsync("/api/v1/auth/options", ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.Equal(1, reply.Json.EnumerateObject().Count(), "nothing else is told to somebody who is not signed in: " + reply.Text);
            return reply.As<SignInOptions>().DefaultSignIn;
        }

        private static async Task SameAddressAsync(ServerHost host, CancellationToken ct)
        {
            foreach (string tenant in new string[] { host.Admin.TenantId, host.OtherAdmin.TenantId }) (await host.System.PostAsync("/api/v1/users?tenantId=" + tenant, new { email = "both@x", password = ServerHost.Password }, ct).ConfigureAwait(false)).Expect(201);
            (await host.Anonymous.PostAsync("/api/v1/auth/login", new { email = "both@x", password = "nope" }, ct).ConfigureAwait(false)).Fails(401, "invalidCredentials");
            ErrorResponse error = (await host.Anonymous.PostAsync("/api/v1/auth/login", new { email = "both@x", password = ServerHost.Password }, ct).ConfigureAwait(false)).Fails(409, "tenantRequired");
            CoreAssert.True(error.Parameters["tenantIds"].Contains(host.Admin.TenantId, StringComparison.Ordinal), "tenants to choose from");
            LoginResponse login = (await host.Anonymous.PostAsync("/api/v1/auth/login", new { email = "both@x", password = ServerHost.Password, tenantId = host.OtherAdmin.TenantId }, ct).ConfigureAwait(false)).Expect(200).As<LoginResponse>();
            CoreAssert.Equal(host.OtherAdmin.TenantId, login.Tenant.Id, "chosen tenant");
        }

        private static async Task TenantsAsync(ServerHost host, CancellationToken ct)
        {
            Tenant tenant = (await host.System.PostAsync("/api/v1/tenants", new { name = " acme " }, ct).ConfigureAwait(false)).Expect(201).As<Tenant>();
            CoreAssert.True(tenant.Name == "acme" && tenant.Active && !tenant.AllowViewerContent, "defaults");
            (await host.System.PostAsync("/api/v1/tenants", new { name = "acme" }, ct).ConfigureAwait(false)).Fails(409, "conflict", "name");
            (await host.System.PostAsync("/api/v1/tenants", new { name = " " }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "name");
            (await host.System.PutAsync("/api/v1/tenants/" + tenant.Id, new { allowViewerContent = true }, ct).ConfigureAwait(false)).Expect(200);
            tenant = (await host.System.GetAsync("/api/v1/tenants/" + tenant.Id, ct).ConfigureAwait(false)).Expect(200).As<Tenant>();
            CoreAssert.True(tenant.Name == "acme" && tenant.AllowViewerContent, "absent fields keep their value");
            (await host.System.PostAsync("/api/v1/users?tenantId=" + tenant.Id, new { email = "u@acme", password = ServerHost.Password, role = "tenantAdministrator" }, ct).ConfigureAwait(false)).Expect(201);
            ApiClient user = await ApiClient.LoginAsync(host.Server.BaseUrl, "u@acme", ServerHost.Password, ct).ConfigureAwait(false);
            (await host.System.PutAsync("/api/v1/tenants/" + tenant.Id, new { active = false }, ct).ConfigureAwait(false)).Expect(200);
            (await user.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false)).Fails(401, "notAuthenticated");
            (await host.Anonymous.PostAsync("/api/v1/auth/login", new { email = "u@acme", password = ServerHost.Password }, ct).ConfigureAwait(false)).Fails(401, "invalidCredentials");
            (await host.System.DeleteAsync("/api/v1/tenants/" + tenant.Id, ct).ConfigureAwait(false)).Expect(204);
            (await host.System.GetAsync("/api/v1/tenants/" + tenant.Id, ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.System.DeleteAsync("/api/v1/tenants/" + host.System.TenantId, ct).ConfigureAwait(false)).Fails(409, "protected");
            (await host.System.PutAsync("/api/v1/tenants/" + host.System.TenantId, new { active = false }, ct).ConfigureAwait(false)).Fails(409, "protected");
            (await host.System.GetAsync("/api/v1/users?tenantId=ten_nope", ct).ConfigureAwait(false)).Fails(404, "tenantNotFound");
            (await host.Admin.GetAsync("/api/v1/users?tenantId=" + host.OtherAdmin.TenantId, ct).ConfigureAwait(false)).Fails(404, "tenantNotFound");
            (await host.Admin.GetAsync("/api/v1/users?tenantId=" + host.Admin.TenantId, ct).ConfigureAwait(false)).Expect(200);
        }

        private static async Task UsersAsync(ServerHost host, CancellationToken ct)
        {
            User user = (await host.Admin.PostAsync("/api/v1/users", new { email = " New@Example.com", password = ServerHost.Password, firstName = "N", tenantId = host.OtherAdmin.TenantId }, ct).ConfigureAwait(false)).Expect(201).As<User>();
            CoreAssert.True(user.Email == "new@example.com" && user.TenantId == host.Admin.TenantId && user.Role == Waffle.Server.Core.Enums.RoleEnum.Viewer && !user.Protected, "a tenant in the body is ignored");
            ErrorResponse flags = (await host.Admin.PostAsync("/api/v1/users", new { email = "flag@a", password = ServerHost.Password, passwordHash = "x", @protected = true }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "passwordHash");
            CoreAssert.Equal("passwordHash protected", String.Join(" ", flags.Fields.Select(f => f.Field)), "a caller cannot set what only the server sets");
            CoreAssert.True(!(await host.Admin.PutAsync("/api/v1/users/" + user.Id, new { @protected = true, tenantId = host.OtherAdmin.TenantId }, ct).ConfigureAwait(false)).Expect(200).As<User>().Protected, "in a record that comes back it is left out");
            foreach (string bad in new string[] { "x", "a@", "@b", "a@b@c", "a b@c", "a@b,c@d" }) (await host.Admin.PostAsync("/api/v1/users", new { email = bad, password = ServerHost.Password }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "email");
            (await host.Admin.PostAsync("/api/v1/users", new { email = "p@a", password = "1234567" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "password");
            (await host.Admin.PostAsync("/api/v1/users", new { email = "new@example.com", password = ServerHost.Password }, ct).ConfigureAwait(false)).Fails(409, "conflict", "email");
            (await host.Admin.PostAsync("/api/v1/users", new { email = "s@a", password = ServerHost.Password, role = "systemAdministrator" }, ct).ConfigureAwait(false)).Fails(403, "roleTooHigh");
            (await host.Admin.PutAsync("/api/v1/users/" + user.Id, new { role = "systemAdministrator" }, ct).ConfigureAwait(false)).Fails(403, "roleTooHigh");

            ApiClient session = await ApiClient.LoginAsync(host.Server.BaseUrl, "new@example.com", ServerHost.Password, ct).ConfigureAwait(false);
            (await host.Admin.PutAsync("/api/v1/users/" + user.Id, new { firstName = "", lastName = "L" }, ct).ConfigureAwait(false)).Expect(200);
            (await session.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false)).Expect(200);
            user = (await host.Admin.GetAsync("/api/v1/users/" + user.Id, ct).ConfigureAwait(false)).Expect(200).As<User>();
            CoreAssert.True(user.FirstName == null && user.LastName == "L", "an empty string clears a field");
            (await host.Admin.PutAsync("/api/v1/users/" + user.Id, new { password = "another password" }, ct).ConfigureAwait(false)).Expect(200);
            (await session.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false)).Fails(401, "notAuthenticated");
            session = await ApiClient.LoginAsync(host.Server.BaseUrl, "new@example.com", "another password", ct).ConfigureAwait(false);
            (await host.Admin.PutAsync("/api/v1/users/" + user.Id, new { active = false }, ct).ConfigureAwait(false)).Expect(200);
            (await session.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false)).Fails(401, "notAuthenticated");
            CoreAssert.True((await host.Admin.GetAsync("/api/v1/users?active=false&search=NEW@", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<User>>().Objects.Single().Id == user.Id, "filter and search");
            (await host.Admin.DeleteAsync("/api/v1/users/" + user.Id, ct).ConfigureAwait(false)).Expect(204);
            (await host.Admin.DeleteAsync("/api/v1/users/" + user.Id, ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.Admin.DeleteAsync("/api/v1/users/" + host.Admin.UserId, ct).ConfigureAwait(false)).Fails(409, "protected");
        }

        private static async Task LastAdministratorAsync(ServerHost host, CancellationToken ct)
        {
            string path = "/api/v1/users/" + host.System.UserId;
            (await host.System.PutAsync(path, new { active = false }, ct).ConfigureAwait(false)).Fails(409, "protected");
            (await host.System.PutAsync(path, new { role = "viewer" }, ct).ConfigureAwait(false)).Fails(409, "protected");
            (await host.System.DeleteAsync(path, ct).ConfigureAwait(false)).Fails(409, "protected");
            (await host.Admin.GetAsync(path, ct).ConfigureAwait(false)).Fails(404, "notFound");
        }

        private static async Task CredentialsAsync(ServerHost host, CancellationToken ct)
        {
            User owner = await NewUserAsync(host, "robot@a", "tenantAdministrator", ct).ConfigureAwait(false);
            CredentialCreatedResponse created = (await host.Admin.PostAsync("/api/v1/credentials", new { userId = owner.Id, name = "ci", role = "tenantAdministrator" }, ct).ConfigureAwait(false)).Expect(201).As<CredentialCreatedResponse>();
            CoreAssert.True(created.SecretKey.EndsWith(created.Credential.SecretLast4, StringComparison.Ordinal), "last four");
            string path = "/api/v1/credentials/" + created.Credential.Id;
            foreach (string where in new string[] { path, "/api/v1/credentials" })
            {
                string text = (await host.Admin.GetAsync(where, ct).ConfigureAwait(false)).Expect(200).Text;
                CoreAssert.True(!text.Contains(created.SecretKey, StringComparison.Ordinal) && !text.Contains("secretHash", StringComparison.OrdinalIgnoreCase), "the secret is shown only once");
            }
            ApiClient pair = new ApiClient(host.Server.BaseUrl);
            pair.Headers["x-access-key"] = created.Credential.AccessKey;
            pair.Headers["x-secret-key"] = created.SecretKey;
            ApiClient bearer = new ApiClient(host.Server.BaseUrl, created.Credential.AccessKey + ":" + created.SecretKey);
            IdentityResponse me = (await pair.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false)).Expect(200).As<IdentityResponse>();
            CoreAssert.True(me.CredentialId == created.Credential.Id && me.SessionId == null && me.User.Id == owner.Id, "caller");
            (await bearer.GetAsync("/api/v1/users", ct).ConfigureAwait(false)).Expect(200);
            (await pair.PostAsync("/api/v1/auth/logout", null, ct).ConfigureAwait(false)).Fails(400, "validationFailed");
            (await pair.PostAsync("/api/v1/auth/password", new { currentPassword = ServerHost.Password, newPassword = "new password" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed");
            pair.Headers["x-secret-key"] = "secret_wrong";
            (await pair.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false)).Fails(401, "notAuthenticated");

            (await host.Admin.PutAsync("/api/v1/users/" + owner.Id, new { role = "viewer" }, ct).ConfigureAwait(false)).Expect(200);
            (await bearer.GetAsync("/api/v1/users", ct).ConfigureAwait(false)).Fails(403, "accessDenied");
            (await host.Admin.PutAsync(path, new { role = "tenantAdministrator" }, ct).ConfigureAwait(false)).Fails(403, "roleTooHigh");
            (await host.Admin.PostAsync("/api/v1/credentials", new { userId = owner.Id, name = "x", role = "tenantAdministrator" }, ct).ConfigureAwait(false)).Fails(403, "roleTooHigh");
            (await host.Admin.PutAsync(path, new { active = false }, ct).ConfigureAwait(false)).Expect(200);
            (await bearer.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false)).Fails(401, "notAuthenticated");
            (await host.Admin.PutAsync(path, new { active = true, expiresUtc = DateTime.UtcNow.AddSeconds(1) }, ct).ConfigureAwait(false)).Expect(200);
            (await bearer.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false)).Expect(200);
            await Task.Delay(1100, ct).ConfigureAwait(false);
            (await bearer.GetAsync("/api/v1/auth/me", ct).ConfigureAwait(false)).Fails(401, "notAuthenticated");
            (await host.Admin.PostAsync("/api/v1/credentials", new { name = "x", expiresUtc = "2020-01-01T00:00:00Z" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "expiresUtc");
            (await host.Admin.PostAsync("/api/v1/credentials", new { userId = host.OtherAdmin.UserId, name = "x" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "userId");
            (await host.Admin.PostAsync("/api/v1/credentials", new { }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "name");
            (await host.Admin.DeleteAsync(path, ct).ConfigureAwait(false)).Expect(204);
            (await host.Admin.GetAsync(path, ct).ConfigureAwait(false)).Fails(404, "notFound");
        }

        private static async Task AuditAsync(ServerHost host, CancellationToken ct)
        {
            await host.Anonymous.PostAsync("/api/v1/auth/login", new { email = "viewer@a", password = "a wrong secret" }, ct).ConfigureAwait(false);
            (await host.Viewer.GetAsync("/api/v1/users", ct).ConfigureAwait(false)).Fails(403, "accessDenied");
            ApiReply reply = (await host.Admin.GetAsync("/api/v1/audit-events?maxResults=1000", ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True(!reply.Text.Contains("a wrong secret", StringComparison.Ordinal), "no password in the log");
            List<AuditEvent> events = reply.As<EnumerationResult<AuditEvent>>().Objects;
            CoreAssert.True(events.All(e => e.TenantId == host.Admin.TenantId), "only the own tenant");
            CoreAssert.True(events.Any(e => e.EventType == "loginFailed" && e.Principal == "viewer@a" && e.Outcome == "failure" && e.SourceIp == "127.0.0.1"), "failed sign-in");
            AuditEvent denied = events.First(e => e.EventType == "accessDenied" && e.UserId == host.Viewer.UserId);
            CoreAssert.True(denied.Path == "/api/v1/users" && denied.Outcome == "denied" && denied.RequestId != null, "denied request");
            CoreAssert.Equal(1, events.Count(e => e.RequestId == denied.RequestId), "one event for one denied request");
            CoreAssert.Equal(denied.Id, (await host.Admin.GetAsync("/api/v1/audit-events/" + denied.Id, ct).ConfigureAwait(false)).Expect(200).As<AuditEvent>().Id, "read one");
            (await host.OtherAdmin.GetAsync("/api/v1/audit-events/" + denied.Id, ct).ConfigureAwait(false)).Fails(404, "notFound");
            CoreAssert.True((await host.Admin.PostAsync("/api/v1/audit-events/enumerate", new { eventType = "loginFailed" }, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<AuditEvent>>().Objects.All(e => e.EventType == "loginFailed"), "filter");
        }

        private static async Task AuditNamesAsync(ServerHost host, CancellationToken ct)
        {
            string name = "Atlas " + Guid.NewGuid().ToString("N");
            string subject = "";
            Dictionary<string, object> bodies = new Dictionary<string, object>
            {
                { "secret", new { name, value = "sk-atlas-never-shown" } },
                { "subject", new { name, access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m" } },
                { "profile", new { name, document = new { schemaVersion = "1.0", name = "w" } } },
                { "suite", new { name, files = new object[] { new { path = "a.json", content = SampleWorld.SuiteDocument } } } },
                { "pack", new { name, files = new object[] { new { path = "waffle-pack.json", content = SampleWorld.PackDocument }, new { path = "t1/task.md", content = "do" } } } },
                { "credential", new { name } },
                { "user", new { email = name.Replace(' ', '.').ToLowerInvariant() + "@a", password = ServerHost.Password } }
            };
            foreach (KeyValuePair<string, object> item in bodies)
            {
                JsonElement made = (await host.Admin.PostAsync("/api/v1/" + item.Key + "s", item.Value, ct).ConfigureAwait(false)).Expect(201).Json;
                string id = (item.Key == "credential" ? made.GetProperty("credential") : made).GetProperty("id").GetString()!;
                if (item.Key == "subject") subject = id;
                else (await host.Admin.DeleteAsync("/api/v1/" + item.Key + "s/" + id, ct).ConfigureAwait(false)).Expect(204);
                await NamedAsync(host, item.Key, id, item.Key == "user" ? name.Replace(' ', '.').ToLowerInvariant() + "@a" : name, item.Key == "subject" ? 1 : 2, ct).ConfigureAwait(false);
            }
            (await host.Admin.PutAsync("/api/v1/subjects/" + subject, new { name = name + " renamed" }, ct).ConfigureAwait(false)).Expect(200);
            List<AuditEvent> events = (await host.Admin.GetAsync("/api/v1/audit-events?resourceId=" + subject, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<AuditEvent>>().Objects;
            CoreAssert.True(events[0].ResourceName == name + " renamed" && events[1].ResourceName == name, "every event keeps the name of its time");
            ApiReply found = (await host.Admin.GetAsync("/api/v1/audit-events?maxResults=1000&search=" + Uri.EscapeDataString(name), ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True(found.Json.GetProperty("totalRecords").GetInt64() >= 12 && !found.Text.Contains("never-shown", StringComparison.Ordinal), "search by name: " + found.Text);
        }

        private static async Task NamedAsync(ServerHost host, string kind, string id, string name, int count, CancellationToken ct)
        {
            List<AuditEvent> events = (await host.Admin.GetAsync("/api/v1/audit-events?resourceType=" + kind + "&resourceId=" + id, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<AuditEvent>>().Objects;
            CoreAssert.True(events.Count == count && events.All(e => e.ResourceName == name), kind + " events with a name: " + String.Join(", ", events.Select(e => e.EventType + "=" + e.ResourceName)));
        }

        private static async Task HistoryAsync(ServerHost host, CancellationToken ct)
        {
            ApiClient client = await ApiClient.LoginAsync(host.Server.BaseUrl, "tenantadministrator@a", ServerHost.Password, ct).ConfigureAwait(false);
            client.Headers["x-request-id"] = "history-1";
            (await client.PostAsync("/api/v1/users", new { email = "h@a", password = "a secret password" }, ct).ConfigureAwait(false)).Expect(201);
            // The server records a request after it has sent the answer.
            List<RequestHistoryEntry> found = new List<RequestHistoryEntry>();
            for (int i = 0; i < 2400 && found.Count < 1; i++)
            {
                if (i > 0) await Task.Delay(25, ct).ConfigureAwait(false);
                await host.Server.Services.History.FlushAsync(ct).ConfigureAwait(false);
                found = (await host.Admin.GetAsync("/api/v1/request-history?requestId=history-1", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RequestHistoryEntry>>().Objects;
            }
            RequestHistoryEntry listed = found.Single();
            CoreAssert.True(listed.RequestBody == null && listed.RequestHeaders.Count == 0 && listed.StatusCode == 201 && listed.Path == "/api/v1/users" && listed.DurationMs > 0, "list without bodies");
            ApiReply full = (await host.Admin.GetAsync("/api/v1/request-history/" + listed.Id, ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True(!full.Text.Contains("a secret password", StringComparison.Ordinal) && !full.Text.Contains(client.Token!, StringComparison.Ordinal), "no secrets: " + full.Text);
            RequestHistoryEntry entry = full.As<RequestHistoryEntry>();
            CoreAssert.True(entry.RequestBody!.Contains("h@a", StringComparison.Ordinal) && entry.ResponseBody!.Contains("usr_", StringComparison.Ordinal) && entry.UserId == client.UserId, "bodies");
            RequestHistorySummary summary = (await host.Admin.GetAsync("/api/v1/request-history/summary?bucketMinutes=60", ct).ConfigureAwait(false)).Expect(200).As<RequestHistorySummary>();
            CoreAssert.True(summary.TotalCount > 0 && summary.Buckets.Count >= 24 && summary.TotalCount == summary.Buckets.Sum(b => b.SuccessCount + b.FailureCount), "summary");
            (await host.Admin.GetAsync("/api/v1/request-history/summary?bucketMinutes=0", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "bucketMinutes");
            (await host.Admin.GetAsync("/api/v1/request-history/summary?bucketMinutes=1", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "bucketMinutes");
            (await host.OtherAdmin.GetAsync("/api/v1/request-history/" + listed.Id, ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.OtherAdmin.DeleteAsync("/api/v1/request-history/" + listed.Id, ct).ConfigureAwait(false)).Fails(404, "notFound");
            CoreAssert.Equal(0L, (await host.OtherAdmin.DeleteAsync("/api/v1/request-history?requestId=history-1", ct).ConfigureAwait(false)).Expect(200).As<DeletedResponse>().DeletedCount, "nothing of another tenant is deleted");
            (await host.Admin.DeleteAsync("/api/v1/request-history", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "filter");
            CoreAssert.Equal(1L, (await host.Admin.DeleteAsync("/api/v1/request-history?requestId=history-1", ct).ConfigureAwait(false)).Expect(200).As<DeletedResponse>().DeletedCount, "deleted by filter");
            (await host.Admin.DeleteAsync("/api/v1/request-history/" + listed.Id, ct).ConfigureAwait(false)).Fails(404, "notFound");
        }

        private static async Task SettingsAsync(ServerHost host, CancellationToken ct)
        {
            SettingsResponse view = (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string?> { { "runs.maxActive", "3" }, { "metrics.enabled", "false" } } }, ct).ConfigureAwait(false)).Expect(200).As<SettingsResponse>();
            CoreAssert.Equal("3", view.Settings.First(s => s.Name == "runs.maxActive").Value, "changed");
            CoreAssert.Equal(3, host.Server.Services.Settings.Current.Runs.MaxActive, "applied at once");
            (await host.Anonymous.GetAsync("/metrics", ct).ConfigureAwait(false)).Fails(404, "routeNotFound");
            (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string?> { { "runs.maxActive", null }, { "metrics.enabled", null } } }, ct).ConfigureAwait(false)).Expect(200);
            (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string?> { { "runs.maxActive", "0" } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "runs.maxActive");
            (await host.System.PutAsync("/api/v1/settings", new { }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "values");
            (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string?> { { "rest.port", "5" } } }, ct).ConfigureAwait(false)).Fails(409, "settingOverridden");
            // Each of these would keep the server from starting again, so none is saved, and the good value beside it is not either.
            foreach (KeyValuePair<string, string> bad in new Dictionary<string, string> { { "rest.hostname", "0.0.0.0" }, { "logging.filename", host.Folder }, { "logging.syslogHost", "nothing.invalid" } })
            {
                ApiReply refused = await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string?> { { bad.Key, bad.Value }, { "retention.jobDays", "12" } } }, ct).ConfigureAwait(false);
                refused.Fails(400, "validationFailed", bad.Key);
                CoreAssert.True(refused.Json.GetProperty("message").GetString()!.Contains(bad.Value, StringComparison.Ordinal), "the value is named: " + refused.Text);
            }
            SettingsResponse kept = (await host.System.GetAsync("/api/v1/settings", ct).ConfigureAwait(false)).Expect(200).As<SettingsResponse>();
            CoreAssert.True(!kept.RestartRequired && kept.Settings.First(s => s.Name == "retention.jobDays").Value != "12", "nothing was saved");
            await host.RestartAsync(ct).ConfigureAwait(false);
            string key = "0123456789abcdef0123456789abcdef";
            ApiReply saved = (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string?> { { "security.previousMasterKey", key } } }, ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True(!saved.Text.Contains(key, StringComparison.Ordinal), "a key is never returned");
            CoreAssert.True(saved.As<SettingsResponse>().RestartRequired, "a key waits for a restart");
            // The entry is written right after the answer, so it can take a moment.
            string stored = "";
            for (int i = 0; i < 2400 && !stored.Contains("previousMasterKey", StringComparison.Ordinal); i++)
            {
                if (i > 0) await Task.Delay(25, ct).ConfigureAwait(false);
                await host.Server.Services.History.FlushAsync(ct).ConfigureAwait(false);
                string history = (await host.System.PostAsync("/api/v1/request-history/enumerate", new { method = "PUT", maxResults = 1 }, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RequestHistoryEntry>>().Objects.Single().Id;
                stored = (await host.System.GetAsync("/api/v1/request-history/" + history, ct).ConfigureAwait(false)).Expect(200).Text;
                CoreAssert.True(!stored.Contains(key, StringComparison.Ordinal), "a key is not in the history");
            }
            CoreAssert.True(stored.Contains("previousMasterKey", StringComparison.Ordinal), "the change is in the history");
            (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, string?> { { "security.previousMasterKey", null } } }, ct).ConfigureAwait(false)).Expect(200);
        }
    }
}
