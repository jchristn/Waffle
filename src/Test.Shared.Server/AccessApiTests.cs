namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Http;

    /// <summary>
    /// Rules that hold for every route: contract, sign-in, role, other tenants and paging.
    /// </summary>
    public static class AccessApiTests
    {
        private static readonly HashSet<string> _Shared = new HashSet<string> { "/api/v1/templates/{id}/preview", "/api/v1/templates/{id}/copy" };

        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            SharedSampleWorld world = new SharedSampleWorld(async (host, created, ct) =>
            {
                await RankedRuns.AddFiveAsync(host.Server.Services.Database, host.Admin.TenantId, new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc), ct).ConfigureAwait(false);
            });
            ApiSuite suite = new ApiSuite("ServerAccessApi", "Access to every route", kind);
            suite.Settings["WAFFLE_REQUEST_HISTORY_ENABLED"] = "true";
            suite.Add("World", "One of everything can be created", async (host, ct) => await world.GetAsync(host, ct).ConfigureAwait(false));
            suite.Add("Contract", "The contract, the route table and OpenAPI name the same routes, roles and answers", ContractAsync);
            suite.Add("Roles", "Every route refuses callers without sign-in or without the role", async (host, ct) => await RolesAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            suite.Add("Read", "Every record can be read by a viewer when its route allows it", async (host, ct) => await ReadAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            suite.Add("OtherTenant", "No route shows or changes anything of another tenant", async (host, ct) => await OtherTenantAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            suite.Add("TenantParameter", "Only system administrators can choose a tenant", async (host, ct) => await TenantParameterAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            suite.Add("Paging", "Every list gives the same records in one page, in many pages, with skip and through POST", async (host, ct) => await PagingAsync(host, await world.GetAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false));
            suite.Add("Missing", "Every route with an id answers notFound for an id that does not exist", (host, ct) => MissingAsync(host, ct));
            return suite.Build();
        }

        private static string Fill(string path, SampleWorld world)
        {
            if (!path.Contains("{id}", StringComparison.Ordinal)) return path;
            string kind = path.Split('/')[3];
            path = path.Replace("{testId}", "ambiguity.mine", StringComparison.Ordinal).Replace("{taskId}", "t1", StringComparison.Ordinal).Replace("{key}", "v0", StringComparison.Ordinal);
            return path.Replace("{id}", kind == "templates" ? "agency.efficient" : world.Ids.GetValueOrDefault(kind) ?? throw new InvalidOperationException("The sample world has no " + kind + "."), StringComparison.Ordinal).Replace("{fileId}", world.FileIds.GetValueOrDefault(kind) ?? "", StringComparison.Ordinal);
        }

        private static async Task ContractAsync(ServerHost host, CancellationToken ct)
        {
            string? folder = AppContext.BaseDirectory;
            while (folder != null && !File.Exists(Path.Combine(folder, "docs", "contracts", "rest-contracts.md"))) folder = Path.GetDirectoryName(folder);
            string text = await File.ReadAllTextAsync(Path.Combine(folder ?? throw new InvalidOperationException("The contract was not found."), "docs", "contracts", "rest-contracts.md"), ct).ConfigureAwait(false);
            SortedSet<string> documented = new SortedSet<string>(StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(text, @"^\| (GET|POST|PUT|PATCH|DELETE) \| `([^`]+)` \| (\w+) \| ([^|]*) \| (\d+)", RegexOptions.Multiline))
            {
                documented.Add(m.Groups[1].Value + " " + m.Groups[2].Value + " " + m.Groups[3].Value + " " + m.Groups[5].Value);
                // The conventions say that every list also has this form.
                if (m.Groups[1].Value == "GET" && Regex.IsMatch(text, @"^\| GET \| `" + Regex.Escape(m.Groups[2].Value) + @"` .*EnumerationResult<", RegexOptions.Multiline) && RouteTable.All.Any(r => r.Key == "POST " + m.Groups[2].Value + "/enumerate")) documented.Add("POST " + m.Groups[2].Value + "/enumerate " + m.Groups[3].Value + " 200");
            }
            SortedSet<string> table = new SortedSet<string>(RouteTable.All.Select(r => r.Key + " " + (r.Role == null ? "anonymous" : ServerJson.EnumText(r.Role.Value)) + " " + r.Status), StringComparer.Ordinal);
            CoreAssert.Equal(String.Join("\n", table.Except(documented)), String.Join("\n", documented.Except(table)), "routes in only one of table and contract");
            CoreAssert.True(table.Count > 190, "routes: " + table.Count);
            JsonElement paths = (await host.Anonymous.GetAsync("/openapi.json", ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("paths");
            foreach (ApiRoute route in RouteTable.All.Where(r => r.Path != "/openapi.json"))
            {
                CoreAssert.True(paths.TryGetProperty(route.Path, out JsonElement path) && path.TryGetProperty(route.Method.ToLowerInvariant(), out JsonElement operation) && operation.GetProperty("responses").TryGetProperty(route.Status.ToString(System.Globalization.CultureInfo.InvariantCulture), out _), "OpenAPI lacks " + route.Key);
                JsonElement described = paths.GetProperty(route.Path).GetProperty(route.Method.ToLowerInvariant());
                string summary = described.GetProperty("summary").GetString()!;
                string details = described.GetProperty("description").GetString()!;
                string role = route.Role == null ? "No sign-in needed." : "Needs the role " + ServerJson.EnumText(route.Role.Value) + ".";
                CoreAssert.True(summary.Length > 0 && !summary.Contains(". ", StringComparison.Ordinal), route.Key + " has one sentence as its summary: " + summary);
                CoreAssert.Equal(route.Description + " " + role, summary + " " + details, route.Key + " says everything once");
            }
        }

        private static async Task RolesAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            int refused = 0;
            foreach (ApiRoute route in RouteTable.All.Where(r => r.Role != null))
            {
                string path = Fill(route.Path, world);
                (await host.Anonymous.SendAsync(route.Method, path, route.Method == "GET" ? null : "{}", ct).ConfigureAwait(false)).Fails(401, "notAuthenticated");
                ApiClient? low = route.Role == RoleEnum.SystemAdministrator ? host.Admin : route.Role == RoleEnum.TenantAdministrator ? host.Viewer : null;
                if (low == null) continue;
                CoreAssert.Equal(ServerJson.EnumText(route.Role!.Value), (await low.SendAsync(route.Method, path, route.Method == "GET" ? null : "{}", ct).ConfigureAwait(false)).Fails(403, "accessDenied").Parameters["requiredRole"], route.Key + " required role");
                refused++;
            }
            CoreAssert.True(refused > 60, "routes that need a role above viewer: " + refused);
        }

        private static async Task ReadAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            foreach (ApiRoute route in RouteTable.All.Where(r => r.Method == "GET" && r.Role != null && r.Path != "/api/v1/subjects/{id}/models"))
            {
                ApiClient client = route.Role == RoleEnum.Viewer ? host.Viewer : route.Role == RoleEnum.TenantAdministrator ? host.Admin : host.System;
                ApiReply reply = await client.GetAsync(Fill(route.Path, world), ct).ConfigureAwait(false);
                if (route.Path == "/api/v1/payloads/{id}/content") reply.Fails(403, "contentForbidden");
                else if (route.Path == "/api/v1/runs/{id}/request") reply.Fails(409, "invalidState"); // The run of the sample world is an import. RunApiTests reads the request of runs that started here.
                else reply.Expect(200);
                foreach (string word in new string[] { "sk-world", "cipher", "tokenHash", "credentialHash", "passwordHash", "secretHash", "private words" }) CoreAssert.True(!reply.Text.Contains(word, StringComparison.OrdinalIgnoreCase), route.Key + " shows " + word);
            }
        }

        private static async Task OtherTenantAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            List<string> secret = world.Ids.Values.Concat(world.FileIds.Values).Append("world ").ToList();
            int hidden = 0;
            foreach (ApiRoute route in RouteTable.All.Where(r => r.Role != null && r.Role != RoleEnum.SystemAdministrator && !_Shared.Contains(r.Path)))
            {
                string path = Fill(route.Path, world);
                bool one = route.Path.Contains("{id}", StringComparison.Ordinal);
                if (!one && route.Method != "GET" && !route.Path.EndsWith("/enumerate", StringComparison.Ordinal)) continue;
                foreach (ApiClient client in route.Role == RoleEnum.Viewer ? new ApiClient[] { host.OtherAdmin, host.OtherViewer } : new ApiClient[] { host.OtherAdmin })
                {
                    ApiReply reply = await client.SendAsync(route.Method, path, route.Method == "GET" || route.Method == "DELETE" ? null : "{}", ct).ConfigureAwait(false);
                    if (one)
                    {
                        CoreAssert.Equal(404, reply.Status, route.Key + " with an id of another tenant: " + reply.Text);
                        hidden++;
                    }
                    else
                    {
                        // The history of the caller holds the addresses it asked for itself.
                        if (!route.Path.StartsWith("/api/v1/request-history", StringComparison.Ordinal)) foreach (string id in secret) CoreAssert.True(!reply.Expect(200).Text.Contains(id, StringComparison.Ordinal), route.Key + " shows another tenant's " + id);
                    }
                }
            }
            CoreAssert.True(hidden > 100, "checked routes: " + hidden);
            foreach (KeyValuePair<string, string> item in world.Ids.Where(i => i.Key != "exports")) (await host.System.GetAsync("/api/v1/" + item.Key + "/" + item.Value, ct).ConfigureAwait(false)).Expect(200);
            // References in a request must not reach into another tenant either.
            string mine = await SampleWorld.IdAsync(host.OtherAdmin, "subjects", new { name = "s", access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m" }, ct).ConfigureAwait(false);
            (await host.OtherAdmin.PostAsync("/api/v1/subjects", new { name = "x", access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m", secretId = world.Ids["secrets"] }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "secretId");
            (await host.OtherAdmin.PostAsync("/api/v1/judges", new { name = "x", subjectId = world.Ids["subjects"] }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "subjectId");
            (await host.OtherAdmin.PostAsync("/api/v1/baselines", new { name = "x", runId = world.Ids["runs"] }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "runId");
            (await host.OtherAdmin.PostAsync("/api/v1/comparisons", new { baselineRunId = world.Ids["runs"], candidateRunId = world.Ids["runs"] }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "baselineRunId");
            (await host.OtherAdmin.PostAsync("/api/v1/exports", new { runIds = new string[] { world.Ids["runs"] } }, ct).ConfigureAwait(false)).Fails(404, "notFound");
            foreach (string field in new string[] { "subjectId", "judgeId", "runnerId" })
            {
                Dictionary<string, object> body = new Dictionary<string, object> { { "subjectId", mine }, { "selection", new string[] { "ambiguity" } } };
                body[field] = world.Ids[field.Substring(0, field.Length - 2) + "s"];
                (await host.OtherAdmin.PostAsync("/api/v1/runs/plan", body, ct).ConfigureAwait(false)).Fails(400, "validationFailed", field);
            }
            foreach (string field in new string[] { "suiteIds", "packIds" })
            {
                Dictionary<string, object> body = new Dictionary<string, object> { { "subjectId", mine }, { field, new string[] { world.Ids[field.Substring(0, field.Length - 3) + "s"] } } };
                (await host.OtherAdmin.PostAsync("/api/v1/runs/plan", body, ct).ConfigureAwait(false)).Fails(404, "notFound");
            }
            (await host.OtherAdmin.PostAsync("/api/v1/profiles/resolve", new { profileId = world.Ids["profiles"] }, ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.OtherAdmin.PostAsync("/api/v1/templates/ambiguity.mine/preview", new { suiteIds = new string[] { world.Ids["suites"] } }, ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.OtherAdmin.PostAsync("/api/v1/templates/ambiguity.mine/copy", new { suiteIds = new string[] { world.Ids["suites"] } }, ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.OtherAdmin.GetAsync("/api/v1/templates?suiteId=" + world.Ids["suites"], ct).ConfigureAwait(false)).Fails(404, "notFound");
        }

        private static async Task TenantParameterAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            foreach (string kind in new string[] { "runs", "subjects", "users", "jobs", "telemetry/requests" })
            {
                ApiReply other = await host.OtherAdmin.GetAsync("/api/v1/" + kind + "?tenantId=" + world.Ids["tenants"], ct).ConfigureAwait(false);
                CoreAssert.True(other.Status == 403 || other.Status == 404 || other.Json.GetProperty("totalRecords").GetInt64() == 0, kind + " of another tenant through the parameter: " + other.Text);
                long mine = (await host.Admin.GetAsync("/api/v1/" + kind, ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("totalRecords").GetInt64();
                CoreAssert.Equal(mine, (await host.System.GetAsync("/api/v1/" + kind + "?tenantId=" + world.Ids["tenants"], ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("totalRecords").GetInt64(), kind + " of one tenant for a system administrator");
                CoreAssert.True(mine > 0 && (await host.System.GetAsync("/api/v1/" + kind, ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("totalRecords").GetInt64() >= mine, kind + " of every tenant");
            }
        }

        private static async Task PagingAsync(ServerHost host, SampleWorld world, CancellationToken ct)
        {
            await host.Server.Services.History.FlushAsync(ct).ConfigureAwait(false);
            string before = "&createdBeforeUtc=" + Uri.EscapeDataString(world.CreatedUtc.ToString("o", System.Globalization.CultureInfo.InvariantCulture));
            int lists = 0;
            foreach (ApiRoute route in RouteTable.All.Where(r => r.Method == "POST" && r.Path.EndsWith("/enumerate", StringComparison.Ordinal)))
            {
                string path = Fill(route.Path.Substring(0, route.Path.Length - "/enumerate".Length), world);
                ApiClient client = route.Role == RoleEnum.SystemAdministrator ? host.System : host.Admin;
                // These two grow with every request. The server writes the history of a request after its answer, so the records of the last requests can still be missing.
                string fixedEnd = path.EndsWith("request-history", StringComparison.Ordinal) || path.EndsWith("audit-events", StringComparison.Ordinal) ? before : "";
                JsonElement all = (await client.GetAsync(path + "?maxResults=1000" + fixedEnd, ct).ConfigureAwait(false)).Expect(200).Json;
                List<string> expected = all.GetProperty("objects").EnumerateArray().Select(o => o.GetRawText()).ToList();
                long total = all.GetProperty("totalRecords").GetInt64();
                // A list that is longer than the largest page is read in such pages first.
                bool single = total <= 1000;
                while (!all.GetProperty("endOfResults").GetBoolean())
                {
                    CoreAssert.True(!single && all.GetProperty("recordsRemaining").GetInt64() == total - expected.Count && expected.Count < total, path + " rest after " + expected.Count);
                    all = (await client.GetAsync(path + "?maxResults=1000" + fixedEnd + "&continuationToken=" + Uri.EscapeDataString(all.GetProperty("continuationToken").GetString()!), ct).ConfigureAwait(false)).Expect(200).Json;
                    expected.AddRange(all.GetProperty("objects").EnumerateArray().Select(o => o.GetRawText()));
                }
                CoreAssert.Equal((long)expected.Count, total, path + " total");
                CoreAssert.True(all.GetProperty("recordsRemaining").GetInt64() == 0, path + " end");
                CoreAssert.True(expected.Count > 0, path + " has no sample");
                lists++;

                int size = expected.Count > 12 ? expected.Count / 4 : 1;
                List<string> walked = new List<string>();
                string? token = null;
                do
                {
                    JsonElement page = (await client.GetAsync(path + "?maxResults=" + size + fixedEnd + (token == null ? "" : "&continuationToken=" + Uri.EscapeDataString(token)), ct).ConfigureAwait(false)).Expect(200).Json;
                    walked.AddRange(page.GetProperty("objects").EnumerateArray().Select(o => o.GetRawText()));
                    token = page.TryGetProperty("continuationToken", out JsonElement next) ? next.GetString() : null;
                    CoreAssert.Equal(token == null, page.GetProperty("endOfResults").GetBoolean(), path + " end of a page");
                    CoreAssert.Equal((long)(expected.Count - walked.Count), page.GetProperty("recordsRemaining").GetInt64(), path + " remaining");
                }
                while (token != null && walked.Count <= expected.Count);
                CoreAssert.Equal(String.Join("\n", expected), String.Join("\n", walked), path + " page by page");
                if (expected.Count > 1) CoreAssert.Equal(expected[1], (await client.GetAsync(path + "?skip=1&maxResults=1" + fixedEnd, ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("objects")[0].GetRawText(), path + " with skip");
                if (fixedEnd.Length < 1) CoreAssert.Equal(String.Join("\n", expected.Take(1000)), String.Join("\n", (await client.PostAsync(path + "/enumerate", new { maxResults = 1000 }, ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("objects").EnumerateArray().Select(o => o.GetRawText())), path + " through POST");
                (await client.GetAsync(path + "?nonsense=1", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "nonsense");
                (await client.GetAsync(path + "?continuationToken=nonsense", ct).ConfigureAwait(false)).Fails(400, "invalidContinuationToken");
            }
            CoreAssert.True(lists > 45, "lists: " + lists);
        }

        private static async Task MissingAsync(ServerHost host, CancellationToken ct)
        {
            foreach (ApiRoute route in RouteTable.All.Where(r => r.Path.Contains("{id}", StringComparison.Ordinal)))
            {
                string path = route.Path.Replace("{id}", "nothing%20here", StringComparison.Ordinal).Replace("{fileId}", "x", StringComparison.Ordinal);
                ApiReply reply = await host.System.SendAsync(route.Method, path, route.Method == "GET" || route.Method == "DELETE" ? null : "{}", ct).ConfigureAwait(false);
                CoreAssert.True(reply.Status == 404 && reply.Text.Contains("otFound", StringComparison.Ordinal), route.Key + " for an id that does not exist: " + reply.Status + " " + reply.Text);
            }
        }
    }
}
