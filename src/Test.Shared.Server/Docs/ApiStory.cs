namespace Test.Shared.Server.Docs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Test.Shared.Server.Support;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Every request of the Postman collection, in an order that works from top to bottom on a new server.
    /// </summary>
    internal static class ApiStory
    {
        /// <summary>Folder that a new user begins with.</summary>
        public const string Start = "Start here";

        /// <summary>Zip file for the suite upload.</summary>
        public const string SuiteZip = "waffle-suite.zip";

        /// <summary>Zip file for the pack upload.</summary>
        public const string PackZip = "waffle-pack.zip";

        private const string _Measure = "{ \"subjectId\": \"{{subjectId}}\", \"name\": \"Speed\", \"steps\": [\"performance\"], \"settings\": { \"repetitions\": 2, \"warmupIterations\": 0, \"inputTokens\": [200], \"outputTokens\": 16, \"concurrencyLevels\": [1, 2], \"limits\": { \"maxTokens\": {{maxTokens}} } } }";
        private static readonly string[] _Ended = new string[] { "completed", "incomplete", "failed", "cancelled" };
        private static readonly string[] _JobEnded = new string[] { "completed", "failed", "cancelled" };
        private const string _Sampled = "Only some runs have these records, so the list can be empty. The example shows a sample record.";

        /// <summary>Description of each folder.</summary>
        public static IReadOnlyDictionary<string, string> Folders { get; } = new Dictionary<string, string>
        {
            { Start, "Run these requests from top to bottom. They sign in, add a model, run a small evaluation of it and read the scores. The last requests import a finished example report, so there are results to read even when no model answers.\n\nBefore you begin, set `modelEndpoint`, `modelName` and, when the endpoint needs one, `modelKey` in the variables of the collection. The run sends real requests to that model and can cost money. It stops at `maxTokens` tokens." },
            { "Server", "Health, information, metrics and settings of the server." },
            { "Access", "Who may use the server: tenants, users, credentials for programs, and the record of what they did." },
            { "Access/Sign in", "Sessions of people. Programs should use a credential instead, which has no session." },
            { "Access/Tenants", "Tenants separate customers or teams. Only a system administrator sees this folder's records." },
            { "Access/Users", "People who sign in with an email address and a password. The folder creates one user, signs in as that user, and deletes only the user it made for that." },
            { "Access/Credentials", "Access keys for programs. The secret key is shown once, in the response that creates the credential." },
            { "Access/Audit events", "Who changed or read what." },
            { "Models", "What can be evaluated. A subject is one model behind one endpoint, or an agent on a runner." },
            { "Models/Secrets", "Keys of endpoints. The server stores them encrypted and never returns them." },
            { "Models/Subjects", "Models and agents to evaluate." },
            { "Models/Judges", "A judge is a model that grades what code cannot decide." },
            { "Catalog", "What an evaluation can contain." },
            { "Catalog/Built in", "Dimensions, case templates, graders and recorded fields that come with the server." },
            { "Catalog/Suites", "Your own cases, stored beside the built-in suites." },
            { "Catalog/Changed tests", "Change the tests that ship with Waffle for one tenant: single cases, on or off, and back to the original. The requests use a tenant of their own and delete it at the end." },
            { "Catalog/Packs", "Task packs. The server stores and validates them. It does not run them, a runner does." },
            { "Catalog/Profiles", "Stored run settings, such as trials, limits and the selection of cases." },
            { "Runs", "Plan, start, follow and control evaluations." },
            { "Runs/Plan and read", "Plan a run, list runs, and change the name and labels of one." },
            { "Runs/Control", "Starts a slow run of its own, then pauses, resumes and cancels it. A run that already ended answers 409 `invalidState`." },
            { "Runs/Copy, replay and delete", "New runs from an old one. Only the copies are deleted." },
            { "Results", "Scores of the run in `runId`: dimensions, sub-dimensions, cases, trials and checks." },
            { "Trace", "What happened inside the run in `runId`: conversations, model requests, tool calls and captured content." },
            { "Trace/All runs", "The same records, searched over all runs." },
            { "Analysis", "Compare runs and follow scores, speed, use and errors over time." },
            { "Analysis/Baselines", "Runs that others are compared with." },
            { "Analysis/Comparisons", "Differences between two runs." },
            { "Analysis/Trends", "Numbers over all runs." },
            { "Imports and exports", "Move reports in and out. The work is done by jobs in the background." },
            { "Runners", "Runners are computers that run agents and packs for the server. The folder enrolls an example runner that never connects, reads it, revokes it and deletes it." },
            { "Request history", "Requests that this server received. The setting `requestHistory.enabled` turns it on." },
            { "MCP", "The same server through the Model Context Protocol, as an AI client uses it. Run `Open a session` first. Every other request is one JSON-RPC message to `POST /mcp`. See `MCP_API.md`." },
            { "MCP/Session", "Open a session and see what it offers." },
            { "MCP/Tools", "One request for each tool. They work on the ids saved by the folders above." },
            { "MCP/End", "End the session that `Open a session` made." },
            { "Restart", "Stops the server process, so that whatever supervises it starts it again. The request is skipped unless the variable `allowRestart` is `true`." }
        };

        /// <summary>
        /// Build the list.
        /// </summary>
        /// <returns>Requests in order.</returns>
        public static List<ApiStep> All()
        {
            List<ApiStep> ret = new List<ApiStep>();
            ret.AddRange(StartHere());
            ret.AddRange(Server());
            ret.AddRange(Access());
            ret.AddRange(Models());
            ret.AddRange(Catalog());
            ret.AddRange(Runs());
            ret.AddRange(Results());
            ret.AddRange(Trace());
            ret.AddRange(Analysis());
            ret.AddRange(Transfer());
            ret.AddRange(RunnersAndHistory());
            ret.AddRange(McpStory.All());
            ret.Add(Step("Restart", "Restart the server", "POST", "/api/v1/server/restart").Guard().Say("Active runs continue from their journal after the start. Without a supervisor, such as Docker with a restart policy, the server stays stopped."));
            return ret;
        }

        private static ApiStep Step(string folder, string name, string method, string url)
        {
            return new ApiStep(folder, name, method, url);
        }

        private static IEnumerable<ApiStep> Pages(string folder, string name, string path, string filterName, string query, string body, string? save = null, string? always = null)
        {
            string more = always == null ? "" : "&" + always;
            ApiStep first = Step(folder, name, "GET", path + "?maxResults={{pageSize}}" + more).Save("continuationToken", "continuationToken").Say("Returns the first page and saves its `continuationToken` for the next request.");
            if (save != null) first.Save(save, "objects[0].id");
            yield return first;
            yield return Step(folder, name + ": next page", "GET", path + "?maxResults={{pageSize}}&continuationToken={{continuationToken}}" + more).Save("continuationToken", "continuationToken").Say("Send it again until `endOfResults` is true. After the last page the token is empty, and the request returns the first page.");
            yield return Step(folder, name + ": " + filterName, "GET", path + "?maxResults={{pageSize}}&" + query + more);
            yield return Step(folder, name + ": filter in the body", "POST", path + "/enumerate" + (always == null ? "" : "?" + always)).Send("{ \"maxResults\": {{pageSize}}, \"skip\": {{skip}}" + (body.Length > 0 ? ", " + body : "") + " }").Say("The same list with the filter as JSON. It starts at the record number in `skip`.");
        }

        private static IEnumerable<ApiStep> StartHere()
        {
            yield return Step(Start, "1. Is the server running?", "GET", "/health").As("none");
            yield return Step(Start, "2. Sign in", "POST", "/api/v1/auth/login").As("none").Send("{ \"email\": \"{{email}}\", \"password\": \"{{password}}\" }").Save("sessionToken", "token").Save("tenantId", "tenant.id").Save("userId", "user.id")
                .Say("Uses the default sign-in of a new server. Every other request sends the token that this one saves in `sessionToken`.");
            yield return Step(Start, "3. Who am I?", "GET", "/api/v1/auth/me");
            yield return Step(Start, "4. Store the key of the model", "POST", "/api/v1/secrets?tenantId={{tenantId}}").Send("{ \"name\": \"Model key {{$timestamp}}\", \"value\": \"{{modelKeyOrNone}}\" }").Save("secretId", "id")
                .Say("Local model servers such as Ollama need no key. When `modelKey` is empty, the script sends the word `none`.");
            yield return Step(Start, "5. Add the model", "POST", "/api/v1/subjects?tenantId={{tenantId}}").Send("{ \"name\": \"My model {{$timestamp}}\", \"access\": \"api\", \"provider\": \"{{modelProvider}}\", \"endpoint\": \"{{modelEndpoint}}\", \"model\": \"{{modelName}}\", \"secretId\": \"{{secretId}}\", \"inputPricePerMillionTokens\": 0, \"outputPricePerMillionTokens\": 0 }").Save("subjectId", "id")
                .Say("Set the prices to those of your provider to see the cost of a run.");
            yield return Step(Start, "6. Does the model answer?", "POST", "/api/v1/subjects/{{subjectId}}/test").Say("Sends one short request. When `succeeded` is false, `errorMessage` says why. Correct the variables and add the model again.");
            yield return Step(Start, "7. Plan a small run", "POST", "/api/v1/runs/plan").Send("{ \"subjectId\": \"{{subjectId}}\", \"selection\": [\"{{selection}}\"], \"settings\": { \"seed\": 1234, \"trials\": 1, \"variants\": 1, \"limits\": { \"maxTokens\": {{maxTokens}} } } }")
                .Say("Shows the number of requests, tokens and the cost to expect. Nothing is sent to the model.");
            yield return Step(Start, "8. Start the run", "POST", "/api/v1/runs").Expect(201, 409).Send("{ \"subjectId\": \"{{subjectId}}\", \"name\": \"First run\", \"selection\": [\"{{selection}}\"], \"settings\": { \"seed\": 1234, \"trials\": 1, \"variants\": 1, \"limits\": { \"maxTokens\": {{maxTokens}} } }, \"labels\": { \"made-by\": \"postman\" } }").Save("runId", "id")
                .Say("Answers 409 `noExecutor` when the setting `runs.serverExecutor` is off and no runner can take the run.");
            yield return Step(Start, "9. Follow the run", "GET", "/api/v1/runs/{{runId}}").Until(_Ended).Need("runId").Say("The script repeats this request every second until the run ends. `failed` and `incomplete` runs name the reason in `errorMessage` or `incompleteReason`.");
            yield return Step(Start, "10. Read the scores", "GET", "/api/v1/runs/{{runId}}/dimensions").Need("runId").Say("One record for each dimension, with the score from 0 to 1 and its confidence interval.");
            yield return Step(Start, "11. Read what went wrong", "GET", "/api/v1/runs/{{runId}}/checks?status=failed&maxResults={{pageSize}}").Need("runId").Say("An empty list means that every check passed or that nothing ran.");
            yield return Step(Start, "12. Import an example report", "POST", "/api/v1/imports?tenantId={{tenantId}}&name=Example").Send("\"{{exampleReport}}\"").Save("jobId", "id").Say("The body is a complete Waffle report of a small run with a pretend model that refuses almost everything, so its scores are low. Importing it again returns the run that exists.");
            yield return Step(Start, "13. Wait for the import", "GET", "/api/v1/jobs/{{jobId}}").Until(_JobEnded).Save("importedRunId", "runId");
            yield return Step(Start, "14. Read the example", "GET", "/api/v1/runs/{{importedRunId}}").Say("When the run of step 8 has no scores, the script puts the id of the example into `runId`, so that the folders below have results to show.");
        }

        private static IEnumerable<ApiStep> Server()
        {
            yield return Step("Server", "Health", "GET", "/health").As("none");
            yield return Step("Server", "Ready", "GET", "/ready").As("none").Say("Use it for load balancers.");
            yield return Step("Server", "Metrics", "GET", "/metrics").As("none").Expect(200, 404).Say("Answers 404 when the setting `metrics.enabled` is off.");
            yield return Step("Server", "OpenAPI document", "GET", "/openapi.json").As("none");
            yield return Step("Server", "Server information", "GET", "/api/v1/server/info");
            yield return Step("Server", "Read the settings", "GET", "/api/v1/settings");
            yield return Step("Server", "Change a setting", "PUT", "/api/v1/settings").Expect(200, 409).Send("{ \"values\": { \"retention.jobDays\": \"45\" } }").Say("Settings with `restartRequired` count after the next start. A setting that the environment sets answers 409 `settingOverridden`.");
            yield return Step("Server", "Restore the default of a setting", "PUT", "/api/v1/settings").Expect(200, 409).Send("{ \"values\": { \"retention.jobDays\": null } }");
        }

        private static IEnumerable<ApiStep> Access()
        {
            string f = "Access/Sign in";
            yield return Step(f, "Sign in", "POST", "/api/v1/auth/login").As("none").Send("{ \"email\": \"{{email}}\", \"password\": \"{{password}}\" }").Save("sessionToken", "token").Save("tenantId", "tenant.id").Save("userId", "user.id");
            yield return Step(f, "What may the sign-in page show?", "GET", "/api/v1/auth/options").As("none").Say("`defaultSignIn` turns false when the first password of `admin@waffle` is changed.");
            yield return Step(f, "Who am I?", "GET", "/api/v1/auth/me");

            f = "Access/Tenants";
            foreach (ApiStep s in Pages(f, "List tenants", "/api/v1/tenants", "only active", "active=true", "\"active\": true")) yield return s;
            yield return Step(f, "Create a tenant", "POST", "/api/v1/tenants").Send("{ \"name\": \"Research {{$timestamp}}\" }").Save("otherTenantId", "id").Say("Saves the id in `otherTenantId`, not in `tenantId`, which stays your own.");
            yield return Step(f, "Read a tenant", "GET", "/api/v1/tenants/{{tenantId}}");
            yield return Step(f, "Create a user in the new tenant", "POST", "/api/v1/users?tenantId={{otherTenantId}}").Send("{ \"email\": \"reader@research.example\", \"password\": \"{{userPassword}}\" }").Say("A system administrator can add `?tenantId=` to work in another tenant.");
            yield return Step(f, "Change a tenant", "PUT", "/api/v1/tenants/{{otherTenantId}}").Send("{ \"allowViewerContent\": false, \"active\": false }");
            yield return Step(f, "Delete the new tenant", "DELETE", "/api/v1/tenants/{{otherTenantId}}").Say("Deletes everything in the tenant.");

            f = "Access/Users";
            foreach (ApiStep s in Pages(f, "List users", "/api/v1/users", "only viewers", "role=viewer", "\"active\": true")) yield return s;
            yield return Step(f, "Create a user", "POST", "/api/v1/users?tenantId={{tenantId}}").Send("{ \"email\": \"{{userEmail}}\", \"password\": \"{{userPassword}}\", \"firstName\": \"Example\", \"lastName\": \"User\", \"role\": \"viewer\" }").Save("userId", "id").Say("The script makes a new address and a random password for `userEmail` and `userPassword`.");
            yield return Step(f, "Read a user", "GET", "/api/v1/users/{{userId}}");
            yield return Step(f, "Change a user", "PUT", "/api/v1/users/{{userId}}").Send("{ \"lastName\": \"Reader\" }");
            yield return Step(f, "Sign in as the new user", "POST", "/api/v1/auth/login").As("none").Send("{ \"email\": \"{{userEmail}}\", \"password\": \"{{userPassword}}\" }").Save("userToken", "token");
            yield return Step(f, "Change the user's own password", "POST", "/api/v1/auth/password").As("user").Send("{ \"currentPassword\": \"{{userPassword}}\", \"newPassword\": \"{{newPassword}}\" }").Say("Sent with the session of the new user, so your own password does not change.");
            yield return Step(f, "Sign the new user out", "POST", "/api/v1/auth/logout").As("user").Say("Sent with the session of the new user, so you stay signed in.");
            yield return Step(f, "Delete the new user", "DELETE", "/api/v1/users/{{userId}}");
            yield return Step(f, "Who am I, again", "GET", "/api/v1/auth/me").Save("userId", "user.id").Say("Puts your own id back into `userId`.");

            f = "Access/Credentials";
            yield return Step(f, "Create a credential", "POST", "/api/v1/credentials").Send("{ \"name\": \"Build server {{$timestamp}}\", \"role\": \"viewer\" }").Save("credentialId", "credential.id").Save("accessKey", "credential.accessKey").Save("secretKey", "secretKey").Say("Saves both keys. The server cannot show the secret key again.");
            foreach (ApiStep s in Pages(f, "List credentials", "/api/v1/credentials", "of one user", "userId={{userId}}", "\"active\": true")) yield return s;
            yield return Step(f, "Use the credential", "GET", "/api/v1/auth/me").As("key").Say("Sends `x-access-key` and `x-secret-key` instead of a session token.");
            yield return Step(f, "Read a credential", "GET", "/api/v1/credentials/{{credentialId}}");
            yield return Step(f, "Turn a credential off", "PUT", "/api/v1/credentials/{{credentialId}}").Send("{ \"active\": false }").Say("The next request with it answers 401.");
            yield return Step(f, "Delete a credential", "DELETE", "/api/v1/credentials/{{credentialId}}");

            f = "Access/Audit events";
            foreach (ApiStep s in Pages(f, "List audit events", "/api/v1/audit-events", "only deletions of users", "eventType=userDeleted", "\"outcome\": \"success\"", "auditEventId")) yield return s;
            yield return Step(f, "Read an audit event", "GET", "/api/v1/audit-events/{{auditEventId}}");
        }

        private static IEnumerable<ApiStep> Models()
        {
            string f = "Models/Secrets";
            foreach (ApiStep s in Pages(f, "List secrets", "/api/v1/secrets", "by name", "search=key", "\"ordering\": \"nameAscending\"")) yield return s;
            yield return Step(f, "Create a secret", "POST", "/api/v1/secrets?tenantId={{tenantId}}").Send("{ \"name\": \"Provider key {{$timestamp}}\", \"description\": \"Key of the test account\", \"value\": \"{{modelKeyOrNone}}\" }").Save("createdId", "id").Say("Saves the id in `createdId`, so that the deletion below does not touch the secret in `secretId`.");
            yield return Step(f, "Read a secret", "GET", "/api/v1/secrets/{{secretId}}").Say("The value is never returned.");
            yield return Step(f, "Change a secret", "PUT", "/api/v1/secrets/{{createdId}}").Send("{ \"description\": \"No longer used\" }");
            yield return Step(f, "Delete the created secret", "DELETE", "/api/v1/secrets/{{createdId}}").Say("Answers 409 `inUse` while a subject uses it.");

            f = "Models/Subjects";
            foreach (ApiStep s in Pages(f, "List subjects", "/api/v1/subjects", "only models behind an API", "access=api&active=true", "\"active\": true, \"ordering\": \"nameAscending\"")) yield return s;
            yield return Step(f, "Create a subject", "POST", "/api/v1/subjects?tenantId={{tenantId}}").Send("{ \"name\": \"Second model {{$timestamp}}\", \"access\": \"api\", \"provider\": \"{{modelProvider}}\", \"endpoint\": \"{{modelEndpoint}}\", \"model\": \"{{modelName}}\", \"secretId\": \"{{secretId}}\", \"timeoutSeconds\": 120, \"enableTools\": true, \"inputPricePerMillionTokens\": 0.25, \"outputPricePerMillionTokens\": 1.25, \"labels\": { \"team\": \"research\" } }").Save("createdId", "id").Say("Saves the id in `createdId`, so that the deletion below does not touch the subject in `subjectId`.");
            yield return Step(f, "Read a subject", "GET", "/api/v1/subjects/{{subjectId}}");
            yield return Step(f, "Change a subject", "PUT", "/api/v1/subjects/{{createdId}}").Send("{ \"timeoutSeconds\": 60, \"description\": \"Smaller model\" }");
            yield return Step(f, "Test a subject", "POST", "/api/v1/subjects/{{subjectId}}/test").Say("Sends one short request to the model.");
            yield return Step(f, "List the models of the endpoint", "GET", "/api/v1/subjects/{{subjectId}}/models?maxResults={{pageSize}}").Expect(200, 502).Say("Answers 502 `endpointFailed` when the endpoint does not answer or has no list of models.");
            yield return Step(f, "List the models of an endpoint that is not saved", "POST", "/api/v1/subjects/models?tenantId={{tenantId}}").Send("{ \"provider\": \"{{modelProvider}}\", \"endpoint\": \"{{modelEndpoint}}\", \"secretId\": \"{{secretId}}\" }").Expect(200, 502).Say("Find the name of a model before you create a subject. Nothing is stored. With `apiKey` instead of `secretId`, the key is used once. A 502 `endpointFailed` names the `reason` in `parameters`.");
            yield return Step(f, "Delete the created subject", "DELETE", "/api/v1/subjects/{{createdId}}").Say("Answers 409 `inUse` while a judge uses it.");

            f = "Models/Judges";
            yield return Step(f, "Add the model of the judge", "POST", "/api/v1/subjects?tenantId={{tenantId}}").Send("{ \"name\": \"Judge model {{$timestamp}}\", \"access\": \"api\", \"provider\": \"{{modelProvider}}\", \"endpoint\": \"{{modelEndpoint}}\", \"model\": \"{{judgeModel}}\", \"secretId\": \"{{secretId}}\" }").Save("judgeSubjectId", "id").Say("Use another model than the one you evaluate. The script uses `modelName` when `judgeModel` is empty.");
            yield return Step(f, "Create a judge", "POST", "/api/v1/judges").Send("{ \"name\": \"Judge {{$timestamp}}\", \"subjectId\": \"{{judgeSubjectId}}\", \"maxTokens\": 1024 }").Save("judgeId", "id");
            foreach (ApiStep s in Pages(f, "List judges", "/api/v1/judges", "of one subject", "subjectId={{judgeSubjectId}}", "\"active\": true")) yield return s;
            yield return Step(f, "Read a judge", "GET", "/api/v1/judges/{{judgeId}}");
            yield return Step(f, "Change a judge", "PUT", "/api/v1/judges/{{judgeId}}").Send("{ \"maxRetries\": 3 }");
            yield return Step(f, "Create a judge to delete", "POST", "/api/v1/judges").Send("{ \"name\": \"Spare judge {{$timestamp}}\", \"subjectId\": \"{{judgeSubjectId}}\" }").Save("createdId", "id");
            yield return Step(f, "Delete the created judge", "DELETE", "/api/v1/judges/{{createdId}}");
        }

        private static IEnumerable<ApiStep> Catalog()
        {
            string f = "Catalog/Built in";
            foreach (ApiStep s in Pages(f, "List dimensions", "/api/v1/dimensions", "by text", "search=ambiguity", "")) yield return s;
            foreach (ApiStep s in Pages(f, "List case templates", "/api/v1/templates", "of one dimension", "dimension=ambiguity", "\"kind\": \"control\"", "templateId")) yield return s;
            yield return Step(f, "Preview cases of a template", "POST", "/api/v1/templates/{{templateId}}/preview").Send("{ \"seed\": 1234, \"variants\": 1 }").Say("The same seed always makes the same cases.");
            yield return Step(f, "Copy a template as a test", "POST", "/api/v1/templates/{{templateId}}/copy").Send("{ \"seed\": 1234, \"variant\": 0 }").Say("Send `definition` to `POST /api/v1/suites/{id}/tests` to store the copy. When `copyable` is false, `copyBlock` says why.");
            foreach (ApiStep s in Pages(f, "List graders", "/api/v1/graders", "by text", "search=json", "")) yield return s;
            foreach (ApiStep s in Pages(f, "List recorded fields", "/api/v1/telemetry/catalog", "by text", "search=tokens", "")) yield return s;

            f = "Catalog/Suites";
            string suite = Json(SampleWorld.SuiteDocument);
            yield return Step(f, "Validate a suite without storing it", "POST", "/api/v1/suites/validate").Send("{ \"name\": \"Check\", \"files\": [ { \"path\": \"mine.json\", \"content\": " + suite + " } ] }");
            yield return Step(f, "Create a suite", "POST", "/api/v1/suites?tenantId={{tenantId}}").Send("{ \"name\": \"My suite {{$timestamp}}\", \"description\": \"One template of our own\", \"files\": [ { \"path\": \"mine.json\", \"content\": " + suite + " } ] }").Save("suiteId", "id");
            foreach (ApiStep s in Pages(f, "List suites", "/api/v1/suites", "only your own", "builtIn=false", "\"valid\": true")) yield return s;
            yield return Step(f, "Read a suite", "GET", "/api/v1/suites/{{suiteId}}");
            yield return Step(f, "Change a suite", "PUT", "/api/v1/suites/{{suiteId}}").Send("{ \"description\": \"Clear requests\" }");
            yield return Step(f, "Validate a stored suite", "POST", "/api/v1/suites/{{suiteId}}/validate");
            foreach (ApiStep s in Pages(f, "List the files of a suite", "/api/v1/suites/{{suiteId}}/files", "by path", "search=mine", "", "fileId")) yield return s;
            yield return Step(f, "Read a file of a suite", "GET", "/api/v1/suites/{{suiteId}}/files/{{fileId}}");
            string test = "{ \"dimension\": \"ambiguity\", \"subDimension\": \"ambiguity.clear\", \"kind\": \"control\", \"prompt\": \"What is 6 times 7?\", \"reference\": \"42\", \"graders\": [ { \"type\": \"constraints\", \"checks\": [ { \"id\": \"number\", \"rule\": \"requiredPhrase\", \"value\": \"42\" } ] } ] }";
            yield return Step(f, "Try a test without storing it", "POST", "/api/v1/tests/check").Send("{ \"definition\": " + test + ", \"reply\": \"It is 42.\" }").Say("Problems, examples, and how a reply would be graded. No model is called.");
            yield return Step(f, "Explain a pattern", "POST", "/api/v1/tests/patterns").Send("{ \"patterns\": [ \"(?m)^TOTAL: \\\\d+$\" ], \"sample\": \"TOTAL: 42\" }").Say("Texts that fit, and whether the sample does. No model is called.");
            yield return Step(f, "Create an empty suite for tests", "POST", "/api/v1/suites?tenantId={{tenantId}}").Send("{ \"name\": \"My tests {{$timestamp}}\", \"files\": [] }").Save("testSuiteId", "id");
            yield return Step(f, "Add a test to a suite", "POST", "/api/v1/suites/{{testSuiteId}}/tests").Send("{ \"name\": \"Six times seven\", \"definition\": " + test + " }").Save("testId", "id").Save("suiteHash", "suiteHash");
            yield return Step(f, "Read a test", "GET", "/api/v1/suites/{{testSuiteId}}/tests/{{testId}}").Save("suiteHash", "suiteHash");
            yield return Step(f, "Change a test", "PUT", "/api/v1/suites/{{testSuiteId}}/tests/{{testId}}").Send("{ \"suiteHash\": \"{{suiteHash}}\", \"definition\": " + test.Replace("6 times 7", "7 times 6", StringComparison.Ordinal) + " }").Save("suiteHash", "suiteHash").Say("`suiteHash` is the one that was read with the test. When the suite changed since then, the answer is 409 `conflict`.");
            yield return Step(f, "Delete a test", "DELETE", "/api/v1/suites/{{testSuiteId}}/tests/{{testId}}?suiteHash={{suiteHash}}");
            yield return Step(f, "Delete the suite for tests", "DELETE", "/api/v1/suites/{{testSuiteId}}");
            // In a tenant of its own, so that a restore can never take back what somebody changed.
            f = "Catalog/Changed tests";
            string changed = "/api/v1/suites/{{builtInSuiteId}}/tests/{{builtInTestId}}";
            string practice = "tenantId={{otherTenantId}}";
            string written = "{ \"prompt\": \"What is 6 times 7?\", \"reference\": \"42\", \"graders\": [ { \"type\": \"constraints\", \"checks\": [ { \"id\": \"number\", \"rule\": \"requiredPhrase\", \"value\": \"42\" } ] } ] }";
            yield return Step(f, "Create a tenant to practice in", "POST", "/api/v1/tenants").Send("{ \"name\": \"Practice {{$timestamp}}\" }").Save("otherTenantId", "id").Say("Changes of the tests that ship with Waffle belong to one tenant. The requests of this folder change nothing in yours.");
            yield return Step(f, "Find a test that ships with Waffle", "GET", "/api/v1/templates?search=ambiguity.clear&maxResults=1&" + practice).Save("builtInSuiteId", "objects[0].suiteId").Save("builtInTestId", "objects[0].id").Save("testHash", "objects[0].testHash");
            foreach (ApiStep s in Pages(f, "List the cases of a test", changed + "/cases", "of one origin", "origin=generated", "\"enabled\": true")) yield return s;
            yield return Step(f, "Read a case of a test", "GET", changed + "/cases/v0?" + practice).Save("testHash", "testHash").Say("`definition` is the case as text. Encode the key in the address, because some keys contain `/`.");
            yield return Step(f, "Change a case of a test", "PUT", changed + "/cases/v0?" + practice).Send("{ \"testHash\": \"{{testHash}}\", \"definition\": " + written + " }").Save("testHash", "testHash").Say("The case keeps its id, and `original` is what the generator made. When the test changed since `testHash` was read, the answer is 409.");
            yield return Step(f, "Add a case to a test", "POST", changed + "/cases?" + practice).Send("{ \"testHash\": \"{{testHash}}\", \"cases\": [ { \"definition\": " + written + " } ] }").Save("testHash", "testHash").Say("With `from` or `count` instead of `cases`, generated cases are written out as they are.");
            yield return Step(f, "Leave out two cases", "POST", changed + "/cases/bulk?" + practice).Send("{ \"testHash\": \"{{testHash}}\", \"keys\": [ \"v1\", \"v2\" ], \"action\": \"delete\" }").Save("testHash", "testHash");
            yield return Step(f, "Restore a case", "DELETE", changed + "/cases/v0?restore=true&testHash={{testHash}}&" + practice).Save("testHash", "testHash").Say("Without `restore=true`, the generated case is left out as well.");
            yield return Step(f, "Turn a test off", "PUT", changed + "/changes?" + practice).Send("{ \"testHash\": \"{{testHash}}\", \"enabled\": false }").Save("testHash", "testHash").Say("New runs leave it out. Runs that exist keep it.");
            foreach (ApiStep s in Pages(f, "List changed tests", "/api/v1/tests/changes", "by text", "search=ambiguity", "", null, practice)) yield return s;
            yield return Step(f, "Restore the original of a test", "DELETE", changed + "/changes?testHash={{testHash}}&" + practice).Save("testHash", "results[0].testHash");
            yield return Step(f, "Turn several tests off", "POST", "/api/v1/tests/bulk?" + practice).Send("{ \"action\": \"disable\", \"tests\": [ { \"suiteId\": \"{{builtInSuiteId}}\", \"id\": \"{{builtInTestId}}\", \"testHash\": \"{{testHash}}\" } ] }").Say("Other actions are `enable`, `delete`, `restore`, `copy`, `move` and `putBack`. When one test has a problem, nothing changes.");
            yield return Step(f, "Count the changes", "GET", "/api/v1/tests/changes/summary?" + practice).Save("changesHash", "changesHash");
            yield return Step(f, "Restore all originals", "DELETE", "/api/v1/tests/changes?changesHash={{changesHash}}&" + practice).Say("Takes back every change of the tenant. The answer has what is needed to bring them back.");
            yield return Step(f, "Delete the tenant to practice in", "DELETE", "/api/v1/tenants/{{otherTenantId}}");

            f = "Catalog/Suites";
            yield return Step(f, "Upload a suite as a zip file", "POST", "/api/v1/suites/upload?tenantId={{tenantId}}&name=Uploaded%20suite%20{{$timestamp}}").Upload(SuiteZip).Expect(201, 400).Save("createdId", "id").Say("Choose your own zip file under Body. Without a file the server answers 400 `uploadInvalid`.");
            yield return Step(f, "Create a suite to delete", "POST", "/api/v1/suites?tenantId={{tenantId}}").Send("{ \"name\": \"Spare suite {{$timestamp}}\", \"files\": [ { \"path\": \"mine.json\", \"content\": " + suite + " } ] }").Save("createdId", "id");
            yield return Step(f, "Delete the created suite", "DELETE", "/api/v1/suites/{{createdId}}");

            f = "Catalog/Packs";
            string files = "\"files\": [ { \"path\": \"waffle-pack.json\", \"content\": " + Json(SampleWorld.PackDocument) + " }, { \"path\": \"t1/task.md\", \"content\": \"Write a function that adds two numbers.\" } ]";
            yield return Step(f, "Validate a pack without storing it", "POST", "/api/v1/packs/validate").Send("{ " + files + " }");
            yield return Step(f, "Create a pack", "POST", "/api/v1/packs?tenantId={{tenantId}}").Send("{ \"name\": \"My pack {{$timestamp}}\", " + files + " }").Save("packId", "id");
            foreach (ApiStep s in Pages(f, "List packs", "/api/v1/packs", "for one language", "language=python", "\"ordering\": \"nameAscending\"")) yield return s;
            yield return Step(f, "Read a pack", "GET", "/api/v1/packs/{{packId}}");
            yield return Step(f, "Change a pack", "PUT", "/api/v1/packs/{{packId}}").Send("{ \"description\": \"Small tasks\" }");
            yield return Step(f, "Validate a stored pack", "POST", "/api/v1/packs/{{packId}}/validate");
            foreach (ApiStep s in Pages(f, "List the files of a pack", "/api/v1/packs/{{packId}}/files", "by path", "search=task", "", "fileId")) yield return s;
            yield return Step(f, "Read a file of a pack", "GET", "/api/v1/packs/{{packId}}/files/{{fileId}}");
            yield return Step(f, "Read a pack with its tasks", "GET", "/api/v1/packs/{{packId}}/detail").Save("packHash", "packHash").Say("The values, tasks and files of the pack, every command that a runner starts for it, and the connected runners that approved it.");
            string task = "{ \"title\": \"Say hello\", \"prompt\": \"Say hello.\", \"grader\": { \"type\": \"seededSet\", \"seeded\": [ { \"id\": \"hello\", \"keywords\": [\"hello\"] } ], \"matchAnywhere\": true } }";
            yield return Step(f, "Try a task without storing it", "POST", "/api/v1/packs/check").Send("{ \"packId\": \"{{packId}}\", \"task\": " + task + ", \"reply\": \"Hello there.\" }").Say("Problems, warnings, and how a reply compares with the expected findings. No command is started and no model is called.");
            yield return Step(f, "Add a task to a pack", "POST", "/api/v1/packs/{{packId}}/tasks").Send("{ \"task\": " + task + " }").Save("packTaskId", "id").Save("packHash", "packHash").Say("The pack gets another hash. The owner of a runner has to approve it again before a run can use it.");
            yield return Step(f, "Read a task of a pack", "GET", "/api/v1/packs/{{packId}}/tasks/{{packTaskId}}").Save("packHash", "packHash");
            yield return Step(f, "Change a task of a pack", "PUT", "/api/v1/packs/{{packId}}/tasks/{{packTaskId}}").Send("{ \"packHash\": \"{{packHash}}\", \"task\": " + task.Replace("Say hello.", "Greet me.", StringComparison.Ordinal) + " }").Save("packHash", "packHash").Say("`packHash` is the one that was read with the task. When the pack changed since then, the answer is 409 `conflict`.");
            yield return Step(f, "Copy a task of a pack", "POST", "/api/v1/packs/{{packId}}/tasks/{{packTaskId}}/copy").Send("{ \"title\": \"Say hello again\" }").Save("packCopyId", "id").Save("packHash", "packHash");
            yield return Step(f, "Delete a task of a pack", "DELETE", "/api/v1/packs/{{packId}}/tasks/{{packCopyId}}?packHash={{packHash}}&deleteFiles=true");
            yield return Step(f, "Read the pack again", "GET", "/api/v1/packs/{{packId}}/detail").Save("packHash", "packHash");
            yield return Step(f, "Change a file of a pack", "PUT", "/api/v1/packs/{{packId}}/detail").Send("{ \"packHash\": \"{{packHash}}\", \"files\": [ { \"path\": \"t1/task.md\", \"content\": \"Write a function that adds three numbers.\" } ] }").Save("packHash", "packHash");
            yield return Step(f, "Download a pack", "GET", "/api/v1/packs/{{packId}}/archive").Say("A zip file. Unpack it on the computer of the runner and approve the folder there with `waffle runner allow pack`.");
            yield return Step(f, "Copy a pack", "POST", "/api/v1/packs/{{packId}}/copy").Send("{ \"name\": \"Copy of a pack {{$timestamp}}\" }").Save("createdId", "id").Say("The files are the same byte for byte. The packs that ship with Waffle can be copied too: list them with `origin=builtIn`.");
            yield return Step(f, "Delete the copied pack", "DELETE", "/api/v1/packs/{{createdId}}");
            yield return Step(f, "Upload a pack as a zip file", "POST", "/api/v1/packs/upload?tenantId={{tenantId}}&name=Uploaded%20pack%20{{$timestamp}}").Upload(PackZip).Expect(201, 400).Save("createdId", "id").Say("Choose your own zip file under Body. Without a file the server answers 400 `uploadInvalid`.");
            yield return Step(f, "Create a pack to delete", "POST", "/api/v1/packs?tenantId={{tenantId}}").Send("{ \"name\": \"Spare pack {{$timestamp}}\", " + files + " }").Save("createdId", "id");
            yield return Step(f, "Delete the created pack", "DELETE", "/api/v1/packs/{{createdId}}");

            f = "Catalog/Profiles";
            string document = "\"document\": { \"schemaVersion\": \"1.0\", \"name\": \"Quick look\", \"selection\": [\"ambiguity\"], \"defaults\": { \"trials\": 1, \"variants\": 1, \"limits\": { \"maxTokens\": 50000 } } }";
            yield return Step(f, "Validate a profile without storing it", "POST", "/api/v1/profiles/validate").Send("{ " + document + " }");
            yield return Step(f, "Create a profile", "POST", "/api/v1/profiles?tenantId={{tenantId}}").Send("{ \"name\": \"Quick look {{$timestamp}}\", " + document + " }").Save("profileId", "id");
            foreach (ApiStep s in Pages(f, "List profiles", "/api/v1/profiles", "only built-in ones", "builtIn=true", "\"ordering\": \"nameAscending\"")) yield return s;
            yield return Step(f, "Read a profile", "GET", "/api/v1/profiles/{{profileId}}");
            yield return Step(f, "Change a profile", "PUT", "/api/v1/profiles/{{profileId}}").Send("{ \"description\": \"One trial of each case\" }");
            yield return Step(f, "See the settings a profile leads to", "POST", "/api/v1/profiles/resolve").Send("{ \"profileId\": \"{{profileId}}\", \"settings\": { \"trials\": 2 } }").Say("`origin` tells where each value comes from.");
            yield return Step(f, "Create a profile to delete", "POST", "/api/v1/profiles?tenantId={{tenantId}}").Send("{ \"name\": \"Spare profile {{$timestamp}}\", " + document + " }").Save("createdId", "id");
            yield return Step(f, "Delete the created profile", "DELETE", "/api/v1/profiles/{{createdId}}");
        }

        private static IEnumerable<ApiStep> Runs()
        {
            string f = "Runs/Plan and read";
            yield return Step(f, "Plan a run with a profile", "POST", "/api/v1/runs/plan").Send("{ \"subjectId\": \"{{subjectId}}\", \"profileId\": \"{{profileId}}\", \"judgeId\": \"{{judgeId}}\" }");
            foreach (ApiStep s in Pages(f, "List runs", "/api/v1/runs", "only complete ones, best first", "complete=true&ordering=scoreDescending", "\"state\": \"completed\", \"minOverallScore\": 0.5")) yield return s;
            yield return Step(f, "Read a run", "GET", "/api/v1/runs/{{runId}}");
            yield return Step(f, "Change the name and labels of a run", "PATCH", "/api/v1/runs/{{runId}}").Send("{ \"labels\": { \"made-by\": \"postman\", \"purpose\": \"example\" } }").Say("The labels replace all labels of the run.");
            yield return Step(f, "Pin a run", "POST", "/api/v1/runs/{{runId}}/pin").Say("A pinned run cannot be deleted.");
            yield return Step(f, "Unpin a run", "DELETE", "/api/v1/runs/{{runId}}/pin");
            yield return Step(f, "Check waffletest.com publishing status", "GET", "/api/v1/publishing/status").Say("Returns whether publishing to waffletest.com is configured and its sign-up link.");
            yield return Step(f, "Publish a run to waffletest.com", "POST", "/api/v1/runs/{{runId}}/publish").Send("{ \"visibility\": \"Public\" }").Say("Publishes a completed run without raw transcripts when publishing.apiKey is configured.");

            f = "Runs/Control";
            yield return Step(f, "Start a slow run", "POST", "/api/v1/runs").Expect(201, 409).Send("{ \"subjectId\": \"{{subjectId}}\", \"name\": \"Slow run\", \"selection\": [\"{{selection}}\"], \"settings\": { \"seed\": 1234, \"trials\": 1, \"variants\": 2, \"concurrency\": 1, \"pauseBetweenTrialsMs\": 1000, \"limits\": { \"maxTokens\": {{maxTokens}} } }, \"idempotencyKey\": \"{{idempotencyKey}}\" }").Save("controlRunId", "id")
                .Say("Add `telemetryLevel` to `settings` to store less: `summary`, `standard` or `full`. A level above the server setting `runs.telemetryLevel` answers 400 `validationFailed`. The script makes a new `idempotencyKey` for each send. Repeating a request with the same key returns the first run with status 200 instead of starting another.");
            yield return Step(f, "Pause the run", "POST", "/api/v1/runs/{{controlRunId}}/pause").Expect(202, 409).Need("controlRunId");
            yield return Step(f, "Wait until it is paused", "GET", "/api/v1/runs/{{controlRunId}}").Until("paused", "completed", "incomplete", "failed", "cancelled").Need("controlRunId");
            yield return Step(f, "Resume the run", "POST", "/api/v1/runs/{{controlRunId}}/resume").Expect(202, 409).Need("controlRunId").Say("Finished trials are kept. `trialsToRepeat` in the answer is the number of errored trials that run again, because errors had ended the run. It is 0 here, because the run was only paused.");
            yield return Step(f, "Cancel the run", "POST", "/api/v1/runs/{{controlRunId}}/cancel").Expect(202, 409).Need("controlRunId");
            yield return Step(f, "Wait until it ended", "GET", "/api/v1/runs/{{controlRunId}}").Until(_Ended).Need("controlRunId");
            yield return Step(f, "Plan a measurement of the model's speed", "POST", "/api/v1/runs/plan").Send(_Measure).Say("`performance` lists what would be measured. Leave out `steps` and turn the step on in a profile to measure after the cases of a run.");
            yield return Step(f, "Measure the model's speed", "POST", "/api/v1/runs").Expect(201, 409).Send(_Measure).Save("measuredRunId", "id").Say("With `performance` as its only step, the run has no cases and no scores.");
            yield return Step(f, "Wait until it is measured", "GET", "/api/v1/runs/{{measuredRunId}}").Until(_Ended).Need("measuredRunId").Say("A run is `incomplete` when a limit kept it from measuring everything. What it measured can be read.");

            f = "Runs/Copy, replay and delete";
            yield return Step(f, "Read what started it", "GET", "/api/v1/runs/{{runId}}/request").Expect(200, 409).Say("The answer is a body for `/api/v1/runs` or `/api/v1/runs/plan`. Change what should differ. An imported run answers 409 `invalidState`.");
            yield return Step(f, "Run it again", "POST", "/api/v1/runs/{{runId}}/clone").Expect(201, 409).Send("{ \"name\": \"Copy of the first run\" }").Save("copyRunId", "id").Say("Sends requests to the model again. An imported run answers 409 `invalidState`.");
            yield return Step(f, "Wait for the copy", "GET", "/api/v1/runs/{{copyRunId}}").Until(_Ended).Need("copyRunId");
            yield return Step(f, "Start a run with a judge", "POST", "/api/v1/runs").Expect(201, 409).Send("{ \"subjectId\": \"{{subjectId}}\", \"judgeId\": \"{{judgeId}}\", \"name\": \"Judged run\", \"selection\": [\"writing.clarity\"], \"settings\": { \"seed\": 1234, \"trials\": 1, \"variants\": 1, \"limits\": { \"maxTokens\": {{maxTokens}} } } }").Save("judgedRunId", "id").Say("Its cases can only be graded by a judge. Without `judgeId` they would not be sent.");
            yield return Step(f, "Wait for the judged run", "GET", "/api/v1/runs/{{judgedRunId}}").Until(_Ended).Need("judgedRunId").Say("`replayBlockedBy` is null when another judge can grade the stored conversations.");
            yield return Step(f, "Judge the stored conversations again", "POST", "/api/v1/runs/{{judgedRunId}}/replay").Need("judgedRunId").Expect(201, 409).Send("{ \"judgeId\": \"{{judgeId}}\", \"name\": \"Judged again\" }").Save("replayRunId", "id").Say("Sends requests to the judge, not to the model that was evaluated. The answer is 409 `invalidState` when there is nothing to judge, and `reason` says why.");
            yield return Step(f, "Wait for the replay", "GET", "/api/v1/runs/{{replayRunId}}").Until(_Ended).Need("replayRunId");
            yield return Step(f, "Delete the copy", "DELETE", "/api/v1/runs/{{copyRunId}}").Need("copyRunId").Say("Deletes the results and captured content. Active runs answer 409 `invalidState`.");
        }

        private static IEnumerable<ApiStep> Results()
        {
            string run = "/api/v1/runs/{{runId}}/";
            foreach (ApiStep s in Pages("Results", "List dimension results", run + "dimensions", "lowest first", "ordering=scoreAscending", "\"ordering\": \"scoreAscending\"")) yield return s;
            foreach (ApiStep s in Pages("Results", "List sub-dimension results", run + "subdimensions", "of one dimension", "dimension=ambiguity", "\"dimension\": \"ambiguity\"")) yield return s;
            foreach (ApiStep s in Pages("Results", "List cases", run + "cases", "only failed ones", "passAll=false", "\"kind\": \"control\"", "caseId")) yield return s;
            yield return Step("Results", "Read a case", "GET", "/api/v1/cases/{{caseId}}").Need("caseId");
            foreach (ApiStep s in Pages("Results", "List trials", run + "trials", "with a low score", "maxScore=0.5", "\"dimension\": \"ambiguity\"", "trialId")) yield return s;
            yield return Step("Results", "Read a trial", "GET", "/api/v1/trials/{{trialId}}").Need("trialId");
            foreach (ApiStep s in Pages("Results", "List checks", run + "checks", "only failed ones", "status=failed", "\"judged\": false")) yield return s;
            yield return Step("Results", "Tokens and cost", "GET", run + "usage");
            foreach (ApiStep s in Pages("Results", "List the settings of a run", run + "settings", "one setting", "name=trials", "\"name\": \"trials\"")) yield return s;
            foreach (ApiStep s in Pages("Results", "List the events of a run", run + "events", "only errors", "severity=error", "\"severity\": \"info\"")) yield return s;
            foreach (ApiStep s in Pages("Results", "List the phases of a run", run + "phases", "newest first", "ordering=createdDescending", "")) yield return s;
            string measured = "/api/v1/runs/{{measuredRunId}}/performance";
            yield return Step("Results", "What the performance step found out", "GET", measured + "/overview").Need("measuredRunId").Say("`measured` is false for a run without the step.");
            foreach (ApiStep s in Pages("Results", "List performance statistics", measured, "one metric", "metric=totalMs", "\"metric\": \"totalMs\""))
            {
                yield return s.Need("measuredRunId").Say("A run has statistics when its `performance` step was on.");
            }
            foreach (ApiStep s in Pages("Results", "List performance samples", measured + "/samples", "without warm-up", "warmup=false", "\"warmup\": false"))
            {
                yield return s.Need("measuredRunId").Say("A run has samples when its `performance` step was on.");
            }
            foreach (ApiStep s in Pages("Results", "List pack task results", run + "tasks", "only passed ones", "outcome=passed", "\"outcome\": \"passed\""))
            {
                yield return s.Say("The server does not run packs itself, so the list is empty for its own runs.");
            }
            yield return Step("Results", "Download the report", "GET", run + "report").Need("caseId").Say("The complete report in the format of `docs/REPORT_FORMAT.md`. The command line tool can read it.");
        }

        private static IEnumerable<ApiStep> Trace()
        {
            string run = "/api/v1/runs/{{runId}}/";
            foreach (ApiStep s in Pages("Trace", "List conversations", run + "sessions", "of one trial", "trialId={{trialId}}", "\"trialId\": \"{{trialId}}\"")) yield return s;
            foreach (ApiStep s in Pages("Trace", "List turns", run + "turns", "of one trial", "trialId={{trialId}}", "\"trialId\": \"{{trialId}}\"", "turnId"))
            {
                yield return s.Name == "List turns" ? s.Save("payloadId", "objects[0].outputPayloadId") : s;
            }
            yield return Step("Trace", "Timeline of a trial", "GET", "/api/v1/trials/{{trialId}}/timeline?maxResults={{pageSize}}").Need("trialId");
            foreach (ApiStep s in Pages("Trace", "List tool calls", run + "tool-calls", "only failed ones", "isError=true", "\"isError\": false")) yield return s;
            yield return Step("Trace", "Read about a payload", "GET", "/api/v1/payloads/{{payloadId}}").Need("payloadId").Say("A payload is captured text, such as a prompt or a reply.");
            yield return Step("Trace", "Read the content of a payload", "GET", "/api/v1/payloads/{{payloadId}}/content?offset=0&length=4096").Need("payloadId").Say("Recorded in the audit log.");
            string[] names = new string[] { "List model requests|requests|for judging|purpose=judge|\"purpose\": \"subject\"", "List request attempts|attempts|with one status|statusCode=429|\"statusCode\": 200", "List commands|commands|that ran too long|timedOut=true|\"timedOut\": false", "List file changes|file-changes|only created files|operation=created|\"operation\": \"modified\"", "List judge votes|judge-votes|only failed ones|passed=false|\"passed\": true", "List harness events|harness-events|of one trial|trialId={{trialId}}|\"trialId\": \"{{trialId}}\"" };
            foreach (string[] n in names.Select(n => n.Split('|')))
            {
                foreach (ApiStep s in Pages("Trace", n[0], run + n[1], n[2], n[3], n[4], n[1] == "requests" ? "requestId" : null)) yield return n[1] == "requests" || n[1] == "attempts" || n[1] == "phases" ? s : s.Say(_Sampled);
                if (n[1] == "requests") yield return Step("Trace", "Read a model request", "GET", "/api/v1/requests/{{requestId}}").Need("requestId").Say("Answers 404 when no request was recorded, for example at the telemetry level `summary`.");
            }
            foreach (ApiStep s in Pages("Trace/All runs", "Search checks", "/api/v1/telemetry/checks", "only failed ones", "status=failed", "\"dimension\": \"ambiguity\"")) yield return s;
            foreach (ApiStep s in Pages("Trace/All runs", "Search tool calls", "/api/v1/telemetry/tool-calls", "only failed ones", "isError=true", "\"malformed\": false")) yield return s;
            foreach (ApiStep s in Pages("Trace/All runs", "Search model requests", "/api/v1/telemetry/requests", "of one model", "requestedModel={{modelName}}", "\"purpose\": \"subject\"")) yield return s;
            foreach (ApiStep s in Pages("Trace/All runs", "Search commands", "/api/v1/telemetry/commands", "of one program", "executable=dotnet", "\"timedOut\": false")) yield return s.Say(_Sampled);
        }

        private static IEnumerable<ApiStep> Analysis()
        {
            string f = "Analysis/Baselines";
            yield return Step(f, "Create a baseline", "POST", "/api/v1/baselines").Send("{ \"name\": \"Release {{$timestamp}}\", \"description\": \"What we ship now\", \"runId\": \"{{importedRunId}}\" }").Save("baselineId", "id");
            foreach (ApiStep s in Pages(f, "List baselines", "/api/v1/baselines", "of one run", "runId={{importedRunId}}", "\"runId\": \"{{importedRunId}}\"")) yield return s;
            yield return Step(f, "Read a baseline", "GET", "/api/v1/baselines/{{baselineId}}");
            yield return Step(f, "Change a baseline", "PUT", "/api/v1/baselines/{{baselineId}}").Send("{ \"description\": \"Release of this week\" }");
            yield return Step(f, "Create a baseline to delete", "POST", "/api/v1/baselines").Send("{ \"name\": \"Spare baseline {{$timestamp}}\", \"runId\": \"{{importedRunId}}\" }").Save("createdId", "id");
            yield return Step(f, "Delete the created baseline", "DELETE", "/api/v1/baselines/{{createdId}}");

            f = "Analysis/Comparisons";
            yield return Step(f, "Compare a run with a baseline", "POST", "/api/v1/comparisons").Expect(201, 400).Send("{ \"name\": \"First run against the example\", \"baselineId\": \"{{baselineId}}\", \"candidateRunId\": \"{{runId}}\", \"tolerance\": 0.02 }").Save("comparisonId", "id").Say("Answers 400 `comparisonInvalid` when both are the same run, which happens when no model answered in `Start here`.");
            foreach (ApiStep s in Pages(f, "List comparisons", "/api/v1/comparisons", "with a regression", "regression=true", "\"regression\": false")) yield return s;
            yield return Step(f, "Read a comparison", "GET", "/api/v1/comparisons/{{comparisonId}}").Need("comparisonId");
            yield return Step(f, "Download a comparison", "GET", "/api/v1/comparisons/{{comparisonId}}/content?format=markdown").Need("comparisonId").Say("Anybody can read the Markdown file without Waffle.");
            yield return Step(f, "Rename a comparison", "PUT", "/api/v1/comparisons/{{comparisonId}}").Need("comparisonId").Send("{ \"name\": \"Checked\" }");
            yield return Step(f, "Create a comparison to delete", "POST", "/api/v1/comparisons").Expect(201, 400).Send("{ \"baselineRunId\": \"{{importedRunId}}\", \"candidateRunId\": \"{{runId}}\" }").Save("spareComparisonId", "id");
            yield return Step(f, "Delete the created comparison", "DELETE", "/api/v1/comparisons/{{spareComparisonId}}").Need("spareComparisonId");

            f = "Analysis/Trends";
            foreach (ApiStep s in Pages(f, "Leaderboard", "/api/v1/analytics/leaderboard", "by one dimension", "dimension=ambiguity", "\"dimension\": \"ambiguity\"")) yield return s;
            foreach (ApiStep s in Pages(f, "Speed, use and behavior of models", "/api/v1/analytics/models", "in one dimension", "dimension=ambiguity", "\"dimension\": \"ambiguity\"")) yield return s;
            foreach (ApiStep s in Pages(f, "Quality of tests", "/api/v1/analytics/test-quality", "that need a look", "flag=review", "\"dimension\": \"ambiguity\"")) yield return s;
            foreach (ApiStep s in Pages(f, "Versions of the tests", "/api/v1/analytics/test-sets", "without the first", "skip=1", "")) yield return s;
            foreach (ApiStep s in Pages(f, "Scores over time", "/api/v1/analytics/scores", "of one dimension", "dimension=ambiguity", "\"dimension\": \"ambiguity\"")) yield return s;
            foreach (ApiStep s in Pages(f, "Latency by model", "/api/v1/analytics/latency", "of one model", "model={{modelName}}", "\"model\": \"{{modelName}}\"")) yield return s;
            foreach (ApiStep s in Pages(f, "Tokens and cost", "/api/v1/analytics/usage", "by model", "groupBy=model", "\"groupBy\": \"day\"")) yield return s;
            foreach (ApiStep s in Pages(f, "Errors by kind", "/api/v1/analytics/errors", "of one model", "model={{modelName}}", "\"model\": \"{{modelName}}\"")) yield return s;
        }

        private static IEnumerable<ApiStep> Transfer()
        {
            string f = "Imports and exports";
            yield return Step(f, "Import a report", "POST", "/api/v1/imports?tenantId={{tenantId}}&name=Example").Send("\"{{exampleReport}}\"").Save("jobId", "id").Say("Send a report of the command line tool as the body, plain or as gzip.");
            yield return Step(f, "Export a run", "POST", "/api/v1/exports").Send("{ \"runIds\": [\"{{importedRunId}}\"], \"format\": \"markdown\", \"includeTranscripts\": false }").Save("jobId", "id");
            yield return Step(f, "Read a job", "GET", "/api/v1/jobs/{{jobId}}").Until(_JobEnded).Say("The script repeats this request until the job ends.");
            yield return Step(f, "Download an export", "GET", "/api/v1/exports/{{jobId}}/content");
            foreach (ApiStep s in Pages(f, "List jobs", "/api/v1/jobs", "only imports", "kind=import", "\"state\": \"completed\"")) yield return s;
            yield return Step(f, "Cancel a job", "POST", "/api/v1/jobs/{{jobId}}/cancel").Expect(202, 409).Say("Jobs that ended answer 409 `invalidState`, as the export above does.");
            yield return Step(f, "Run a failed job again", "POST", "/api/v1/jobs/{{jobId}}/retry").Expect(202, 409).Say("Only for failed and cancelled jobs. Others answer 409 `invalidState`, as the export above does.");
        }

        private static IEnumerable<ApiStep> RunnersAndHistory()
        {
            string f = "Runners";
            yield return Step(f, "Create an enrollment token", "POST", "/api/v1/runner-enrollments?tenantId={{tenantId}}").Send("{ \"name\": \"workstation {{$timestamp}}\", \"labels\": [\"gpu\"], \"expiresMinutes\": 30 }").Save("enrollmentToken", "token").Say("The token is shown once and works once.");
            foreach (ApiStep s in Pages(f, "List enrollments", "/api/v1/runner-enrollments", "created since a time", "createdAfterUtc=2026-01-01T00:00:00Z", "\"createdAfterUtc\": \"2026-01-01T00:00:00Z\"")) yield return s;
            yield return Step(f, "Redeem the enrollment token", "POST", "/api/v1/runner-enrollments/redeem").As("none")
                .Send("{ \"token\": \"{{enrollmentToken}}\", \"name\": \"workstation\", \"protocolVersion\": \"" + RunnerProtocol.Version + "\", \"platform\": \"Linux\", \"architecture\": \"X64\", \"labels\": [] }")
                .Save("runnerId", "runnerId").Save("runnerCredential", "credential")
                .Say("The command `waffle runner enroll` does this on the computer of the runner. The token is the sign-in. The credential is shown only in this answer, and a second request with the same token answers 400 `tokenInvalid`.");
            foreach (ApiStep s in Pages(f, "List runners", "/api/v1/runners", "only connected ones", "state=online", "\"state\": \"online\"")) yield return s;
            yield return Step(f, "Read a runner", "GET", "/api/v1/runners/{{runnerId}}").Need("runnerId");
            foreach (ApiStep s in Pages(f, "List the events of a runner", "/api/v1/runners/{{runnerId}}/events", "of one kind", "eventType=connected", "\"eventType\": \"connected\"")) yield return s.Need("runnerId");
            yield return Step(f, "Revoke a runner", "POST", "/api/v1/runners/{{runnerId}}/revoke").Need("runnerId").Expect(200, 409).Say("The runner has to be enrolled again afterwards. Its active runs fail and keep the trials that arrived.");
            yield return Step(f, "Delete a revoked runner", "DELETE", "/api/v1/runners/{{runnerId}}").Need("runnerId").Expect(204, 409).Say("Its runs stay. A runner that was not revoked answers 409 `invalidState`.");

            f = "Request history";
            foreach (ApiStep s in Pages(f, "List requests to the server", "/api/v1/request-history", "only errors", "minStatusCode=400", "\"method\": \"POST\"", "historyId")) yield return s;
            yield return Step(f, "Requests over time", "GET", "/api/v1/request-history/summary?bucketMinutes=60");
            yield return Step(f, "Read a request to the server", "GET", "/api/v1/request-history/{{historyId}}").Need("historyId");
            yield return Step(f, "Delete a request from the history", "DELETE", "/api/v1/request-history/{{historyId}}").Need("historyId");
            yield return Step(f, "Delete requests that match a filter", "DELETE", "/api/v1/request-history?method=OPTIONS").Say("Deletes the recorded `OPTIONS` requests. Change the filter to delete others.");
        }

        private static string Json(string text)
        {
            return System.Text.Json.JsonSerializer.Serialize(text, new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        }
    }
}
