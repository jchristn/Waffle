namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// One of everything in the first tenant, so that a test can go through every route.
    /// </summary>
    public sealed class SampleWorld
    {
        /// <summary>Pack document that needs a file in the folder t1.</summary>
        public const string PackDocument = "{\"schemaVersion\":\"1.0\",\"id\":\"p\",\"name\":\"Pack\",\"version\":1,\"domain\":\"python\",\"fixture\":{\"path\":\"t1\"},\"tasks\":[{\"id\":\"t1\",\"title\":\"One\",\"prompt\":\"Do it.\",\"grader\":{\"type\":\"command\",\"commands\":[{\"executable\":\"true\"}]}},{\"id\":\"t2\",\"title\":\"Two\",\"prompt\":\"Do it again.\",\"grader\":{\"type\":\"command\",\"commands\":[{\"executable\":\"true\"}]}}]}";

        /// <summary>Suite document with a template of its own.</summary>
        public const string SuiteDocument = "{\"schemaVersion\":1,\"id\":\"mine\",\"version\":1,\"dimension\":\"ambiguity\",\"description\":\"Mine.\",\"templates\":[{\"id\":\"ambiguity.mine\",\"subDimension\":\"ambiguity.clear\",\"kind\":\"control\",\"description\":\"A clear request.\",\"requires\":[],\"generator\":\"ambiguity.clear\"}]}";

        /// <summary>Id of a record by the first segment of its route, such as <c>runs</c>.</summary>
        public Dictionary<string, string> Ids { get; } = new Dictionary<string, string>();

        /// <summary>Second id of a route by its first segment.</summary>
        public Dictionary<string, string> FileIds { get; } = new Dictionary<string, string>();

        /// <summary>When everything was there. Records from before no longer change and are all stored.</summary>
        public DateTime CreatedUtc { get; private set; } = DateTime.UtcNow;

        /// <summary>
        /// Create it.
        /// </summary>
        /// <param name="host">Server.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>World.</returns>
        public static async Task<SampleWorld> CreateAsync(ServerHost host, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(host);
            SampleWorld ret = new SampleWorld();
            ApiClient admin = host.Admin;
            ret.Ids["tenants"] = admin.TenantId;
            ret.Ids["users"] = host.Viewer.UserId;
            ret.Ids["credentials"] = (await admin.PostAsync("/api/v1/credentials", new { name = "world" }, token).ConfigureAwait(false)).Expect(201).Json.GetProperty("credential").GetProperty("id").GetString()!;
            for (int i = 2; i >= 0; i--)
            {
                ret.Ids["secrets"] = await IdAsync(admin, "secrets", new { name = "key " + i, value = "sk-world-" + i }, token).ConfigureAwait(false);
                ret.Ids["subjects"] = await IdAsync(admin, "subjects", new { name = "world subject " + i, access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m" + i, secretId = ret.Ids["secrets"] }, token).ConfigureAwait(false);
                ret.Ids["judges"] = await IdAsync(admin, "judges", new { name = "world judge " + i, subjectId = ret.Ids["subjects"] }, token).ConfigureAwait(false);
                ret.Ids["suites"] = await IdAsync(admin, "suites", new { name = "world suite " + i, files = new object[] { new { path = "a.json", content = SuiteDocument } } }, token).ConfigureAwait(false);
                ret.Ids["packs"] = await IdAsync(admin, "packs", new { name = "world pack " + i, files = new object[] { new { path = "waffle-pack.json", content = PackDocument }, new { path = "t1/task.md", content = "do" } } }, token).ConfigureAwait(false);
                ret.Ids["profiles"] = await IdAsync(admin, "profiles", new { name = "world profile " + i, document = new { schemaVersion = "1.0", name = "w", defaults = new { trials = 2 } } }, token).ConfigureAwait(false);
            }
            string shipped = (await admin.GetAsync("/api/v1/suites?builtIn=true", token).ConfigureAwait(false)).Expect(200).Json.GetProperty("objects")[0].GetProperty("id").GetString()!;
            foreach (string test in new string[] { "ambiguity.clear", "policy.deny" })
            {
                string testHash = (await admin.GetAsync("/api/v1/suites/" + shipped + "/tests/" + test, token).ConfigureAwait(false)).Expect(200).Json.GetProperty("testHash").GetString()!;
                (await admin.PutAsync("/api/v1/suites/" + shipped + "/tests/" + test + "/changes", new { testHash, description = "Changed for the sample world" }, token).ConfigureAwait(false)).Expect(200);
            }
            foreach (string kind in new string[] { "suites", "packs" })
            {
                ret.FileIds[kind] = (await admin.GetAsync("/api/v1/" + kind + "/" + ret.Ids[kind] + "/files", token).ConfigureAwait(false)).Expect(200).Json.GetProperty("objects")[0].GetProperty("id").GetString()!;
            }
            string worse = (await ImportAsync(admin, await TestReports.WorseAsync().ConfigureAwait(false), "worse", token).ConfigureAwait(false)).RunId!;
            string run = (await ImportAsync(admin, await TestReports.GoodAsync().ConfigureAwait(false), "good", token).ConfigureAwait(false)).RunId!;
            ret.Ids["runs"] = run;
            Trial trial = (await admin.GetAsync("/api/v1/runs/" + run + "/trials", token).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Trial>>().Objects[0];
            ret.Ids["trials"] = trial.Id;
            ret.Ids["cases"] = trial.CaseId;
            for (int i = 0; i < 2; i++)
            {
                ret.Ids["baselines"] = await IdAsync(admin, "baselines", new { name = "world baseline " + i, runId = run }, token).ConfigureAwait(false);
                ret.Ids["comparisons"] = await IdAsync(admin, "comparisons", new { name = "world comparison " + i, baselineId = ret.Ids["baselines"], candidateRunId = worse }, token).ConfigureAwait(false);
            }
            Job export = (await admin.PostAsync("/api/v1/exports", new { runIds = new string[] { run } }, token).ConfigureAwait(false)).Expect(202).As<Job>();
            ret.Ids["exports"] = (await WaitJobAsync(admin, export.Id, token).ConfigureAwait(false)).Id;
            ret.Ids["jobs"] = export.Id;
            await ret.TraceAsync(host, trial, token).ConfigureAwait(false);
            ret.Ids["audit-events"] = (await admin.GetAsync("/api/v1/audit-events?maxResults=1", token).ConfigureAwait(false)).Expect(200).Json.GetProperty("objects")[0].GetProperty("id").GetString()!;
            await host.Server.Services.History.FlushAsync(token).ConfigureAwait(false);
            ret.Ids["request-history"] = (await admin.GetAsync("/api/v1/request-history?maxResults=1", token).ConfigureAwait(false)).Expect(200).Json.GetProperty("objects")[0].GetProperty("id").GetString()!;
            ret.CreatedUtc = DateTime.UtcNow;
            return ret;
        }

        /// <summary>
        /// Create a record and give its id.
        /// </summary>
        /// <param name="client">Client.</param>
        /// <param name="kind">First segment of the route.</param>
        /// <param name="body">Request.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Id.</returns>
        public static async Task<string> IdAsync(ApiClient client, string kind, object body, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(client);
            return (await client.PostAsync("/api/v1/" + kind, body, token).ConfigureAwait(false)).Expect(201).Json.GetProperty("id").GetString()!;
        }

        /// <summary>
        /// Import a report and wait for the end.
        /// </summary>
        /// <param name="client">Client.</param>
        /// <param name="report">Report.</param>
        /// <param name="name">Name of the run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Completed job.</returns>
        public static async Task<Job> ImportAsync(ApiClient client, byte[] report, string name, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(client);
            Job job = (await client.PostAsync("/api/v1/imports?name=" + Uri.EscapeDataString(name), report, token).ConfigureAwait(false)).Expect(202).As<Job>();
            return await WaitJobAsync(client, job.Id, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Wait until no run waits for its turn or is at work.
        /// </summary>
        /// <param name="client">Client of the tenant.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task WaitRunsAsync(ApiClient client, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(client);
            for (int i = 0; i < 2400; i++)
            {
                EnumerationResult<Run> runs = (await client.GetAsync("/api/v1/runs?maxResults=1000", token).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Run>>();
                if (!runs.EndOfResults) throw new InvalidOperationException("The tenant has more runs than this can check.");
                if (runs.Objects.All(r => r.State != RunStateEnum.Queued && !RunStates.Active.Contains(r.State))) return;
                await Task.Delay(50, token).ConfigureAwait(false);
            }
            throw new InvalidOperationException("The runs did not end.");
        }

        /// <summary>
        /// Wait until a job completed.
        /// </summary>
        /// <param name="client">Client.</param>
        /// <param name="id">Job.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Job.</returns>
        public static async Task<Job> WaitJobAsync(ApiClient client, string id, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(client);
            for (int i = 0; i < 2400; i++)
            {
                Job job = (await client.GetAsync("/api/v1/jobs/" + id, token).ConfigureAwait(false)).Expect(200).As<Job>();
                if (job.State == JobStateEnum.Completed) return job;
                if (job.State != JobStateEnum.Queued && job.State != JobStateEnum.Running) throw new InvalidOperationException("The job is " + job.State + ": " + job.ErrorCode + " " + job.ErrorMessage);
                await Task.Delay(50, token).ConfigureAwait(false);
            }
            throw new InvalidOperationException("The job did not end.");
        }

        private async Task TraceAsync(ServerHost host, Trial trial, CancellationToken token)
        {
            IDatabase db = host.Server.Services.Database;
            Dictionary<string, string> references = new Dictionary<string, string> { { "TenantId", trial.TenantId }, { "RunId", trial.RunId }, { "TrialId", trial.Id }, { "CaseId", trial.CaseId } };
            PayloadReference reference = (await db.PayloadReferences.EnumerateAsync(TenantScope.For(trial.TenantId), new PayloadReferenceFilter { MaxResults = 1 }, false, token).ConfigureAwait(false)).Objects[0];
            Ids["payloads"] = reference.PayloadId;
            for (int i = 1; i <= 3; i++)
            {
                Runner runner = new Runner { TenantId = trial.TenantId, Name = "runner " + i };
                await db.Runners.CreateAsync(runner, token).ConfigureAwait(false);
                Ids["runners"] = runner.Id;
                await db.RunPhases.CreateAsync(SampleRecords.Create<RunPhase>(references, i), token).ConfigureAwait(false);
                await db.RunEvents.CreateAsync(SampleRecords.Create<RunEvent>(references, i), token).ConfigureAwait(false);
                await db.JudgeVotes.CreateAsync(SampleRecords.Create<JudgeVote>(references, i), token).ConfigureAwait(false);
                await db.TaskResults.CreateAsync(SampleRecords.Create<TaskResult>(references, i), token).ConfigureAwait(false);
                await db.PerformanceSamples.CreateAsync(SampleRecords.Create<PerformanceSample>(references, i), token).ConfigureAwait(false);
                await db.PerformanceSummaries.CreateAsync(SampleRecords.Create<PerformanceSummary>(references, i), token).ConfigureAwait(false);
                references["RequestId"] = (await db.ModelRequests.CreateAsync(SampleRecords.Create<ModelRequest>(references, i), token).ConfigureAwait(false)).Id;
                Ids["requests"] = references["RequestId"];
                await db.RequestAttempts.CreateAsync(SampleRecords.Create<RequestAttempt>(references, i), token).ConfigureAwait(false);
                await db.WorkspaceCommands.CreateAsync(SampleRecords.Create<WorkspaceCommand>(references, i), token).ConfigureAwait(false);
                await db.FileChanges.CreateAsync(SampleRecords.Create<FileChange>(references, i), token).ConfigureAwait(false);
                await db.Trials.CreateAsync(new Trial { TenantId = trial.TenantId, RunId = trial.RunId, CaseId = trial.CaseId, CaseKey = trial.CaseKey, Template = trial.Template, Dimension = trial.Dimension, SubDimension = trial.SubDimension, TrialNumber = 90 + i, Position = 1000 + i, Status = "error", ErrorClass = "class" + i, Error = "private words of an error" }, token).ConfigureAwait(false);
                await db.HarnessEvents.CreateAsync(SampleRecords.Create<HarnessEvent>(references, i), token).ConfigureAwait(false);
            }
            foreach (string name in new string[] { "world one", "world two" }) await db.RunnerEnrollments.CreateAsync(new RunnerEnrollment { TenantId = trial.TenantId, Name = name, TokenHash = "sha256:" + name, ExpiresUtc = DateTime.UtcNow.AddHours(1) }, token).ConfigureAwait(false);
            await db.RunnerEvents.CreateAsync(new RunnerEvent { TenantId = trial.TenantId, RunnerId = Ids["runners"], EventType = "connected" }, token).ConfigureAwait(false);
            await db.RunnerEvents.CreateAsync(new RunnerEvent { TenantId = trial.TenantId, RunnerId = Ids["runners"], EventType = "disconnected" }, token).ConfigureAwait(false);
        }
    }
}
