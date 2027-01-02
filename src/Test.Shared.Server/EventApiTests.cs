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
    using Waffle.Server;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Events;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// The event socket.
    /// </summary>
    public static class EventApiTests
    {
        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerEventApi", "Event socket", kind) { Options = () => new ServerOptions { AuthenticationSeconds = 1, HeartbeatSeconds = 0.4, RecheckSeconds = 0.3 } };
            suite.Add("SignIn", "Clients sign in by message or header, in time and from an allowed page", SignInAsync);
            suite.Add("Deliver", "Changes arrive in order, only in the own tenant and only for the own role", DeliverAsync);
            suite.Add("Subscribe", "A subscription filters by run and type, and refuses too much", SubscribeAsync);
            suite.Add("Replay", "Missed events are replayed, and a gap asks the client to read again", ReplayAsync);
            suite.Add("Messages", "Ping, heartbeat and messages that make no sense", MessagesAsync);
            suite.Add("Revoked", "Signing out closes the socket", RevokedAsync);
            suite.Add("Many", "Many clients get every event, and leaving clients leave nothing behind", ManyAsync);
            suite.Add("Stopping", "A stopping server says so and closes the socket", StoppingAsync);
            return suite.Build();
        }

        private static Task<string> SecretlessAsync(ApiClient client, string name, CancellationToken ct)
        {
            return SampleWorld.IdAsync(client, "subjects", new { name, access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m" }, ct);
        }

        private static async Task SignInAsync(ServerHost host, CancellationToken ct)
        {
            using (EventClient client = await EventClient.ConnectAsync(host, new Dictionary<string, string> { { "Authorization", "Bearer " + host.Viewer.Token } }, ct).ConfigureAwait(false))
            {
                JsonElement welcome = await client.NextAsync("welcome", ct).ConfigureAwait(false);
                CoreAssert.True(welcome.GetProperty("tenantId").GetString() == host.Viewer.TenantId && welcome.GetProperty("role").GetString() == "viewer" && welcome.GetProperty("instanceId").GetString()!.Length > 0, "welcome by header: " + welcome);
            }
            using (EventClient client = await EventClient.SignInAsync(host, host.Admin, ct).ConfigureAwait(false)) CoreAssert.Equal("tenantAdministrator", client.Received[0].GetProperty("role").GetString()!, "welcome by message");
            foreach (object bad in new object[] { new { type = "authenticate", token = "wfs_wrong" }, new { type = "authenticate" }, new { type = "subscribe" }, "nonsense" })
            {
                using EventClient client = await EventClient.ConnectAsync(host, null, ct).ConfigureAwait(false);
                await client.SendAsync(bad, ct).ConfigureAwait(false);
                CoreAssert.Equal("notAuthenticated", (await client.NextAsync("error", ct).ConfigureAwait(false)).GetProperty("code").GetString()!, "error for " + bad);
                CoreAssert.Equal(4401, await client.ClosedAsync(ct).ConfigureAwait(false), "close code for " + bad);
            }
            using (EventClient client = await EventClient.ConnectAsync(host, null, ct).ConfigureAwait(false)) CoreAssert.Equal(4408, await client.ClosedAsync(ct).ConfigureAwait(false), "a silent client");
            using (EventClient client = await EventClient.ConnectAsync(host, new Dictionary<string, string> { { "Origin", "http://evil.example" }, { "Authorization", "Bearer " + host.Viewer.Token } }, ct).ConfigureAwait(false)) CoreAssert.Equal(4403, await client.ClosedAsync(ct).ConfigureAwait(false), "a page of another site");
            using (EventClient client = await EventClient.ConnectAsync(host, new Dictionary<string, string> { { "Origin", "http://localhost:8841" }, { "Authorization", "Bearer " + host.Viewer.Token } }, ct).ConfigureAwait(false)) await client.NextAsync("welcome", ct).ConfigureAwait(false);
        }

        private static async Task DeliverAsync(ServerHost host, CancellationToken ct)
        {
            using EventClient viewer = await EventClient.SignInAsync(host, host.Viewer, ct).ConfigureAwait(false);
            using EventClient other = await EventClient.SignInAsync(host, host.OtherAdmin, ct).ConfigureAwait(false);
            using EventClient system = await EventClient.SignInAsync(host, host.System, ct).ConfigureAwait(false);
            string first = await SecretlessAsync(host.Admin, "event 1", ct).ConfigureAwait(false);
            JsonElement created = await viewer.NextAsync("subject.updated", ct).ConfigureAwait(false);
            CoreAssert.True(created.GetProperty("data").GetProperty("id").GetString() == first && created.GetProperty("data").GetProperty("action").GetString() == "created" && created.GetProperty("tenantId").GetString() == host.Admin.TenantId, "event: " + created);
            (await host.Admin.DeleteAsync("/api/v1/subjects/" + first, ct).ConfigureAwait(false)).Expect(204);
            JsonElement deleted = await viewer.NextAsync("subject.updated", ct).ConfigureAwait(false);
            CoreAssert.True(deleted.GetProperty("data").GetProperty("action").GetString() == "deleted" && deleted.GetProperty("sequence").GetInt64() > created.GetProperty("sequence").GetInt64(), "order");
            (await host.System.PutAsync("/api/v1/settings", new { values = new Dictionary<string, object> { { "retention.auditDays", "99" } } }, ct).ConfigureAwait(false)).Expect(200);
            await system.NextAsync("settings.updated", ct).ConfigureAwait(false);
            AuditEvent changed = (await host.System.GetAsync("/api/v1/audit-events?eventType=settingsChanged&maxResults=1", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<AuditEvent>>().Objects.Single();
            CoreAssert.Equal("retention.auditDays", changed.ResourceName, "the audit log names the setting where it names every record");
            string mine = await SecretlessAsync(host.OtherAdmin, "event 2", ct).ConfigureAwait(false);
            CoreAssert.Equal(mine, (await other.NextAsync("subject.updated", ct).ConfigureAwait(false)).GetProperty("data").GetProperty("id").GetString()!, "the first subject the other tenant hears of is its own");
            CoreAssert.Equal(first, system.Received.First(m => m.GetProperty("type").GetString() == "subject.updated").GetProperty("data").GetProperty("id").GetString()!, "a system administrator hears every tenant");
            await viewer.NextAsync("heartbeat", ct).ConfigureAwait(false);
            CoreAssert.True(viewer.Received.Concat(other.Received).All(m => m.GetProperty("type").GetString() != "settings.updated"), "settings are for system administrators");
            CoreAssert.True(viewer.Received.All(m => !m.GetRawText().Contains(mine, StringComparison.Ordinal)), "nothing of the other tenant");
        }

        private static async Task SubscribeAsync(ServerHost host, CancellationToken ct)
        {
            EventHub hub = host.Server.Services.Events;
            using EventClient client = await EventClient.SignInAsync(host, host.Viewer, ct).ConfigureAwait(false);
            await client.SendAsync(new { type = "subscribe", runIds = new string[] { "run_1" }, types = new string[] { "run.event", "run.progress" } }, ct).ConfigureAwait(false);
            await client.NextAsync("subscribed", ct).ConfigureAwait(false);
            hub.Publish("run.event", host.Viewer.TenantId, "run_2", new { n = 1 });
            hub.Publish("run.created", host.Viewer.TenantId, "run_1", new { n = 2 });
            hub.Publish("run.event", host.Viewer.TenantId, null, new { n = 3 });
            hub.Publish("run.event", host.OtherViewer.TenantId, "run_1", new { n = 4 });
            hub.Publish("run.event", host.Viewer.TenantId, "run_1", new { n = 5 });
            CoreAssert.Equal(5, (await client.NextAsync("run.event", ct).ConfigureAwait(false)).GetProperty("data").GetProperty("n").GetInt32(), "only the matching event");
            CoreAssert.True(client.Received.All(m => m.GetProperty("type").GetString() != "run.created"), "no other type");
            await client.SendAsync(new { type = "subscribe", runIds = Enumerable.Range(0, 101).Select(i => "r" + i) }, ct).ConfigureAwait(false);
            CoreAssert.Equal("validationFailed", (await client.NextAsync("error", ct).ConfigureAwait(false)).GetProperty("code").GetString()!, "too many runs");
            foreach (KeyValuePair<string, string> wrong in new Dictionary<string, string>
            {
                { "{\"type\":\"subscribe\",\"runIDs\":[\"run_1\"],\"typos\":1}", "typos" },
                { "{\"type\":\"subscribe\",\"runIds\":7}", "runIds" },
                { "{\"type\":\"listen\"}", "type" }
            })
            {
                await client.SendAsync(wrong.Key, ct).ConfigureAwait(false);
                JsonElement refused = await client.NextAsync("error", ct).ConfigureAwait(false);
                CoreAssert.True(refused.GetProperty("code").GetString() == "validationFailed" && refused.GetProperty("message").GetString()!.Contains("`" + wrong.Value + "`", StringComparison.Ordinal), wrong.Key + ": " + refused);
            }
            foreach (string broken in new string[] { "{\"type\":", "nothing", "" })
            {
                await client.SendAsync(broken, ct).ConfigureAwait(false);
                CoreAssert.Equal("invalidJson", (await client.NextAsync("error", ct).ConfigureAwait(false)).GetProperty("code").GetString()!, "broken: " + broken);
            }
            await client.SendAsync(new { type = "subscribe" }, ct).ConfigureAwait(false);
            await client.NextAsync("subscribed", ct).ConfigureAwait(false);
            hub.Publish("run.created", host.Viewer.TenantId, "run_9", new { n = 6 });
            await client.NextAsync("run.created", ct).ConfigureAwait(false);
        }

        private static async Task ReplayAsync(ServerHost host, CancellationToken ct)
        {
            EventHub hub = host.Server.Services.Events;
            long before = hub.Sequence;
            for (int i = 1; i <= 3; i++) hub.Publish("run.event", host.Viewer.TenantId, "run_replay", new { n = i });
            using EventClient client = await EventClient.SignInAsync(host, host.Viewer, ct).ConfigureAwait(false);
            await client.SendAsync(new { type = "subscribe", types = new string[] { "run.event" }, afterSequence = before + 1, instanceId = hub.InstanceId }, ct).ConfigureAwait(false);
            CoreAssert.Equal(before + 1, (await client.NextAsync("subscribed", ct).ConfigureAwait(false)).GetProperty("sequence").GetInt64(), "start of the replay");
            foreach (int n in new int[] { 2, 3 }) CoreAssert.Equal(n, (await client.NextAsync("run.event", ct).ConfigureAwait(false)).GetProperty("data").GetProperty("n").GetInt32(), "replayed event");
            foreach (object late in new object[] { new { type = "subscribe", afterSequence = 1, instanceId = "another" }, new { type = "subscribe", afterSequence = hub.Sequence + 1000 } })
            {
                await client.SendAsync(late, ct).ConfigureAwait(false);
                await client.NextAsync("resync", ct).ConfigureAwait(false);
            }
        }

        private static async Task MessagesAsync(ServerHost host, CancellationToken ct)
        {
            using EventClient client = await EventClient.SignInAsync(host, host.Viewer, ct).ConfigureAwait(false);
            await client.SendAsync(new { type = "ping" }, ct).ConfigureAwait(false);
            await client.NextAsync("pong", ct).ConfigureAwait(false);
            foreach (object bad in new object[] { "{", "[]", "5", "null", new { type = "dance" }, new { type = "subscribe", runIds = 5 } })
            {
                await client.SendAsync(bad, ct).ConfigureAwait(false);
                await client.NextAsync("error", ct).ConfigureAwait(false);
            }
            CoreAssert.True((await client.NextAsync("heartbeat", ct).ConfigureAwait(false)).GetProperty("sequence").GetInt64() >= 0, "heartbeat");
        }

        private static async Task RevokedAsync(ServerHost host, CancellationToken ct)
        {
            ApiClient session = await ApiClient.LoginAsync(host.Server.BaseUrl, "viewer@a", ServerHost.Password, ct).ConfigureAwait(false);
            using EventClient client = await EventClient.SignInAsync(host, session, ct).ConfigureAwait(false);
            await client.NextAsync("heartbeat", ct).ConfigureAwait(false);
            (await session.PostAsync("/api/v1/auth/logout", null, ct).ConfigureAwait(false)).Expect(204);
            CoreAssert.Equal(4401, await client.ClosedAsync(ct).ConfigureAwait(false), "close code after signing out");
            CoreAssert.Equal("error", client.Received.Last().GetProperty("type").GetString()!, "the reason comes first");
        }

        private static async Task ManyAsync(ServerHost host, CancellationToken ct)
        {
            EventHub hub = host.Server.Services.Events;
            for (int i = 0; i < 100 && hub.Subscribers > 0; i++) await Task.Delay(50, ct).ConfigureAwait(false);
            CoreAssert.Equal(0, hub.Subscribers, "clients of earlier tests have left");
            EventClient[] clients = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => EventClient.SignInAsync(host, host.Viewer, ct))).ConfigureAwait(false);
            CoreAssert.Equal(20, hub.Subscribers, "subscribers");
            for (int i = 0; i < 500; i++) hub.Publish("run.event", host.Viewer.TenantId, "run_many", new { n = i });
            await Task.WhenAll(clients.Select(async c =>
            {
                for (int i = 0; i < 500; i++) CoreAssert.Equal(i, (await c.NextAsync("run.event", ct).ConfigureAwait(false)).GetProperty("data").GetProperty("n").GetInt32(), "order of events");
            })).ConfigureAwait(false);
            foreach (EventClient client in clients) client.Dispose();
            for (int i = 0; i < 2400 && hub.Subscribers > 0; i++) await Task.Delay(50, ct).ConfigureAwait(false);
            CoreAssert.Equal(0, hub.Subscribers, "subscribers after the clients left");
        }

        private static async Task StoppingAsync(ServerHost host, CancellationToken ct)
        {
            using EventClient client = await EventClient.SignInAsync(host, host.Viewer, ct).ConfigureAwait(false);
            Task stop = host.Server.StopAsync();
            await client.NextAsync("server.stopping", ct).ConfigureAwait(false);
            CoreAssert.Equal(1001, await client.ClosedAsync(ct).ConfigureAwait(false), "close code");
            await stop.ConfigureAwait(false);
        }
    }
}
