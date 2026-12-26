namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Link;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Enrollment of runners over HTTP, with the enrollment code of the real runner.
    /// </summary>
    public static class RunnerApiTests
    {
        /// <summary>
        /// Suite.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerRunnerApi", "Runner enrollment", kind);
            suite.Add("Redeem", "A runner enrolls with a one-time token and gets its own credential", RedeemAsync);
            suite.Add("Once", "A token works once, also when many requests come together", OnceAsync);
            suite.Add("Refused", "Unknown, expired and incomplete requests and other versions are refused", RefusedAsync);
            suite.Add("Names", "A name belongs to one runner of a tenant, and a revoked runner gives it up", NamesAsync);
            suite.Add("Audit", "Tokens that do not work are in the audit log with the reason, never with the token", AuditAsync);
            suite.Add("Limited", "Attempts from one address are limited, also when they come together", (host, ct) => LimitedAsync(kind, ct));
            suite.Add("Proxy", "Behind a trusted proxy the address of the client counts, and nobody else is believed", (host, ct) => ProxyAsync(kind, ct));
            return suite.Build();
        }

        internal static async Task<string> TokenAsync(ServerHost host, string name, CancellationToken ct, params string[] labels)
        {
            return (await host.Admin.PostAsync("/api/v1/runner-enrollments", new { name, labels }, ct).ConfigureAwait(false)).Expect(201).As<Waffle.Server.Core.Responses.RunnerEnrollmentResponse>().Token;
        }

        internal static Task<RunnerCredential> EnrollAsync(ServerHost host, string token, CancellationToken ct, List<string>? labels = null)
        {
            return new RunnerEnroller().EnrollAsync(new RunnerServerAddress(host.Server.BaseUrl, false), false, token, "machine", labels, ct);
        }

        private static object Body(string token, string version = RunnerProtocol.Version)
        {
            return new { token, name = "machine", protocolVersion = version, waffleVersion = "0.2.0", platform = "macOS", architecture = "Arm64" };
        }

        private static async Task RedeemAsync(ServerHost host, CancellationToken ct)
        {
            string token = await TokenAsync(host, "redeem", ct, "mac", "fast").ConfigureAwait(false);
            RunnerCredential made = await EnrollAsync(host, token, ct, new List<string> { "own" }).ConfigureAwait(false);
            CoreAssert.True(made.Name == "redeem" && made.Secret.Length > 30 && made.Secret != token, "credential");
            ApiReply reply = (await host.Viewer.GetAsync("/api/v1/runners/" + made.RunnerId, ct).ConfigureAwait(false)).Expect(200);
            Runner runner = reply.As<Runner>();
            CoreAssert.True(runner.Name == "redeem" && runner.State == RunnerStateEnum.Offline && runner.Labels.SequenceEqual(new string[] { "mac", "fast" }) && !String.IsNullOrEmpty(runner.Version) && !String.IsNullOrEmpty(runner.Platform), "runner: " + reply.Text);
            CoreAssert.True(!reply.Text.Contains(made.Secret, StringComparison.Ordinal) && !reply.Text.Contains("credentialHash", StringComparison.OrdinalIgnoreCase), "the credential is shown once");
            (await host.OtherAdmin.GetAsync("/api/v1/runners/" + made.RunnerId, ct).ConfigureAwait(false)).Fails(404, "notFound");
            Runner stored = (await host.Server.Services.Database.Runners.ReadAsync(TenantScope.All, made.RunnerId, ct).ConfigureAwait(false))!;
            CoreAssert.True(stored.TenantId == host.Admin.TenantId && stored.CredentialHash.Length > 0 && stored.CredentialHash != made.Secret, "only a hash is stored");
            CoreAssert.Equal("enrolled", (await host.Viewer.GetAsync("/api/v1/runners/" + made.RunnerId + "/events", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunnerEvent>>().Objects.Single().EventType, "event");
            CoreAssert.True((await host.Admin.GetAsync("/api/v1/audit-events?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<AuditEvent>>().Objects.Any(a => a.EventType == "runnerEnrolled" && a.ResourceType == "runner" && a.ResourceId != null && a.ResourceName != null && a.Reason == null), "audit log");

            RunnerCredential plain = await EnrollAsync(host, await TokenAsync(host, "plain", ct).ConfigureAwait(false), ct, new List<string> { "own" }).ConfigureAwait(false);
            CoreAssert.Equal("own", (await host.Viewer.GetAsync("/api/v1/runners/" + plain.RunnerId, ct).ConfigureAwait(false)).Expect(200).As<Runner>().Labels.Single(), "the runner's labels count when the administrator set none");
        }

        private static async Task OnceAsync(ServerHost host, CancellationToken ct)
        {
            string token = await TokenAsync(host, "once", ct).ConfigureAwait(false);
            ApiReply[] replies = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => host.Anonymous.PostAsync("/api/v1/runner-enrollments/redeem", Body(token), ct))).ConfigureAwait(false);
            CoreAssert.Equal(1, replies.Count(r => r.Status == 201), "one winner: " + String.Join(",", replies.Select(r => r.Status)));
            foreach (ApiReply reply in replies.Where(r => r.Status != 201)) reply.Fails(400, "tokenInvalid");
            CoreAssert.Equal(1L, (await host.Admin.GetAsync("/api/v1/runners?search=once", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Runner>>().TotalRecords, "one runner");
            string? code = null;
            try
            {
                await EnrollAsync(host, token, ct).ConfigureAwait(false);
            }
            catch (RunnerProtocolException e)
            {
                code = e.Code;
            }
            CoreAssert.Equal(RunnerErrorCodes.TokenInvalid, code, "the runner understands the refusal");
        }

        private static async Task RefusedAsync(ServerHost host, CancellationToken ct)
        {
            (await host.Anonymous.PostAsync("/api/v1/runner-enrollments/redeem", new { }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "token");
            (await host.Anonymous.PostAsync("/api/v1/runner-enrollments/redeem", new { token = "x" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "protocolVersion");
            (await host.Anonymous.PostAsync("/api/v1/runner-enrollments/redeem", Body("wfe_unknown"), ct).ConfigureAwait(false)).Fails(400, "tokenInvalid");
            string token = await TokenAsync(host, "late", ct).ConfigureAwait(false);
            (await host.Anonymous.PostAsync("/api/v1/runner-enrollments/redeem", Body(token, "2.0"), ct).ConfigureAwait(false)).Fails(400, "versionMismatch");
            IRunnerEnrollmentMethods enrollments = host.Server.Services.Database.RunnerEnrollments;
            RunnerEnrollment stored = (await enrollments.EnumerateAsync(TenantScope.All, new EnumerationQuery { MaxResults = 100 }, true, ct).ConfigureAwait(false)).Objects.Single(e => e.Name == "late");
            stored.ExpiresUtc = DateTime.UtcNow.AddMinutes(-1);
            await enrollments.UpdateAsync(stored, ct).ConfigureAwait(false);
            (await host.Anonymous.PostAsync("/api/v1/runner-enrollments/redeem", Body(token), ct).ConfigureAwait(false)).Fails(400, "tokenInvalid");
        }

        private static async Task<List<AuditEvent>> AuditAsync(ServerHost host, string type, CancellationToken ct)
        {
            return (await host.System.GetAsync("/api/v1/audit-events?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<AuditEvent>>().Objects.Where(a => a.EventType == type).ToList();
        }

        private static async Task AuditAsync(ServerHost host, CancellationToken ct)
        {
            string token = await TokenAsync(host, "audited", ct).ConfigureAwait(false);
            await EnrollAsync(host, token, ct).ConfigureAwait(false);
            (await host.Anonymous.PostAsync("/api/v1/runner-enrollments/redeem", Body(token), ct).ConfigureAwait(false)).Fails(400, "tokenInvalid");
            (await host.Anonymous.PostAsync("/api/v1/runner-enrollments/redeem", Body("wfe_guess"), ct).ConfigureAwait(false)).Fails(400, "tokenInvalid");
            List<AuditEvent> failed = await AuditAsync(host, "runnerEnrollFailed", ct).ConfigureAwait(false);
            AuditEvent used = failed.First(a => a.Principal == "audited");
            CoreAssert.True(used.Outcome == "failure" && used.Reason == "used token" && used.TenantId == host.Admin.TenantId && used.SourceIp == "127.0.0.1", "used: " + used.Reason + " " + used.SourceIp);
            CoreAssert.True(failed.Any(a => a.Reason == "unknown token" && a.TenantId == null && a.Principal == null), "unknown");
            string text = (await host.System.GetAsync("/api/v1/audit-events?maxResults=1000", ct).ConfigureAwait(false)).Text;
            CoreAssert.True(!text.Contains(token, StringComparison.Ordinal) && !text.Contains("wfe_guess", StringComparison.Ordinal), "no token in the log");
            CoreAssert.True((await host.Admin.GetAsync("/api/v1/audit-events?maxResults=1000", ct).ConfigureAwait(false)).As<EnumerationResult<AuditEvent>>().Objects.Any(a => a.Id == used.Id), "the administrator of the tenant sees a used token");
        }

        private static Dictionary<string, string> Limits(int perMinute, string? proxies = null)
        {
            Dictionary<string, string> ret = new Dictionary<string, string> { { "WAFFLE_SECURITY_LOGIN_MAX_PER_MINUTE", perMinute.ToString(System.Globalization.CultureInfo.InvariantCulture) } };
            if (proxies != null) ret["WAFFLE_REST_TRUSTED_PROXIES"] = proxies;
            return ret;
        }

        private static async Task LimitedAsync(TestDatabaseEnum kind, CancellationToken ct)
        {
            // Twelve, because the host signs its own people in from this address.
            ServerHost host = await ServerHost.StartAsync(kind, Limits(12), null, ct).ConfigureAwait(false);
            await using (host.ConfigureAwait(false))
            {
                string token = await TokenAsync(host, "limited", ct).ConfigureAwait(false);
                // Sign-ins did not use anything up. Requests that are not complete count too.
                (await host.Anonymous.PostAsync("/api/v1/runner-enrollments/redeem", new { }, ct).ConfigureAwait(false)).Fails(400, "validationFailed");
                ApiReply[] replies = await Task.WhenAll(Enumerable.Range(0, 30).Select(i => host.Anonymous.PostAsync("/api/v1/runner-enrollments/redeem", Body("wfe_guess" + i), ct))).ConfigureAwait(false);
                CoreAssert.Equal("11 19", replies.Count(r => r.Status == 400) + " " + replies.Count(r => r.Status == 429), "answered and refused");
                ApiReply refused = await host.Anonymous.PostAsync("/api/v1/runner-enrollments/redeem", Body(token), ct).ConfigureAwait(false);
                refused.Fails(429, "tooManyAttempts");
                int wait = Int32.Parse(refused.Headers["retry-after"], System.Globalization.CultureInfo.InvariantCulture);
                CoreAssert.True(wait >= 1 && wait <= 60 && refused.Text.Contains("retryAfterSeconds", StringComparison.Ordinal), "wait: " + wait + " " + refused.Text);
                // A forwarded address is not believed without a trusted proxy.
                ApiClient forged = new ApiClient(host.Server.BaseUrl);
                forged.Headers["x-forwarded-for"] = "203.0.113.7";
                (await forged.PostAsync("/api/v1/runner-enrollments/redeem", Body(token), ct).ConfigureAwait(false)).Fails(429, "tooManyAttempts");
                RunnerProtocolException? told = null;
                try
                {
                    await EnrollAsync(host, token, ct).ConfigureAwait(false);
                }
                catch (RunnerProtocolException e)
                {
                    told = e;
                }
                CoreAssert.True(told?.Code == RunnerErrorCodes.TooManyAttempts && told.Message.Contains("again", StringComparison.Ordinal) && !told.Message.Contains(token, StringComparison.Ordinal), "the runner says what to do: " + told?.Message);
                List<AuditEvent> limited = await AuditAsync(host, "runnerEnrollLimited", ct).ConfigureAwait(false);
                CoreAssert.True(limited.Count == 22 && limited.All(a => a.Outcome == "denied" && a.SourceIp == "127.0.0.1"), "audit: " + limited.Count);
                await host.SignInAdminAsync(ct).ConfigureAwait(false);
            }
        }

        private static async Task ProxyAsync(TestDatabaseEnum kind, CancellationToken ct)
        {
            ServerHost host = await ServerHost.StartAsync(kind, Limits(12, "127.0.0.1"), null, ct).ConfigureAwait(false);
            await using (host.ConfigureAwait(false))
            {
                string token = await TokenAsync(host, "proxied", ct).ConfigureAwait(false);
                ApiClient guesser = new ApiClient(host.Server.BaseUrl);
                for (int i = 0; i < 12; i++)
                {
                    // Only the last address is the proxy's word. The first is made up by the client, to look like somebody new.
                    guesser.Headers["x-forwarded-for"] = "198.51.100." + i + ", 203.0.113.7";
                    (await guesser.PostAsync("/api/v1/runner-enrollments/redeem", Body("wfe_guess" + i), ct).ConfigureAwait(false)).Fails(400, "tokenInvalid");
                }
                guesser.Headers["x-forwarded-for"] = "198.51.100.99, 203.0.113.7";
                (await guesser.PostAsync("/api/v1/runner-enrollments/redeem", Body(token), ct).ConfigureAwait(false)).Fails(429, "tooManyAttempts");
                CoreAssert.Equal("203.0.113.7", (await AuditAsync(host, "runnerEnrollLimited", ct).ConfigureAwait(false)).Single().SourceIp, "address in the log");
                ApiClient honest = new ApiClient(host.Server.BaseUrl);
                honest.Headers["x-forwarded-for"] = "203.0.113.8";
                (await honest.PostAsync("/api/v1/runner-enrollments/redeem", Body(token), ct).ConfigureAwait(false)).Expect(201);
            }
        }

        private static async Task NamesAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential first = await EnrollAsync(host, await TokenAsync(host, "same", ct).ConfigureAwait(false), ct).ConfigureAwait(false);
            string second = await TokenAsync(host, "same", ct).ConfigureAwait(false);
            (await host.Anonymous.PostAsync("/api/v1/runner-enrollments/redeem", Body(second), ct).ConfigureAwait(false)).Fails(409, "conflict");
            (await host.Admin.PostAsync("/api/v1/runners/" + first.RunnerId + "/revoke", null, ct).ConfigureAwait(false)).Expect(200);
            RunnerCredential again = await EnrollAsync(host, second, ct).ConfigureAwait(false);
            CoreAssert.True(again.Name == "same" && again.RunnerId != first.RunnerId, "the refused attempt did not use the token up");
            CoreAssert.True((await host.Admin.GetAsync("/api/v1/runners/" + first.RunnerId, ct).ConfigureAwait(false)).Expect(200).As<Runner>().Name.StartsWith("same (revoked ", StringComparison.Ordinal), "old runner");
            string other = (await host.OtherAdmin.PostAsync("/api/v1/runner-enrollments", new { name = "same" }, ct).ConfigureAwait(false)).Expect(201).As<Waffle.Server.Core.Responses.RunnerEnrollmentResponse>().Token;
            CoreAssert.Equal("same", (await EnrollAsync(host, other, ct).ConfigureAwait(false)).Name, "another tenant");
        }
    }
}
