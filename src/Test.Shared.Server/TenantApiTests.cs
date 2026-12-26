namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// The tenant of new records over HTTP: named by a system administrator, taken from another record, or the only one.
    /// </summary>
    public static class TenantApiTests
    {
        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerTenantApi", "The tenant of new records", kind);
            suite.Add("Named", "With several tenants, a system administrator has to name the tenant of a new record", NamedAsync);
            suite.Add("Derived", "Judges, plans and runs take the tenant of their subject", DerivedAsync);
            suite.Add("OnlyOne", "On a server with one tenant nothing has to be named", OnlyOneAsync);
            return suite.Build();
        }

        private static async Task<List<KeyValuePair<string, object>>> BodiesAsync()
        {
            string id = Guid.NewGuid().ToString("N");
            return new List<KeyValuePair<string, object>>
            {
                new KeyValuePair<string, object>("users", new { email = id + "@tenant.test", password = ServerHost.Password }),
                new KeyValuePair<string, object>("secrets", new { name = id, value = "sk-tenant" }),
                new KeyValuePair<string, object>("subjects", new { name = id, access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m" }),
                new KeyValuePair<string, object>("profiles", new { name = id, document = new { schemaVersion = "1.0", name = "w" } }),
                new KeyValuePair<string, object>("suites", new { name = id, files = new object[] { new { path = "a.json", content = SampleWorld.SuiteDocument } } }),
                new KeyValuePair<string, object>("packs", new { name = id, files = new object[] { new { path = "waffle-pack.json", content = SampleWorld.PackDocument }, new { path = "t1/task.md", content = "do" } } }),
                new KeyValuePair<string, object>("runner-enrollments", new { name = id }),
                new KeyValuePair<string, object>("imports", await TestReports.GoodAsync().ConfigureAwait(false))
            };
        }

        private static string TenantOf(ApiReply reply)
        {
            return (reply.Json.TryGetProperty("enrollment", out JsonElement enrollment) ? enrollment : reply.Json).GetProperty("tenantId").GetString()!;
        }

        private static async Task NamedAsync(ServerHost host, CancellationToken ct)
        {
            foreach (KeyValuePair<string, object> item in await BodiesAsync().ConfigureAwait(false))
            {
                string path = "/api/v1/" + item.Key;
                int status = item.Key == "imports" ? 202 : 201;
                ErrorResponse error = (await host.System.PostAsync(path, item.Value, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "tenantId");
                CoreAssert.True(error.Fields[0].Code == "required" && error.Message.Contains("?tenantId=", StringComparison.Ordinal), item.Key + " says what is missing: " + error.Message);
                CoreAssert.Equal(host.OtherAdmin.TenantId, TenantOf((await host.System.PostAsync(path + "?tenantId=" + host.OtherAdmin.TenantId, item.Value, ct).ConfigureAwait(false)).Expect(status)), item.Key + " goes to the named tenant");
                CoreAssert.Equal(host.Admin.TenantId, TenantOf((await host.Admin.PostAsync(path, item.Value, ct).ConfigureAwait(false)).Expect(status)), item.Key + " of a tenant administrator goes to the own tenant");
            }
        }

        private static async Task DerivedAsync(ServerHost host, CancellationToken ct)
        {
            string name = "derived " + Guid.NewGuid().ToString("N");
            string subject = await SampleWorld.IdAsync(host.OtherAdmin, "subjects", new { name, access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m" }, ct).ConfigureAwait(false);
            Judge judge = (await host.System.PostAsync("/api/v1/judges", new { name, subjectId = subject }, ct).ConfigureAwait(false)).Expect(201).As<Judge>();
            CoreAssert.Equal(host.OtherAdmin.TenantId, judge.TenantId, "judge");
            object request = new { subjectId = subject, judgeId = judge.Id, selection = new string[] { "ambiguity" }, idempotencyKey = name };
            (await host.System.PostAsync("/api/v1/runs/plan", request, ct).ConfigureAwait(false)).Expect(200);
            Run run = (await host.System.PostAsync("/api/v1/runs", request, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            CoreAssert.Equal(host.OtherAdmin.TenantId, run.TenantId, "run");
            CoreAssert.Equal(run.Id, (await host.System.PostAsync("/api/v1/runs", request, ct).ConfigureAwait(false)).Expect(200).As<Run>().Id, "the same request gives the same run");
            // The run may have ended by itself. It has to be over, because a tenant with an active run cannot be deleted by the next test.
            ApiReply cancelled = await host.System.PostAsync("/api/v1/runs/" + run.Id + "/cancel", null, ct).ConfigureAwait(false);
            if (cancelled.Status != 202) cancelled.Fails(409, "invalidState");
            for (int i = 0; ; i++)
            {
                run = (await host.System.GetAsync("/api/v1/runs/" + run.Id, ct).ConfigureAwait(false)).Expect(200).As<Run>();
                if (run.State != RunStateEnum.Queued && !RunStates.Active.Contains(run.State)) break;
                CoreAssert.True(i < 600, "The run did not end: " + run.State);
                await Task.Delay(50, ct).ConfigureAwait(false);
            }

            (await host.System.PostAsync("/api/v1/judges", new { name }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "subjectId");
            (await host.System.PostAsync("/api/v1/runs/plan", new { subjectId = "sub_nope" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "subjectId");
            (await host.System.PostAsync("/api/v1/runs/plan?tenantId=" + host.Admin.TenantId, request, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "subjectId");
            (await host.Admin.PostAsync("/api/v1/judges", new { name, subjectId = subject }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "subjectId");
        }

        private static async Task OnlyOneAsync(ServerHost host, CancellationToken ct)
        {
            foreach (string tenant in new string[] { host.Admin.TenantId, host.OtherAdmin.TenantId }) (await host.System.DeleteAsync("/api/v1/tenants/" + tenant, ct).ConfigureAwait(false)).Expect(204);
            foreach (KeyValuePair<string, object> item in await BodiesAsync().ConfigureAwait(false))
            {
                CoreAssert.Equal(host.System.TenantId, TenantOf((await host.System.PostAsync("/api/v1/" + item.Key, item.Value, ct).ConfigureAwait(false)).Expect(item.Key == "imports" ? 202 : 201)), item.Key);
            }
        }
    }
}
