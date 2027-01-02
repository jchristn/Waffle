namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Net;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle.Exceptions;
    using Waffle.Server;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runners;
    using Waffle.Server.Core.Services;
    using Waffle.Subjects;

    /// <summary>
    /// Secrets, subjects, judges, catalog, suites, packs, profiles and runner records over HTTP.
    /// </summary>
    public static class ResourceApiTests
    {
        private const string _Key = "sk-test-0123456789abcd";

        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerResourceApi", "Resource routes", kind) { Options = Options };
            suite.Settings["WAFFLE_REST_MAX_UPLOAD_BYTES"] = "20000000";
            suite.Add("Secrets", "Secrets are stored encrypted, never shown and protected while in use", SecretsAsync);
            suite.Add("Subjects", "Subjects are created, changed and deleted with every rule checked", SubjectsAsync);
            suite.Add("PastedKeys", "White space around a pasted key is left out and the answer says so", PastedKeysAsync);
            suite.Add("HeaderSecrets", "Extra headers take their value from a stored secret that no answer shows, for the server and for runners", HeaderSecretsAsync);
            suite.Add("HeaderKeys", "Readable headers that look like keys give a warning and are hidden from viewers", HeaderKeysAsync);
            suite.Add("SubjectTest", "A subject test sends one request with the stored key and reports each kind of failure", SubjectTestAsync);
            suite.Add("Models", "Models of an endpoint are listed, searched and paged", ModelsAsync);
            suite.Add("UnsavedModels", "Models of an endpoint are listed before a subject is saved, for every style, and nothing of it is stored", UnsavedModelsAsync);
            suite.Add("OllamaGateway", "A gateway that passes only Ollama's own API is listed, saved and tested", OllamaGatewayAsync);
            suite.Add("UnsavedModelRules", "A list for an unsaved endpoint follows the rules of a subject, and says why there is none", UnsavedModelRulesAsync);
            suite.Add("Endpoints", "Metadata and link-local addresses are refused, also behind names and redirects", EndpointsAsync);
            suite.Add("Judges", "Judges are created, changed and deleted with every rule checked", JudgesAsync);
            suite.Add("Suites", "Suites are uploaded, validated, changed and deleted", SuitesAsync);
            suite.Add("Uploads", "Unsafe and broken uploads are refused", UploadsAsync);
            suite.Add("Packs", "Packs are uploaded, validated, read back and deleted", PacksAsync);
            suite.Add("Catalog", "Dimensions, templates, graders and recorded fields are listed and filtered", CatalogAsync);
            suite.Add("Preview", "A template preview gives the same cases for the same seed", PreviewAsync);
            suite.Add("Profiles", "Profiles are validated, stored, resolved and protected when built in", ProfilesAsync);
            suite.Add("Runners", "Enrollment tokens are shown once and runners can be revoked", RunnersAsync);
            return suite.Build();
        }

        private static ServerOptions Options()
        {
            return new ServerOptions
            {
                Resolve = (host, ct) => Task.FromResult(host switch
                {
                    "metadata.test" => new IPAddress[] { IPAddress.Parse("127.0.0.1"), IPAddress.Parse("169.254.169.254") },
                    "local.test" => new IPAddress[] { IPAddress.Loopback },
                    _ => throw new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.HostNotFound)
                })
            };
        }

        private static Dictionary<string, object> SubjectBody(string name, string endpoint = "http://127.0.0.1:9/v1")
        {
            return new Dictionary<string, object> { { "name", name }, { "access", "api" }, { "provider", "openai" }, { "endpoint", endpoint }, { "model", "stub-model-a" } };
        }

        private static async Task<ApiReply> SubjectAsync(ServerHost host, CancellationToken ct, string field, object value, string access = "api")
        {
            Dictionary<string, object> body = SubjectBody("rule " + Guid.NewGuid().ToString("N"));
            body["access"] = access;
            body[field] = value;
            return await host.Admin.PostAsync("/api/v1/subjects", body, ct).ConfigureAwait(false);
        }

        private static async Task SecretsAsync(ServerHost host, CancellationToken ct)
        {
            ApiReply reply = (await host.Admin.PostAsync("/api/v1/secrets", new { name = "key", description = "d", value = _Key }, ct).ConfigureAwait(false)).Expect(201);
            Secret secret = reply.As<Secret>();
            CoreAssert.True(secret.Last4 == "abcd" && secret.TenantId == host.Admin.TenantId && !reply.Text.Contains(_Key, StringComparison.Ordinal), "created secret: " + reply.Text);
            Secret stored = (await host.Server.Services.Database.Secrets.ReadAsync(Waffle.Server.Core.Database.TenantScope.All, secret.Id, ct).ConfigureAwait(false))!;
            CoreAssert.True(stored.ValueEncrypted.Length > 20 && !stored.ValueEncrypted.Contains(_Key, StringComparison.Ordinal), "stored value is encrypted");
            CoreAssert.Equal<string?>(null, (await host.Admin.PostAsync("/api/v1/secrets", new { name = "short", value = "abc" }, ct).ConfigureAwait(false)).Expect(201).As<Secret>().Last4, "a short key shows none of its characters");
            (await host.Admin.PostAsync("/api/v1/secrets", new { name = "key", value = "x" }, ct).ConfigureAwait(false)).Fails(409, "conflict", "name");
            (await host.OtherAdmin.PostAsync("/api/v1/secrets", new { name = "key", value = "x" }, ct).ConfigureAwait(false)).Expect(201);
            (await host.Admin.PostAsync("/api/v1/secrets", new { name = "none" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "value");
            (await host.Admin.PostAsync("/api/v1/secrets", new { value = "x" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "name");
            (await host.Admin.PostAsync("/api/v1/secrets", new { name = "long", value = new string('x', 100000) }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "value");
            (await host.Admin.PutAsync("/api/v1/secrets/" + secret.Id, new { value = "" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "value");
            Secret renamed = (await host.Admin.PutAsync("/api/v1/secrets/" + secret.Id, new { name = "key 2" }, ct).ConfigureAwait(false)).Expect(200).As<Secret>();
            CoreAssert.True(renamed.Name == "key 2" && renamed.Last4 == "abcd" && renamed.Description == "d", "a rename keeps the value");

            Dictionary<string, object> body = SubjectBody("uses secret");
            body["secretId"] = secret.Id;
            string subject = await SampleWorld.IdAsync(host.Admin, "subjects", body, ct).ConfigureAwait(false);
            CoreAssert.Equal(subject, (await host.Admin.DeleteAsync("/api/v1/secrets/" + secret.Id, ct).ConfigureAwait(false)).Fails(409, "inUse").Parameters["usedBy"], "who uses the secret");
            (await host.Admin.PutAsync("/api/v1/subjects/" + subject, new { secretId = "" }, ct).ConfigureAwait(false)).Expect(200);
            (await host.Admin.DeleteAsync("/api/v1/secrets/" + secret.Id, ct).ConfigureAwait(false)).Expect(204);
            (await host.Admin.GetAsync("/api/v1/secrets/" + secret.Id, ct).ConfigureAwait(false)).Fails(404, "notFound");
            await host.Server.Services.History.FlushAsync(ct).ConfigureAwait(false);
            string history = (await host.Admin.GetAsync("/api/v1/request-history?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).Text;
            foreach (JsonElement item in JsonDocument.Parse(history).RootElement.GetProperty("objects").EnumerateArray())
            {
                CoreAssert.True(!(await host.Admin.GetAsync("/api/v1/request-history/" + item.GetProperty("id").GetString(), ct).ConfigureAwait(false)).Text.Contains(_Key, StringComparison.Ordinal), "the request history holds a secret");
            }
        }

        private static async Task SubjectsAsync(ServerHost host, CancellationToken ct)
        {
            Dictionary<string, object> body = SubjectBody("subject");
            body["labels"] = new Dictionary<string, string> { { "team", "x" } };
            body["headers"] = new Dictionary<string, string> { { "X-Org", "y" } };
            body["inputPricePerMillionTokens"] = 1.25;
            Subject subject = (await host.Admin.PostAsync("/api/v1/subjects", body, ct).ConfigureAwait(false)).Expect(201).As<Subject>();
            CoreAssert.True(subject.Auth == "default" && subject.Active && !subject.RunnerOnly && subject.Labels["team"] == "x" && subject.InputPricePerMillionTokens == 1.25m, "created subject");
            (await host.Admin.PostAsync("/api/v1/subjects", body, ct).ConfigureAwait(false)).Fails(409, "conflict", "name");
            Subject changed = (await host.Admin.PutAsync("/api/v1/subjects/" + subject.Id, new { name = "renamed", labels = new Dictionary<string, string>(), active = false }, ct).ConfigureAwait(false)).Expect(200).As<Subject>();
            CoreAssert.True(changed.Name == "renamed" && changed.Labels.Count == 0 && !changed.Active && changed.Model == "stub-model-a" && changed.Headers["X-Org"] == "y", "changed subject");

            (await SubjectAsync(host, ct, "name", " ").ConfigureAwait(false)).Fails(400, "validationFailed", "name");
            (await SubjectAsync(host, ct, "name", new string('x', 1000)).ConfigureAwait(false)).Fails(400, "validationFailed", "name");
            (await SubjectAsync(host, ct, "model", "").ConfigureAwait(false)).Fails(400, "validationFailed", "model");
            (await SubjectAsync(host, ct, "provider", "acme").ConfigureAwait(false)).Fails(400, "validationFailed", "provider");
            (await SubjectAsync(host, ct, "auth", "magic").ConfigureAwait(false)).Fails(400, "validationFailed", "auth");
            (await SubjectAsync(host, ct, "auth", "header").ConfigureAwait(false)).Fails(400, "validationFailed", "authHeader");
            (await SubjectAsync(host, ct, "authHeader", "bad header").ConfigureAwait(false)).Fails(400, "validationFailed", "authHeader");
            (await SubjectAsync(host, ct, "headers", new Dictionary<string, string> { { "Authorization", "x" } }).ConfigureAwait(false)).Fails(400, "validationFailed", "headers");
            (await SubjectAsync(host, ct, "headers", new Dictionary<string, string> { { "X-A", "a\r\nX-B: b" } }).ConfigureAwait(false)).Fails(400, "validationFailed", "headers");
            (await SubjectAsync(host, ct, "headers", new Dictionary<string, string?> { { "X-A", null } }).ConfigureAwait(false)).Fails(400, "validationFailed", "headers");
            (await SubjectAsync(host, ct, "timeoutSeconds", 0).ConfigureAwait(false)).Fails(400, "validationFailed", "timeoutSeconds");
            (await SubjectAsync(host, ct, "inputPricePerMillionTokens", -1).ConfigureAwait(false)).Fails(400, "validationFailed", "inputPricePerMillionTokens");
            (await SubjectAsync(host, ct, "secretId", "sec_nothing").ConfigureAwait(false)).Fails(400, "validationFailed", "secretId");
            (await SubjectAsync(host, ct, "keyReference", "env:KEY").ConfigureAwait(false)).Fails(400, "validationFailed", "keyReference");
            (await SubjectAsync(host, ct, "command", "", "command").ConfigureAwait(false)).Fails(400, "validationFailed", "command");
            (await SubjectAsync(host, ct, "harness", "", "harness").ConfigureAwait(false)).Fails(400, "validationFailed", "harness");
            foreach (string bad in new string[] { "ftp://x", "not a url", "/v1", "http://user:pw@127.0.0.1/v1" }) (await SubjectAsync(host, ct, "endpoint", bad).ConfigureAwait(false)).Fails(400, "validationFailed", "endpoint");
            CoreAssert.True((await SubjectAsync(host, ct, "harness", "claude", "harness").ConfigureAwait(false)).Expect(201).As<Subject>().RunnerOnly, "a harness always needs a runner");

            EnumerationResult<Subject> found = (await host.Viewer.GetAsync("/api/v1/subjects?search=RENAM", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Subject>>();
            CoreAssert.True(found.TotalRecords == 1 && found.Objects[0].Id == subject.Id, "search by name");
            string judge = await SampleWorld.IdAsync(host.Admin, "judges", new { name = "holds subject", subjectId = subject.Id }, ct).ConfigureAwait(false);
            (await host.Admin.DeleteAsync("/api/v1/subjects/" + subject.Id, ct).ConfigureAwait(false)).Fails(409, "inUse");
            (await host.Admin.DeleteAsync("/api/v1/judges/" + judge, ct).ConfigureAwait(false)).Expect(204);
            (await host.Admin.DeleteAsync("/api/v1/subjects/" + subject.Id, ct).ConfigureAwait(false)).Expect(204);
            (await host.Admin.DeleteAsync("/api/v1/subjects/" + subject.Id, ct).ConfigureAwait(false)).Fails(404, "notFound");
        }

        private static async Task PastedKeysAsync(ServerHost host, CancellationToken ct)
        {
            using StubModelServer stub = new StubModelServer(r => StubReply.Text("ready"));
            Secret pasted = (await host.Admin.PostAsync("/api/v1/secrets", new { name = "pasted", value = "\uFEFF  " + _Key + "\u200B \r\n" }, ct).ConfigureAwait(false)).Expect(201).As<Secret>();
            CoreAssert.True(pasted.ValueTrimmed && pasted.Last4 == "abcd", "the answer says that the value was trimmed");
            Dictionary<string, object> body = SubjectBody("pasted key", stub.OpenAiEndpoint.ToString());
            body["secretId"] = pasted.Id;
            string id = await SampleWorld.IdAsync(host.Admin, "subjects", body, ct).ConfigureAwait(false);
            CoreAssert.True((await host.Admin.PostAsync("/api/v1/subjects/" + id + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>().Succeeded, "a pasted key works");
            CoreAssert.Equal("Bearer " + _Key, stub.Requests.Last().Headers["authorization"], "the key without the space around it");
            CoreAssert.True(!(await host.Admin.GetAsync("/api/v1/secrets/" + pasted.Id, ct).ConfigureAwait(false)).Expect(200).As<Secret>().ValueTrimmed, "only the answer to the request says it");
            CoreAssert.True(!(await host.Admin.PutAsync("/api/v1/secrets/" + pasted.Id, new { value = "two words" }, ct).ConfigureAwait(false)).Expect(200).As<Secret>().ValueTrimmed, "white space inside a value stays");
            foreach (string blank in new string[] { " ", "\r\n", "\u200B" })
            {
                (await host.Admin.PostAsync("/api/v1/secrets", new { name = "blank", value = blank }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "value");
                (await host.Admin.PutAsync("/api/v1/secrets/" + pasted.Id, new { value = blank }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "value");
            }
            string password = " correct horse battery ";
            (await host.Admin.PostAsync("/api/v1/users", new { email = "spaces@a", password }, ct).ConfigureAwait(false)).Expect(201);
            (await host.Anonymous.PostAsync("/api/v1/auth/login", new { email = "spaces@a", password }, ct).ConfigureAwait(false)).Expect(200);
            (await host.Anonymous.PostAsync("/api/v1/auth/login", new { email = "spaces@a", password = password.Trim() }, ct).ConfigureAwait(false)).Fails(401, "invalidCredentials");
        }

        private static async Task HeaderSecretsAsync(ServerHost host, CancellationToken ct)
        {
            const string team = "team value that nobody sees";
            using StubModelServer stub = new StubModelServer(r => r.Model == "wrong" ? new StubReply { StatusCode = 401, RawBody = "{\"error\":{\"message\":\"bad " + team + "\"}}" } : StubReply.Text("ready"));
            string key = await SampleWorld.IdAsync(host.Admin, "secrets", new { name = "header endpoint key", value = _Key }, ct).ConfigureAwait(false);
            string secret = await SampleWorld.IdAsync(host.Admin, "secrets", new { name = "header team key", value = team }, ct).ConfigureAwait(false);
            string foreign = await SampleWorld.IdAsync(host.OtherAdmin, "secrets", new { name = "header foreign", value = team }, ct).ConfigureAwait(false);
            Dictionary<string, object> body = SubjectBody("header secrets", stub.OpenAiEndpoint.ToString());
            body["secretId"] = key;
            body["headers"] = new Dictionary<string, string> { { "X-Org", "y" } };
            body["headerSecrets"] = new Dictionary<string, string> { { "X-Team-Key", secret } };
            ApiReply made = (await host.Admin.PostAsync("/api/v1/subjects", body, ct).ConfigureAwait(false)).Expect(201);
            Subject subject = made.As<Subject>();
            CoreAssert.True(subject.HeaderSecrets["X-Team-Key"] == secret && subject.HeaderWarnings.Count == 0 && !made.Text.Contains(team, StringComparison.Ordinal), "the answer names the secret only: " + made.Text);
            CoreAssert.True((await host.Admin.PostAsync("/api/v1/subjects/" + subject.Id + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>().Succeeded, "test");
            CoreAssert.True(stub.Requests.Last().Headers["X-Team-Key"] == team && stub.Requests.Last().Headers["X-Org"] == "y" && stub.Requests.Last().Headers["authorization"] == "Bearer " + _Key, "all three headers arrive");

            Waffle.Runner.Protocol.RunnerSubject sent = await RunnerOfferBuilder.SubjectAsync((await host.Server.Services.Database.Subjects.ReadAsync(TenantScope.All, subject.Id, ct).ConfigureAwait(false))!, host.Server.Services.Subjects, ct).ConfigureAwait(false);
            CoreAssert.Equal("X-Org=y,X-Team-Key=" + team, String.Join(",", sent.Headers.Select(h => h.Name + "=" + h.Value)), "a runner gets the value");

            await host.Admin.PutAsync("/api/v1/subjects/" + subject.Id, new { model = "wrong" }, ct).ConfigureAwait(false);
            ApiReply wrong = (await host.Admin.PostAsync("/api/v1/subjects/" + subject.Id + "/test", null, ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True(wrong.As<SubjectTestResponse>().ErrorCode == "endpointRejected" && !wrong.Text.Contains(team, StringComparison.Ordinal), "a refused value is not repeated: " + wrong.Text);

            CoreAssert.Equal(subject.Id, (await host.Admin.GetAsync("/api/v1/subjects?secretId=" + secret, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Subject>>().Objects.Single().Id, "who uses the secret in a header");
            CoreAssert.Equal(0L, (await host.Admin.GetAsync("/api/v1/subjects?secretId=%25", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Subject>>().TotalRecords, "a wildcard is text");
            CoreAssert.Equal(subject.Id, (await host.Admin.DeleteAsync("/api/v1/secrets/" + secret, ct).ConfigureAwait(false)).Fails(409, "inUse").Parameters["usedBy"], "a secret of a header stays");
            CoreAssert.True((await host.Admin.PutAsync("/api/v1/subjects/" + subject.Id, new { description = "d" }, ct).ConfigureAwait(false)).Expect(200).As<Subject>().HeaderSecrets.Count == 1, "an absent field keeps its value");

            foreach (KeyValuePair<string, string> bad in new Dictionary<string, string> { { "X-Other", foreign }, { "X-None", "sec_nothing" }, { "bad name", secret }, { "x-org", secret }, { "authorization", secret } })
                (await host.Admin.PutAsync("/api/v1/subjects/" + subject.Id, new { headerSecrets = new Dictionary<string, string> { { bad.Key, bad.Value } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "headerSecrets");
            Dictionary<string, string> many = Enumerable.Range(0, 32).ToDictionary(i => "X-H" + i, i => secret);
            (await host.Admin.PutAsync("/api/v1/subjects/" + subject.Id, new { headerSecrets = many }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "headerSecrets");

            // Without a key of its own the subject may send any credential header.
            string bearer = await SampleWorld.IdAsync(host.Admin, "secrets", new { name = "header bearer", value = "Custom 123" }, ct).ConfigureAwait(false);
            (await host.Admin.PutAsync("/api/v1/subjects/" + subject.Id, new { model = "m", secretId = "", headerSecrets = new Dictionary<string, string> { { "Authorization", bearer } } }, ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True((await host.Admin.PostAsync("/api/v1/subjects/" + subject.Id + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>().Succeeded && stub.Requests.Last().Headers["authorization"] == "Custom 123", "Authorization from a secret");
            await host.Admin.PutAsync("/api/v1/secrets/" + bearer, new { value = "two\nlines" }, ct).ConfigureAwait(false);
            CoreAssert.Equal("subjectInvalid", (await host.Admin.PostAsync("/api/v1/subjects/" + subject.Id + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>().ErrorCode, "a value with lines is no header");
            (await host.Admin.PutAsync("/api/v1/subjects/" + subject.Id, new { headerSecrets = new Dictionary<string, string>() }, ct).ConfigureAwait(false)).Expect(200);
            (await host.Admin.DeleteAsync("/api/v1/secrets/" + bearer, ct).ConfigureAwait(false)).Expect(204);
        }

        private static async Task HeaderKeysAsync(ServerHost host, CancellationToken ct)
        {
            Dictionary<string, object> body = SubjectBody("readable keys");
            body["headers"] = new Dictionary<string, string> { { "X-Team-Key", "sk-team-0123456789" }, { "X-Route", " hf_abcdefgh12345678 " }, { "X-Org", "research" } };
            Subject admin = (await host.Admin.PostAsync("/api/v1/subjects", body, ct).ConfigureAwait(false)).Expect(201).As<Subject>();
            CoreAssert.True(String.Join(",", admin.HeaderWarnings) == "X-Team-Key,X-Route" && admin.Headers["X-Route"] == "hf_abcdefgh12345678", "warnings: " + String.Join(",", admin.HeaderWarnings));
            Subject viewer = (await host.Viewer.GetAsync("/api/v1/subjects/" + admin.Id, ct).ConfigureAwait(false)).Expect(200).As<Subject>();
            Subject listed = (await host.Viewer.GetAsync("/api/v1/subjects?search=readable", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Subject>>().Objects.Single();
            foreach (Subject seen in new Subject[] { viewer, listed })
                CoreAssert.True(seen.Headers["X-Team-Key"] == "[redacted]" && seen.Headers["X-Route"] == "[redacted]" && seen.Headers["X-Org"] == "research", "a viewer: " + String.Join(",", seen.Headers.Values));
            CoreAssert.Equal("sk-team-0123456789", (await host.Admin.GetAsync("/api/v1/subjects/" + admin.Id, ct).ConfigureAwait(false)).Expect(200).As<Subject>().Headers["X-Team-Key"], "an administrator can still correct it");
        }

        private static async Task SubjectTestAsync(ServerHost host, CancellationToken ct)
        {
            using StubModelServer stub = new StubModelServer(r => r.Model == "slow" ? new StubReply { Content = "late", DelayMs = 5000 } : r.Model == "wrong" ? new StubReply { StatusCode = 401, RawBody = "{\"error\":{\"message\":\"bad key " + _Key + "\"}}" } : r.Model == "silent" ? StubReply.Text("") : StubReply.Text("ready"));
            string secret = await SampleWorld.IdAsync(host.Admin, "secrets", new { name = "test key", value = _Key }, ct).ConfigureAwait(false);
            Dictionary<string, object> body = SubjectBody("tested", stub.OpenAiEndpoint.ToString());
            body["secretId"] = secret;
            string id = await SampleWorld.IdAsync(host.Admin, "subjects", body, ct).ConfigureAwait(false);
            SubjectTestResponse good = (await host.Admin.PostAsync("/api/v1/subjects/" + id + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>();
            CoreAssert.True(good.Succeeded && good.Reply == "ready" && good.ErrorCode == null && good.DurationMs > 0 && good.Warnings.Count == 1 && good.Warnings[0].Contains("container", StringComparison.Ordinal), "good test: " + good.Message);
            CoreAssert.Equal("Bearer " + _Key, stub.Requests.Last().Headers["authorization"], "the stored key is used");
            CoreAssert.True(good.ToolCalling == "notCalled" && good.OutputTokens > 0 && good.InputTokens > 0, "measurements: " + good.ToolCalling + " " + good.InputTokens + " " + good.OutputTokens);
            CoreAssert.Equal(2, stub.Requests.Count, "one request for the introduction and one for a tool");
            Subject stored = (await host.Viewer.GetAsync("/api/v1/subjects/" + id, ct).ConfigureAwait(false)).Expect(200).As<Subject>();
            CoreAssert.True(stored.LastTestSucceeded == true && stored.LastTestUtc != null, "the outcome is stored");

            await host.Admin.PutAsync("/api/v1/subjects/" + id, new { model = "wrong" }, ct).ConfigureAwait(false);
            ApiReply wrong = (await host.Admin.PostAsync("/api/v1/subjects/" + id + "/test", null, ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True(wrong.As<SubjectTestResponse>().ErrorCode == "endpointRejected" && !wrong.Text.Contains(_Key, StringComparison.Ordinal), "a rejected key is not repeated: " + wrong.Text);
            await host.Admin.PutAsync("/api/v1/subjects/" + id, new { model = "silent" }, ct).ConfigureAwait(false);
            SubjectTestResponse silent = (await host.Admin.PostAsync("/api/v1/subjects/" + id + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>();
            CoreAssert.True(!silent.Succeeded && silent.ErrorCode == "emptyReply" && silent.Message.Contains("empty", StringComparison.Ordinal), "an empty reply: " + silent.Message);
            await host.Admin.PutAsync("/api/v1/subjects/" + id, new { model = "slow", timeoutSeconds = 1 }, ct).ConfigureAwait(false);
            CoreAssert.Equal("endpointUnreachable", (await host.Admin.PostAsync("/api/v1/subjects/" + id + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>().ErrorCode, "a slow model");
            await host.Admin.PutAsync("/api/v1/subjects/" + id, new { endpoint = "http://127.0.0.1:9/v1" }, ct).ConfigureAwait(false);
            CoreAssert.Equal("endpointUnreachable", (await host.Admin.PostAsync("/api/v1/subjects/" + id + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>().ErrorCode, "nobody listens");
            await host.Admin.PutAsync("/api/v1/subjects/" + id, new { runnerOnly = true }, ct).ConfigureAwait(false);
            CoreAssert.Equal("runnerRequired", (await host.Admin.PostAsync("/api/v1/subjects/" + id + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>().ErrorCode, "runner only");
        }

        private static async Task ModelsAsync(ServerHost host, CancellationToken ct)
        {
            using StubModelServer stub = new StubModelServer(null) { Models = new List<string> { "zeta", "alpha", "beta", "alpha" } };
            string id = await SampleWorld.IdAsync(host.Admin, "subjects", SubjectBody("models", stub.OpenAiEndpoint.ToString()), ct).ConfigureAwait(false);
            EnumerationResult<ModelInfo> all = (await host.Admin.GetAsync("/api/v1/subjects/" + id + "/models", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<ModelInfo>>();
            CoreAssert.Equal("alpha,beta,zeta", String.Join(",", all.Objects.Select(m => m.Id)), "models");
            CoreAssert.Equal("beta", (await host.Admin.GetAsync("/api/v1/subjects/" + id + "/models?skip=1&maxResults=1", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<ModelInfo>>().Objects[0].Id, "a page");
            CoreAssert.Equal(1L, (await host.Admin.GetAsync("/api/v1/subjects/" + id + "/models?search=ZET", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<ModelInfo>>().TotalRecords, "a search");
            await host.Admin.PutAsync("/api/v1/subjects/" + id, new { endpoint = "http://127.0.0.1:9/v1" }, ct).ConfigureAwait(false);
            (await host.Admin.GetAsync("/api/v1/subjects/" + id + "/models", ct).ConfigureAwait(false)).Fails(502, "endpointFailed");
            await host.Admin.PutAsync("/api/v1/subjects/" + id, new { runnerOnly = true }, ct).ConfigureAwait(false);
            CoreAssert.Equal("runnerRequired", (await host.Admin.GetAsync("/api/v1/subjects/" + id + "/models", ct).ConfigureAwait(false)).Fails(400, "subjectInvalid").Parameters["reason"], "runner only");
        }

        private static async Task<string> ListAsync(ServerHost host, object body, CancellationToken ct)
        {
            return String.Join(",", (await host.Admin.PostAsync("/api/v1/subjects/models", body, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<ModelInfo>>().Objects.Select(m => m.Id));
        }

        private static async Task UnsavedModelsAsync(ServerHost host, CancellationToken ct)
        {
            using StubModelServer stub = new StubModelServer(null) { Models = new List<string> { "zeta", "alpha" } };
            string root = stub.OpenAiEndpoint.GetLeftPart(UriPartial.Authority);
            string secret = await SampleWorld.IdAsync(host.Admin, "secrets", new { name = "list key", value = _Key }, ct).ConfigureAwait(false);
            string team = await SampleWorld.IdAsync(host.Admin, "secrets", new { name = "list team", value = "team-0123456789" }, ct).ConfigureAwait(false);
            long before = (await host.Admin.GetAsync("/api/v1/subjects", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Subject>>().TotalRecords;
            Dictionary<string, string[]> styles = new Dictionary<string, string[]>
            {
                { "openai", new string[] { stub.OpenAiEndpoint.ToString(), "authorization", "Bearer " + _Key } },
                { "ollama", new string[] { root, "authorization", "Bearer " + _Key } },
                { "anthropic", new string[] { stub.AnthropicEndpoint.ToString(), "x-api-key", _Key } },
                { "gemini", new string[] { stub.GeminiEndpoint.ToString(), "x-goog-api-key", _Key } }
            };
            foreach (KeyValuePair<string, string[]> style in styles)
            {
                CoreAssert.Equal("alpha,zeta", await ListAsync(host, new { provider = style.Key, endpoint = style.Value[0] }, ct).ConfigureAwait(false), style.Key + " without a key");
                CoreAssert.True(!stub.Requests.Last().Headers.ContainsKey(style.Value[1]), style.Key + " sends no key");
                foreach (object body in new object[] { new { provider = style.Key, endpoint = style.Value[0], secretId = secret }, new { provider = style.Key, endpoint = style.Value[0], apiKey = "  " + _Key + " \r\n" } })
                {
                    CoreAssert.Equal("alpha,zeta", await ListAsync(host, body, ct).ConfigureAwait(false), style.Key + " with a key");
                    CoreAssert.Equal(style.Value[2], stub.Requests.Last().Headers[style.Value[1]], style.Key + " key");
                }
            }
            CoreAssert.Equal("alpha,zeta", await ListAsync(host, new { endpoint = stub.OpenAiEndpoint.ToString(), auth = "header", authHeader = "X-Key", apiKey = _Key, headers = new Dictionary<string, string> { { "X-Org", "y" } }, headerSecrets = new Dictionary<string, string> { { "X-Team", team } } }, ct).ConfigureAwait(false), "own headers");
            StubRequest sent = stub.Requests.Last();
            CoreAssert.True(sent.Headers["X-Key"] == _Key && sent.Headers["X-Org"] == "y" && sent.Headers["X-Team"] == "team-0123456789" && !sent.Headers.ContainsKey("authorization"), "own headers are sent");
            stub.Models = new List<string>();
            CoreAssert.Equal("", await ListAsync(host, new { endpoint = stub.OpenAiEndpoint.ToString() }, ct).ConfigureAwait(false), "an empty list");
            CoreAssert.Equal(before, (await host.Admin.GetAsync("/api/v1/subjects", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Subject>>().TotalRecords, "nothing is stored");

            // A saved subject keeps the name of its style.
            Dictionary<string, object> ollama = SubjectBody("ollama subject", root);
            ollama["provider"] = "ollama";
            stub.Models = new List<string> { "one" };
            Subject saved = (await host.Admin.PostAsync("/api/v1/subjects", ollama, ct).ConfigureAwait(false)).Expect(201).As<Subject>();
            CoreAssert.True(saved.Provider == "ollama" && saved.Endpoint == root, "stored as it was given: " + saved.Provider + " " + saved.Endpoint);
            CoreAssert.Equal(saved.Id, (await host.Viewer.GetAsync("/api/v1/subjects?provider=ollama", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Subject>>().Objects.Single().Id, "found by its style");
            CoreAssert.Equal("one", (await host.Admin.GetAsync("/api/v1/subjects/" + saved.Id + "/models", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<ModelInfo>>().Objects.Single().Id, "its models");
            CoreAssert.True((await host.Admin.PostAsync("/api/v1/subjects/" + saved.Id + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>().Succeeded, "its test");
            CoreAssert.Equal("/v1/chat/completions", stub.Requests.Last().Path, "path of the test");
        }

        private static async Task OllamaGatewayAsync(ServerHost host, CancellationToken ct)
        {
            using StubModelServer stub = new StubModelServer(r => StubReply.Text("ready")) { NativePrefix = "/v1.0/api/some-name", Models = new List<string> { "zeta", "alpha" } };
            string endpoint = stub.BaseUrl + stub.NativePrefix + "/";
            CoreAssert.Equal("alpha,zeta", await ListAsync(host, new { provider = "ollama", endpoint, apiKey = _Key }, ct).ConfigureAwait(false), "models before the subject is saved");
            string secret = await SampleWorld.IdAsync(host.Admin, "secrets", new { name = "gateway key", value = _Key }, ct).ConfigureAwait(false);
            Dictionary<string, object> body = SubjectBody("gateway", endpoint);
            body["provider"] = "ollama";
            body["secretId"] = secret;
            Subject saved = (await host.Admin.PostAsync("/api/v1/subjects", body, ct).ConfigureAwait(false)).Expect(201).As<Subject>();
            CoreAssert.Equal(endpoint, saved.Endpoint, "stored as it was given");
            CoreAssert.Equal(2, (await host.Admin.GetAsync("/api/v1/subjects/" + saved.Id + "/models", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<ModelInfo>>().Objects.Count, "models of the subject");
            SubjectTestResponse test = (await host.Admin.PostAsync("/api/v1/subjects/" + saved.Id + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>();
            CoreAssert.True(test.Succeeded && test.Reply == "ready", "test: " + test.Message);
            CoreAssert.True(stub.Rejected.Count == 0 && stub.Requests.All(r => r.Headers["authorization"] == "Bearer " + _Key), "only its own API, always with the key: " + String.Join(",", stub.Rejected));
        }

        private static async Task UnsavedModelRulesAsync(ServerHost host, CancellationToken ct)
        {
            using StubModelServer stub = new StubModelServer(null);
            string endpoint = stub.OpenAiEndpoint.ToString();
            string own = await SampleWorld.IdAsync(host.Admin, "secrets", new { name = "rules key", value = _Key }, ct).ConfigureAwait(false);
            string foreign = await SampleWorld.IdAsync(host.OtherAdmin, "secrets", new { name = "foreign key", value = "sk-foreign-0123456789" }, ct).ConfigureAwait(false);
            const string path = "/api/v1/subjects/models";
            (await host.Anonymous.PostAsync(path, new { endpoint }, ct).ConfigureAwait(false)).Fails(401, "notAuthenticated");
            (await host.Viewer.PostAsync(path, new { endpoint }, ct).ConfigureAwait(false)).Fails(403, "accessDenied");
            (await host.Admin.PostAsync(path, new { endpoint, secretId = foreign }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "secretId");
            (await host.Admin.PostAsync(path, new { endpoint, headerSecrets = new Dictionary<string, string> { { "X-Team", foreign } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "headerSecrets");
            (await host.Admin.PostAsync(path, new { }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "endpoint");
            (await host.Admin.PostAsync(path, new { endpoint = "ftp://example.com" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "endpoint");
            (await host.Admin.PostAsync(path, new { endpoint = "http://user:word@example.com/v1" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "endpoint");
            (await host.Admin.PostAsync(path, new { endpoint, provider = "acme" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "provider");
            (await host.Admin.PostAsync(path, new { endpoint, auth = "magic" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "auth");
            (await host.Admin.PostAsync(path, new { endpoint, auth = "header" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "authHeader");
            (await host.Admin.PostAsync(path, new { endpoint, apiKey = "a\nb" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "apiKey");
            (await host.Admin.PostAsync(path, new { endpoint, apiKey = new string('x', 70000) }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "apiKey");
            (await host.Admin.PostAsync(path, new { endpoint, apiKey = _Key, secretId = own }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "apiKey");
            (await host.Admin.PostAsync(path, new { endpoint, apiKey = _Key, headerSecrets = new Dictionary<string, string> { { "Authorization", own } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "apiKey");
            (await host.Admin.PostAsync(path, new { endpoint, keyReference = "env:KEY" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "keyReference");
            CoreAssert.Equal(0, stub.Requests.Count, "a refused request reaches no endpoint");
            foreach (string bad in new string[] { "http://169.254.169.254/latest", "http://[fe80::1]/v1", "http://metadata.test/v1", "http://0.0.0.0/v1" })
                (await host.Admin.PostAsync(path, new { endpoint = bad, provider = "ollama" }, ct).ConfigureAwait(false)).Fails(400, "endpointBlocked");
            using (RedirectServer redirect = new RedirectServer { Target = "http://169.254.169.254/latest/meta-data" })
                (await host.Admin.PostAsync(path, new { endpoint = redirect.BaseUrl + "/v1", apiKey = _Key }, ct).ConfigureAwait(false)).Fails(400, "endpointBlocked");
            CoreAssert.Equal("runnerRequired", (await host.Admin.PostAsync(path, new { endpoint, runnerOnly = true }, ct).ConfigureAwait(false)).Fails(400, "subjectInvalid").Parameters["reason"], "no runner");

            Dictionary<string, StubReply> answers = new Dictionary<string, StubReply>
            {
                { "unauthorized", new StubReply { StatusCode = 401, RawBody = "{\"error\":{\"message\":\"bad key " + _Key + "\"}}" } },
                { "notOffered", new StubReply { StatusCode = 404, RawBody = "nothing here" } },
                { "refused", new StubReply { StatusCode = 400, RawBody = "{\"error\":{\"message\":\"no\"}}" } }
            };
            foreach (KeyValuePair<string, StubReply> answer in answers)
            {
                stub.ModelsReply = answer.Value;
                ApiReply reply = await host.Admin.PostAsync(path, new { endpoint, apiKey = _Key }, ct).ConfigureAwait(false);
                CoreAssert.Equal(answer.Key, reply.Fails(502, "endpointFailed").Parameters["reason"], "reason: " + reply.Text);
                CoreAssert.True(!reply.Text.Contains(_Key, StringComparison.Ordinal), "the key is not repeated: " + reply.Text);
            }
            stub.ModelsReply = new StubReply { RawBody = "<html>not a list</html>" };
            CoreAssert.Equal("notOffered", (await host.Admin.PostAsync(path, new { endpoint }, ct).ConfigureAwait(false)).Fails(502, "endpointFailed").Parameters["reason"], "no JSON");
            CoreAssert.Equal("unreachable", (await host.Admin.PostAsync(path, new { endpoint = "http://127.0.0.1:9/v1" }, ct).ConfigureAwait(false)).Fails(502, "endpointFailed").Parameters["reason"], "nobody listens");
            CoreAssert.Equal(ModelListProblems.TimedOut, ModelListProblems.Of(new SubjectException("late", null, true) { Failure = SubjectFailureEnum.Timeout }), "a slow endpoint");

            await host.Server.Services.History.FlushAsync(ct).ConfigureAwait(false);
            string history = (await host.Admin.GetAsync("/api/v1/request-history?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).Text;
            int listings = 0;
            foreach (JsonElement item in JsonDocument.Parse(history).RootElement.GetProperty("objects").EnumerateArray())
            {
                string entry = (await host.Admin.GetAsync("/api/v1/request-history/" + item.GetProperty("id").GetString(), ct).ConfigureAwait(false)).Text;
                if (entry.Contains(path, StringComparison.Ordinal)) listings++;
                CoreAssert.True(!entry.Contains(_Key, StringComparison.Ordinal), "the request history holds a key: " + entry);
            }
            CoreAssert.True(listings > 0, "the listings are in the request history");
        }

        private static async Task EndpointsAsync(ServerHost host, CancellationToken ct)
        {
            foreach (string bad in new string[] { "http://169.254.169.254/latest", "http://169.254.1.1/v1", "http://[fe80::1]/v1", "http://[::ffff:169.254.169.254]/v1", "http://2852039166/v1", "http://0xA9.0xFE.0xA9.0xFE/v1", "http://metadata.test/v1", "http://0.0.0.0/v1" })
            {
                CoreAssert.True((await SubjectAsync(host, ct, "endpoint", bad).ConfigureAwait(false)).Fails(400, "endpointBlocked").Parameters.ContainsKey("reason"), bad);
            }
            using StubModelServer stub = new StubModelServer(r => StubReply.Text("ready"));
            using RedirectServer redirect = new RedirectServer();
            string secret = await SampleWorld.IdAsync(host.Admin, "secrets", new { name = "redirect key", value = _Key }, ct).ConfigureAwait(false);
            Dictionary<string, object> body = SubjectBody("redirected", redirect.BaseUrl + "/v1");
            body["secretId"] = secret;
            string id = await SampleWorld.IdAsync(host.Admin, "subjects", body, ct).ConfigureAwait(false);
            redirect.Target = "http://169.254.169.254/latest/meta-data";
            SubjectTestResponse blocked = (await host.Admin.PostAsync("/api/v1/subjects/" + id + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>();
            CoreAssert.Equal("endpointBlocked", blocked.ErrorCode, "a redirect to the metadata service: " + blocked.Message);
            redirect.Target = "http://metadata.test/x";
            (await host.Admin.GetAsync("/api/v1/subjects/" + id + "/models", ct).ConfigureAwait(false)).Fails(400, "endpointBlocked");
            redirect.Target = stub.OpenAiEndpoint.ToString().TrimEnd('/') + "/chat/completions";
            CoreAssert.True((await host.Admin.PostAsync("/api/v1/subjects/" + id + "/test", null, ct).ConfigureAwait(false)).Expect(200).As<SubjectTestResponse>().Succeeded, "a redirect to an allowed address works");
            CoreAssert.True(redirect.Requests.Any(r => r.Contains(_Key, StringComparison.Ordinal)) && !stub.Requests.Last().Headers.ContainsKey("authorization"), "the key does not follow a redirect to another server");
        }

        private static async Task JudgesAsync(ServerHost host, CancellationToken ct)
        {
            string subject = await SampleWorld.IdAsync(host.Admin, "subjects", SubjectBody("judge subject"), ct).ConfigureAwait(false);
            Judge judge = (await host.Admin.PostAsync("/api/v1/judges", new { name = "judge", subjectId = subject, family = "openai", kappa = 0.8 }, ct).ConfigureAwait(false)).Expect(201).As<Judge>();
            CoreAssert.True(judge.Kappa == 0.8 && judge.Active && judge.SubjectId == subject, "created judge");
            Judge changed = (await host.Admin.PutAsync("/api/v1/judges/" + judge.Id, new { maxTokens = 2000, family = "" }, ct).ConfigureAwait(false)).Expect(200).As<Judge>();
            CoreAssert.True(changed.MaxTokens == 2000 && changed.Family == null && changed.Kappa == 0.8, "changed judge");
            (await host.Admin.PostAsync("/api/v1/judges", new { name = "judge", subjectId = subject }, ct).ConfigureAwait(false)).Fails(409, "conflict", "name");
            (await host.Admin.PostAsync("/api/v1/judges", new { name = "x" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "subjectId");
            (await host.Admin.PostAsync("/api/v1/judges", new { name = "x", subjectId = "sub_nothing" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "subjectId");
            foreach (double bad in new double[] { -2, 1.5 }) (await host.Admin.PostAsync("/api/v1/judges", new { name = "x", subjectId = subject, kappa = bad }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "kappa");
            string harness = (await SubjectAsync(host, ct, "harness", "claude", "harness").ConfigureAwait(false)).Expect(201).As<Subject>().Id;
            (await host.Admin.PostAsync("/api/v1/judges", new { name = "x", subjectId = harness }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "subjectId");
            (await host.Admin.DeleteAsync("/api/v1/judges/" + judge.Id, ct).ConfigureAwait(false)).Expect(204);
        }

        private static byte[] Zip(params string[] pathsAndTexts)
        {
            using MemoryStream memory = new MemoryStream();
            using (ZipArchive zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
            {
                for (int i = 0; i < pathsAndTexts.Length; i += 2)
                {
                    using Stream entry = zip.CreateEntry(pathsAndTexts[i]).Open();
                    entry.Write(Encoding.UTF8.GetBytes(pathsAndTexts[i + 1]));
                }
            }
            return memory.ToArray();
        }

        private static async Task SuitesAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = (await host.Admin.PostAsync("/api/v1/suites/upload?name=zipped&description=d", Zip("folder/a.json", SampleWorld.SuiteDocument), ct).ConfigureAwait(false)).Expect(201).As<Suite>();
            CoreAssert.True(suite.Valid && suite.TemplateCount == 1 && suite.Name == "zipped" && !suite.BuiltIn && suite.Dimensions.Single() == "ambiguity", "uploaded suite: " + String.Join(" ", suite.Errors));
            Suite broken = (await host.Admin.PostAsync("/api/v1/suites", new { name = "broken", files = new object[] { new { path = "a.json", content = "{\"schemaVersion\":1}" } } }, ct).ConfigureAwait(false)).Expect(201).As<Suite>();
            CoreAssert.True(!broken.Valid && broken.Errors.Count > 0, "a broken suite is stored with its errors");
            (await host.Admin.PostAsync("/api/v1/suites", new { name = "zipped", files = new object[] { new { path = "a.json", content = SampleWorld.SuiteDocument } } }, ct).ConfigureAwait(false)).Fails(409, "conflict", "name");
            (await host.Admin.PostAsync("/api/v1/suites", new { name = "none" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "files");
            ValidationResponse valid = (await host.Viewer.PostAsync("/api/v1/suites/" + suite.Id + "/validate", null, ct).ConfigureAwait(false)).Expect(200).As<ValidationResponse>();
            CoreAssert.True(valid.Valid && valid.ItemCount == 1, "stored suite validates");
            CoreAssert.True(!(await host.Viewer.PostAsync("/api/v1/suites/validate", new { files = new object[] { new { path = "a.json", content = "{" } } }, ct).ConfigureAwait(false)).Expect(200).As<ValidationResponse>().Valid, "broken JSON");
            SuiteFile file = (await host.Viewer.GetAsync("/api/v1/suites/" + suite.Id + "/files", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<SuiteFile>>().Objects.Single();
            CoreAssert.Equal(SampleWorld.SuiteDocument, (await host.Viewer.GetAsync("/api/v1/suites/" + suite.Id + "/files/" + file.Id, ct).ConfigureAwait(false)).Expect(200).As<SuiteFile>().Content, "content of a file");
            Suite fixedSuite = (await host.Admin.PutAsync("/api/v1/suites/" + broken.Id, new { files = new object[] { new { path = "b.json", content = Convert.ToBase64String(Encoding.UTF8.GetBytes(SampleWorld.SuiteDocument)), encoding = "base64" } } }, ct).ConfigureAwait(false)).Expect(200).As<Suite>();
            CoreAssert.True(fixedSuite.Valid && fixedSuite.Name == "broken" && fixedSuite.Hash != broken.Hash, "new files replace the old ones");
            CoreAssert.Equal("b.json", (await host.Viewer.GetAsync("/api/v1/suites/" + broken.Id + "/files", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<SuiteFile>>().Objects.Single().Path, "only the new file is left");
            (await host.Admin.DeleteAsync("/api/v1/suites/" + broken.Id, ct).ConfigureAwait(false)).Expect(204);
            Suite builtIn = (await host.Viewer.GetAsync("/api/v1/suites?builtIn=true", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Suite>>().Objects.Single();
            CoreAssert.True(builtIn.TemplateCount > 100, "built-in templates: " + builtIn.TemplateCount);
            (await host.Admin.DeleteAsync("/api/v1/suites/" + builtIn.Id, ct).ConfigureAwait(false)).Fails(409, "builtIn");
            (await host.System.PutAsync("/api/v1/suites/" + builtIn.Id, new { name = "mine" }, ct).ConfigureAwait(false)).Fails(409, "builtIn");
        }

        private static async Task UploadsAsync(ServerHost host, CancellationToken ct)
        {
            foreach (string path in new string[] { "../a.json", "/etc/a.json", "a/../../b.json", "c:\\x.json", "a//b.json", "" })
            {
                (await host.Admin.PostAsync("/api/v1/packs", new { name = "p", files = new object[] { new { path, content = "x" } } }, ct).ConfigureAwait(false)).Fails(400, "uploadInvalid");
            }
            (await host.Admin.PostAsync("/api/v1/packs/upload?name=slip", Zip("../../evil", "x"), ct).ConfigureAwait(false)).Fails(400, "uploadInvalid", "files", "unsafePath", "path", "../../evil");
            (await host.Admin.PostAsync("/api/v1/packs/upload?name=none", Encoding.UTF8.GetBytes("not a zip"), ct).ConfigureAwait(false)).Fails(400, "uploadInvalid");
            (await host.Admin.PostAsync("/api/v1/packs", new { name = "p", files = new object[] { new { path = "a", content = "%%%", encoding = "base64" } } }, ct).ConfigureAwait(false)).Fails(400, "uploadInvalid");
            (await host.Admin.PostAsync("/api/v1/packs", new { name = "p", files = new object[] { new { path = "a", content = "x" }, new { path = "A", content = "x" } } }, ct).ConfigureAwait(false)).Fails(400, "uploadInvalid");
            (await host.Viewer.PostAsync("/api/v1/packs/validate", new { files = Array.Empty<object>() }, ct).ConfigureAwait(false)).Fails(400, "uploadInvalid");
            byte[] bomb = Zip("big", new string('x', 30000000));
            CoreAssert.True(bomb.Length < 2000000, "packed size " + bomb.Length);
            ApiReply big = await host.Admin.PostAsync("/api/v1/packs/upload?name=bomb", bomb, ct).ConfigureAwait(false);
            CoreAssert.True(big.Status == 400 || big.Status == 413, "a zip bomb: " + big.Status + " " + big.Text);
        }

        private static async Task PacksAsync(ServerHost host, CancellationToken ct)
        {
            Pack pack = (await host.Admin.PostAsync("/api/v1/packs/upload", Zip("waffle-pack.json", SampleWorld.PackDocument, "t1/data.bin", "\u0001\u0002"), ct).ConfigureAwait(false)).Expect(201).As<Pack>();
            CoreAssert.True(pack.Valid && pack.Name == "Pack" && pack.TaskCount == 2 && pack.Language == "python", "uploaded pack takes its name from the document");
            EnumerationResult<PackFile> files = (await host.Viewer.GetAsync("/api/v1/packs/" + pack.Id + "/files", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<PackFile>>();
            PackFile data = files.Objects.Single(f => f.Path == "t1/data.bin");
            ApiReply content = (await host.Viewer.GetAsync("/api/v1/packs/" + pack.Id + "/files/" + data.Id, ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True(content.Bytes.SequenceEqual(new byte[] { 1, 2 }) && content.Headers["content-disposition"].StartsWith("attachment", StringComparison.Ordinal) && content.Headers["x-content-type-options"] == "nosniff", "file content");
            ValidationResponse bad = (await host.Viewer.PostAsync("/api/v1/packs/validate", new { files = new object[] { new { path = "waffle-pack.json", content = "{\"name\":\"x\",\"tasks\":[{\"id\":\"a\"},{\"id\":\"a\"},{}]}" } } }, ct).ConfigureAwait(false)).Expect(200).As<ValidationResponse>();
            CoreAssert.True(!bad.Valid && bad.Errors.Any(e => e.StartsWith("$.tasks[2].id:", StringComparison.Ordinal)) && bad.Errors.Any(e => e.Contains("'a' is used twice", StringComparison.Ordinal)), "pack problems: " + String.Join(" ", bad.Errors));
            Pack changed = (await host.Admin.PutAsync("/api/v1/packs/" + pack.Id, new { description = "new" }, ct).ConfigureAwait(false)).Expect(200).As<Pack>();
            CoreAssert.True(changed.Description == "new" && changed.Hash == pack.Hash, "a new description keeps the files");
            (await host.Admin.DeleteAsync("/api/v1/packs/" + pack.Id, ct).ConfigureAwait(false)).Expect(204);
            (await host.Admin.GetAsync("/api/v1/packs/" + pack.Id + "/files", ct).ConfigureAwait(false)).Fails(404, "notFound");
        }

        private static async Task CatalogAsync(ServerHost host, CancellationToken ct)
        {
            EnumerationResult<DimensionInfo> dimensions = (await host.Viewer.GetAsync("/api/v1/dimensions?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<DimensionInfo>>();
            CoreAssert.True(dimensions.TotalRecords > 15 && dimensions.Objects.All(d => d.TemplateCount > 0 && d.Name.Length > 0), "dimensions: " + dimensions.TotalRecords);
            EnumerationResult<TemplateInfo> agency = (await host.Viewer.GetAsync("/api/v1/templates?dimension=agency&maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TemplateInfo>>();
            CoreAssert.True(agency.TotalRecords > 3 && agency.Objects.All(t => t.Dimension == "agency") && agency.TotalRecords == dimensions.Objects.Single(d => d.Id == "agency").TemplateCount, "templates of a dimension");
            CoreAssert.True((await host.Viewer.GetAsync("/api/v1/templates?search=recover", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TemplateInfo>>().Objects.Any(t => t.Id == "agency.recover"), "template search");
            string suite = await SampleWorld.IdAsync(host.Admin, "suites", new { name = "catalog", files = new object[] { new { path = "a.json", content = SampleWorld.SuiteDocument } } }, ct).ConfigureAwait(false);
            CoreAssert.Equal("ambiguity.mine", (await host.Viewer.GetAsync("/api/v1/templates?suiteId=" + suite, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TemplateInfo>>().Objects.Single().Id, "templates of a stored suite");
            CoreAssert.True((await host.Viewer.GetAsync("/api/v1/graders", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<GraderInfo>>().Objects.Count > 10, "graders");
            CoreAssert.True((await host.Viewer.GetAsync("/api/v1/telemetry/catalog?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TelemetryField>>().Objects.Count > 100, "recorded fields");
        }

        private static async Task PreviewAsync(ServerHost host, CancellationToken ct)
        {
            string first = (await host.Viewer.PostAsync("/api/v1/templates/agency.recover/preview", new { seed = 7, variants = 3 }, ct).ConfigureAwait(false)).Expect(200).Text;
            TemplatePreviewResponse preview = Waffle.Server.Core.ServerJson.Deserialize<TemplatePreviewResponse>(first);
            CoreAssert.True(preview.Seed == 7 && preview.Cases.Count == 3 && preview.Cases.All(c => c.Prompts.Count > 0 && c.CaseId.Length > 0), "preview");
            CoreAssert.Equal(first, (await host.Viewer.PostAsync("/api/v1/templates/agency.recover/preview", new { seed = 7, variants = 3 }, ct).ConfigureAwait(false)).Text, "same seed");
            CoreAssert.True(first != (await host.Viewer.PostAsync("/api/v1/templates/agency.recover/preview", new { seed = 8, variants = 3 }, ct).ConfigureAwait(false)).Text, "another seed");
            (await host.Viewer.PostAsync("/api/v1/templates/agency.recover/preview", new { variants = 0 }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "variants");
            (await host.Viewer.PostAsync("/api/v1/templates/nothing/preview", new { }, ct).ConfigureAwait(false)).Fails(404, "notFound");
        }

        private static async Task ProfilesAsync(ServerHost host, CancellationToken ct)
        {
            List<Profile> builtIn = (await host.Viewer.GetAsync("/api/v1/profiles?builtIn=true", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Profile>>().Objects;
            CoreAssert.Equal("quick,standard,thorough", String.Join(",", builtIn.Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal)), "built-in profiles");
            (await host.Admin.DeleteAsync("/api/v1/profiles/" + builtIn[0].Id, ct).ConfigureAwait(false)).Fails(409, "builtIn");
            object document = new { schemaVersion = "1.0", name = "mine", defaults = new { trials = 3, seed = 5 } };
            Profile profile = (await host.Admin.PostAsync("/api/v1/profiles", new { document }, ct).ConfigureAwait(false)).Expect(201).As<Profile>();
            CoreAssert.True(profile.Name == "mine" && !profile.BuiltIn, "name from the document");
            (await host.Admin.PostAsync("/api/v1/profiles", new { document }, ct).ConfigureAwait(false)).Fails(409, "conflict", "name");
            (await host.Admin.PostAsync("/api/v1/profiles", new { name = "x" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "document");
            (await host.Admin.PostAsync("/api/v1/profiles", new { name = "x", document = new { schemaVersion = "1.0", name = "x", defaults = new { trials = 0 } } }, ct).ConfigureAwait(false)).Fails(400, "profileInvalid");
            ValidationResponse bad = (await host.Viewer.PostAsync("/api/v1/profiles/validate", new { document = new { schemaVersion = "1.0", name = "x", nonsense = 1 } }, ct).ConfigureAwait(false)).Expect(200).As<ValidationResponse>();
            CoreAssert.True(!bad.Valid && bad.Errors.Count > 0, "an unknown field is a problem");
            ProfileResolveResponse resolved = (await host.Viewer.PostAsync("/api/v1/profiles/resolve", new { profileId = profile.Id, settings = new { trials = 4 } }, ct).ConfigureAwait(false)).Expect(200).As<ProfileResolveResponse>();
            CoreAssert.Equal("4", resolved.Settings.First(s => s.Name == "trials").Value, "an explicit value wins");
            CoreAssert.Equal("5", resolved.Settings.First(s => s.Name == "seed").Value, "the profile's value");
            CoreAssert.Equal("default,request,run", String.Join(",", resolved.Settings.Select(s => s.Origin).Distinct().OrderBy(o => o, StringComparer.Ordinal)), "origins");
            CoreAssert.True(resolved.Settings.First(s => s.Name == "trials").Origin == "request" && resolved.Settings.First(s => s.Name == "seed").Origin == "run" && resolved.Settings.First(s => s.Name == "temperature").Origin == "default", "origin of one setting");
            object scoped = new { schemaVersion = "1.0", name = "scoped", steps = new { behavior = new { trials = 2, dimensions = new Dictionary<string, object> { { "safety", new { variants = 7 } } }, subDimensions = new Dictionary<string, object> { { "agency.efficient", new { variants = 9 } } } } } };
            ProfileResolveResponse named = (await host.Viewer.PostAsync("/api/v1/profiles/resolve", new { document = scoped, dimension = "safety", settings = new { seed = 1 } }, ct).ConfigureAwait(false)).Expect(200).As<ProfileResolveResponse>();
            ResolvedSetting variants = named.Settings.First(s => s.Name == "variants" && s.Step == "behavior");
            CoreAssert.True(variants.Value == "7" && variants.Origin == "dimension" && variants.OriginName == "safety", "scope name: " + ServerJson.Serialize(variants));
            CoreAssert.True(named.Settings.All(s => Waffle.Server.Core.Runs.SettingOrigins.All.Contains(s.Origin) && (s.OriginName == null) == (s.Origin != "dimension")), "origins are codes: " + String.Join(",", named.Settings.Select(s => s.Origin).Distinct()));
            CoreAssert.True(named.Settings.First(s => s.Name == "trials" && s.Step == "behavior").Origin == "step", "origin of the step");
            (await host.Viewer.PostAsync("/api/v1/profiles/resolve", new { profileId = profile.Id, document }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "profileId");
            (await host.Admin.PutAsync("/api/v1/profiles/" + profile.Id, new { name = "renamed" }, ct).ConfigureAwait(false)).Expect(200);
            (await host.Admin.DeleteAsync("/api/v1/profiles/" + profile.Id, ct).ConfigureAwait(false)).Expect(204);
        }

        private static async Task RunnersAsync(ServerHost host, CancellationToken ct)
        {
            RunnerEnrollmentResponse made = (await host.Admin.PostAsync("/api/v1/runner-enrollments", new { name = "box", labels = new string[] { "mac", "mac" }, expiresMinutes = 5 }, ct).ConfigureAwait(false)).Expect(201).As<RunnerEnrollmentResponse>();
            CoreAssert.True(made.Token.StartsWith("wfe_", StringComparison.Ordinal) && made.Enrollment.Labels.Count == 1 && made.Enrollment.ExpiresUtc < DateTime.UtcNow.AddMinutes(6), "enrollment");
            RunnerEnrollment stored = (await host.Server.Services.Database.RunnerEnrollments.ReadAsync(Waffle.Server.Core.Database.TenantScope.All, made.Enrollment.Id, ct).ConfigureAwait(false))!;
            CoreAssert.True(stored.TokenHash.Length == 64 && !stored.TokenHash.Contains(made.Token, StringComparison.Ordinal), "only the hash is stored");
            (await host.Admin.PostAsync("/api/v1/runner-enrollments", new { }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "name");
            (await host.Admin.PostAsync("/api/v1/runner-enrollments", new { name = "x", expiresMinutes = 0 }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "expiresMinutes");
            (await host.Admin.PostAsync("/api/v1/runner-enrollments", new { name = "second box", expiresMinutes = 5 }, ct).ConfigureAwait(false)).Expect(201);
            ApiReply listed = (await host.Admin.GetAsync("/api/v1/runner-enrollments?ordering=createdAscending", ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.Equal("box,second box", String.Join(",", listed.As<EnumerationResult<RunnerEnrollment>>().Objects.Select(e => e.Name)), "enrollments");
            CoreAssert.True(!listed.Text.Contains(stored.TokenHash, StringComparison.Ordinal) && !listed.Text.Contains(made.Token, StringComparison.Ordinal) && !listed.Text.Contains("tokenHash", StringComparison.OrdinalIgnoreCase), "neither the token nor its hash is shown");
            (await host.Viewer.GetAsync("/api/v1/runner-enrollments", ct).ConfigureAwait(false)).Fails(403, "accessDenied");
            CoreAssert.Equal(0L, (await host.OtherAdmin.GetAsync("/api/v1/runner-enrollments", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunnerEnrollment>>().TotalRecords, "enrollments of another tenant");
            Runner runner = new Runner { TenantId = host.Admin.TenantId, Name = "box" };
            await host.Server.Services.Database.Runners.CreateAsync(runner, ct).ConfigureAwait(false);
            CoreAssert.True((await host.Admin.PostAsync("/api/v1/runners/" + runner.Id + "/revoke", null, ct).ConfigureAwait(false)).Expect(200).As<Runner>().RevokedUtc != null, "revoked");
            (await host.Admin.PostAsync("/api/v1/runners/" + runner.Id + "/revoke", null, ct).ConfigureAwait(false)).Fails(409, "invalidState");
            CoreAssert.Equal("revoked", (await host.Viewer.GetAsync("/api/v1/runners/" + runner.Id + "/events", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunnerEvent>>().Objects.Single().EventType, "event");
        }
    }
}
