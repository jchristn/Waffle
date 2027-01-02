namespace Waffle.Server.Http
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Every HTTP route with its role, types and errors. Handlers are bound to it by method and path.
    /// </summary>
    public static class RouteTable
    {
        /// <summary>
        /// Every route, grouped by area.
        /// </summary>
        public static IReadOnlyList<ApiRoute> All { get; } = new List<ApiRoute>
        {
            new ApiRoute("System", "GET", "/health", null, 200, "Whether the process runs. Never touches the database.", new List<string> {  })
            {
                ResponseType = typeof(HealthResponse)
            },
            new ApiRoute("System", "GET", "/ready", null, 200, "Whether the server can take work. Answers 503 with the same body when it cannot.", new List<string> {  })
            {
                ResponseType = typeof(HealthResponse)
            },
            new ApiRoute("System", "GET", "/metrics", null, 200, "Metrics in Prometheus format. Keep it on an internal network.", new List<string> {  })
            {
                ResponseMediaType = "text/plain"
            },
            new ApiRoute("System", "GET", "/openapi.json", null, 200, "This interface in OpenAPI format.", new List<string> {  })
            {
                ResponseMediaType = "application/json"
            },
            new ApiRoute("System", "GET", "/api/v1/server/info", RoleEnum.Viewer, 200, "About the server.", new List<string> {  })
            {
                ResponseType = typeof(ServerInfo)
            },
            new ApiRoute("System", "GET", "/api/v1/settings", RoleEnum.SystemAdministrator, 200, "Every setting with its limits. Secrets are masked.", new List<string> {  })
            {
                ResponseType = typeof(SettingsResponse)
            },
            new ApiRoute("System", "PUT", "/api/v1/settings", RoleEnum.SystemAdministrator, 200, "Change settings. Either every value is saved or none.", new List<string> { "validationFailed", "settingOverridden" })
            {
                BodyType = typeof(SettingsUpdateRequest), ResponseType = typeof(SettingsResponse)
            },
            new ApiRoute("System", "POST", "/api/v1/server/restart", RoleEnum.SystemAdministrator, 202, "Stop the process with exit code 75 so that its supervisor starts it again.", new List<string> {  })
            {
                ResponseType = typeof(HealthResponse)
            },
            new ApiRoute("Sessions", "GET", "/api/v1/auth/options", null, 200, "What a sign-in page may show: whether the address and password of a new server still work.", new List<string> {  })
            {
                ResponseType = typeof(SignInOptions)
            },
            new ApiRoute("Sessions", "POST", "/api/v1/auth/login", null, 200, "Sign in. A wrong password and an unknown address give the same answer.", new List<string> { "validationFailed", "invalidCredentials", "tenantRequired", "tooManyAttempts" })
            {
                BodyType = typeof(LoginRequest), ResponseType = typeof(LoginResponse)
            },
            new ApiRoute("Sessions", "POST", "/api/v1/auth/logout", RoleEnum.Viewer, 204, "End the current session. A credential has no session and gets validationFailed.", new List<string> { "validationFailed" })
            {
                // No body.
            },
            new ApiRoute("Sessions", "GET", "/api/v1/auth/me", RoleEnum.Viewer, 200, "The caller.", new List<string> {  })
            {
                ResponseType = typeof(IdentityResponse)
            },
            new ApiRoute("Sessions", "POST", "/api/v1/auth/password", RoleEnum.Viewer, 204, "Change the password of the caller and end their other sessions. Needs a session.", new List<string> { "validationFailed", "invalidCredentials", "tooManyAttempts" })
            {
                BodyType = typeof(PasswordChangeRequest)
            },
            new ApiRoute("Identity", "GET", "/api/v1/tenants", RoleEnum.SystemAdministrator, 200, "List tenants.", new List<string> {  })
            {
                QueryType = typeof(TenantFilter), ResponseType = typeof(EnumerationResult<Tenant>)
            },
            new ApiRoute("Identity", "POST", "/api/v1/tenants/enumerate", RoleEnum.SystemAdministrator, 200, "List tenants. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(TenantFilter), ResponseType = typeof(EnumerationResult<Tenant>)
            },
            new ApiRoute("Identity", "POST", "/api/v1/tenants", RoleEnum.SystemAdministrator, 201, "Create a tenant.", new List<string> { "validationFailed", "conflict" })
            {
                BodyType = typeof(TenantRequest), ResponseType = typeof(Tenant)
            },
            new ApiRoute("Identity", "GET", "/api/v1/tenants/{id}", RoleEnum.SystemAdministrator, 200, "Read a tenant.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Tenant)
            },
            new ApiRoute("Identity", "PUT", "/api/v1/tenants/{id}", RoleEnum.SystemAdministrator, 200, "Change a tenant. Absent and null fields keep their value; an empty string clears optional text.", new List<string> { "validationFailed", "notFound", "conflict" })
            {
                BodyType = typeof(TenantRequest), ResponseType = typeof(Tenant)
            },
            new ApiRoute("Identity", "DELETE", "/api/v1/tenants/{id}", RoleEnum.SystemAdministrator, 204, "Delete a tenant.", new List<string> { "notFound", "protected", "conflict" })
            {
                // No body.
            },
            new ApiRoute("Identity", "GET", "/api/v1/users", RoleEnum.TenantAdministrator, 200, "List users.", new List<string> {  })
            {
                QueryType = typeof(UserFilter), ResponseType = typeof(EnumerationResult<User>)
            },
            new ApiRoute("Identity", "POST", "/api/v1/users/enumerate", RoleEnum.TenantAdministrator, 200, "List users. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(UserFilter), ResponseType = typeof(EnumerationResult<User>)
            },
            new ApiRoute("Identity", "POST", "/api/v1/users", RoleEnum.TenantAdministrator, 201, "Create a user.", new List<string> { "validationFailed", "conflict", "roleTooHigh" })
            {
                BodyType = typeof(UserRequest), ResponseType = typeof(User)
            },
            new ApiRoute("Identity", "GET", "/api/v1/users/{id}", RoleEnum.TenantAdministrator, 200, "Read a user.", new List<string> { "notFound" })
            {
                ResponseType = typeof(User)
            },
            new ApiRoute("Identity", "PUT", "/api/v1/users/{id}", RoleEnum.TenantAdministrator, 200, "Change a user. Absent and null fields keep their value; an empty string clears optional text.", new List<string> { "validationFailed", "notFound", "conflict", "roleTooHigh", "protected" })
            {
                BodyType = typeof(UserRequest), ResponseType = typeof(User)
            },
            new ApiRoute("Identity", "DELETE", "/api/v1/users/{id}", RoleEnum.TenantAdministrator, 204, "Delete a user.", new List<string> { "notFound", "protected", "conflict" })
            {
                // No body.
            },
            new ApiRoute("Identity", "GET", "/api/v1/credentials", RoleEnum.TenantAdministrator, 200, "List credentials.", new List<string> {  })
            {
                QueryType = typeof(CredentialFilter), ResponseType = typeof(EnumerationResult<Credential>)
            },
            new ApiRoute("Identity", "POST", "/api/v1/credentials/enumerate", RoleEnum.TenantAdministrator, 200, "List credentials. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(CredentialFilter), ResponseType = typeof(EnumerationResult<Credential>)
            },
            new ApiRoute("Identity", "POST", "/api/v1/credentials", RoleEnum.TenantAdministrator, 201, "Create a credential.", new List<string> { "validationFailed", "conflict", "roleTooHigh" })
            {
                BodyType = typeof(CredentialRequest), ResponseType = typeof(CredentialCreatedResponse)
            },
            new ApiRoute("Identity", "GET", "/api/v1/credentials/{id}", RoleEnum.TenantAdministrator, 200, "Read a credential.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Credential)
            },
            new ApiRoute("Identity", "PUT", "/api/v1/credentials/{id}", RoleEnum.TenantAdministrator, 200, "Change a credential. Absent and null fields keep their value; an empty string clears optional text.", new List<string> { "validationFailed", "notFound", "conflict", "roleTooHigh" })
            {
                BodyType = typeof(CredentialRequest), ResponseType = typeof(Credential)
            },
            new ApiRoute("Identity", "DELETE", "/api/v1/credentials/{id}", RoleEnum.TenantAdministrator, 204, "Delete a credential.", new List<string> { "notFound" })
            {
                // No body.
            },
            new ApiRoute("Identity", "GET", "/api/v1/audit-events", RoleEnum.TenantAdministrator, 200, "List audit events.", new List<string> {  })
            {
                QueryType = typeof(AuditEventFilter), ResponseType = typeof(EnumerationResult<AuditEvent>)
            },
            new ApiRoute("Identity", "POST", "/api/v1/audit-events/enumerate", RoleEnum.TenantAdministrator, 200, "List audit events. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(AuditEventFilter), ResponseType = typeof(EnumerationResult<AuditEvent>)
            },
            new ApiRoute("Identity", "GET", "/api/v1/audit-events/{id}", RoleEnum.TenantAdministrator, 200, "Read an audit event.", new List<string> { "notFound" })
            {
                ResponseType = typeof(AuditEvent)
            },
            new ApiRoute("Subjects", "GET", "/api/v1/subjects", RoleEnum.Viewer, 200, "List subjects.", new List<string> {  })
            {
                QueryType = typeof(SubjectFilter), ResponseType = typeof(EnumerationResult<Subject>)
            },
            new ApiRoute("Subjects", "POST", "/api/v1/subjects/enumerate", RoleEnum.Viewer, 200, "List subjects. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(SubjectFilter), ResponseType = typeof(EnumerationResult<Subject>)
            },
            new ApiRoute("Subjects", "POST", "/api/v1/subjects", RoleEnum.TenantAdministrator, 201, "Create a subject.", new List<string> { "validationFailed", "conflict", "endpointBlocked" })
            {
                BodyType = typeof(SubjectRequest), ResponseType = typeof(Subject)
            },
            new ApiRoute("Subjects", "POST", "/api/v1/subjects/models", RoleEnum.TenantAdministrator, 200, "Models of an endpoint that no subject is saved for yet, at most 1,000. Nothing is stored.", new List<string> { "validationFailed", "subjectInvalid", "endpointBlocked", "endpointFailed" })
            {
                BodyType = typeof(SubjectModelsRequest), ResponseType = typeof(EnumerationResult<ModelInfo>)
            },
            new ApiRoute("Subjects", "GET", "/api/v1/subjects/{id}", RoleEnum.Viewer, 200, "Read a subject.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Subject)
            },
            new ApiRoute("Subjects", "PUT", "/api/v1/subjects/{id}", RoleEnum.TenantAdministrator, 200, "Change a subject. Absent and null fields keep their value; an empty string clears optional text.", new List<string> { "validationFailed", "notFound", "conflict", "endpointBlocked" })
            {
                BodyType = typeof(SubjectRequest), ResponseType = typeof(Subject)
            },
            new ApiRoute("Subjects", "DELETE", "/api/v1/subjects/{id}", RoleEnum.TenantAdministrator, 204, "Delete a subject.", new List<string> { "notFound", "inUse" })
            {
                // No body.
            },
            new ApiRoute("Subjects", "POST", "/api/v1/subjects/{id}/test", RoleEnum.TenantAdministrator, 200, "Ask the subject to introduce itself and to call a tool, and measure its answer. A subject that does not answer still gives 200 with succeeded: false.", new List<string> { "notFound" })
            {
                ResponseType = typeof(SubjectTestResponse)
            },
            new ApiRoute("Subjects", "GET", "/api/v1/subjects/{id}/models", RoleEnum.TenantAdministrator, 200, "Models the endpoint offers.", new List<string> { "notFound", "subjectInvalid", "endpointBlocked", "endpointFailed" })
            {
                QueryType = typeof(EnumerationQuery), ResponseType = typeof(EnumerationResult<ModelInfo>)
            },
            new ApiRoute("Subjects", "GET", "/api/v1/judges", RoleEnum.Viewer, 200, "List judges.", new List<string> {  })
            {
                QueryType = typeof(JudgeFilter), ResponseType = typeof(EnumerationResult<Judge>)
            },
            new ApiRoute("Subjects", "POST", "/api/v1/judges/enumerate", RoleEnum.Viewer, 200, "List judges. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(JudgeFilter), ResponseType = typeof(EnumerationResult<Judge>)
            },
            new ApiRoute("Subjects", "POST", "/api/v1/judges", RoleEnum.TenantAdministrator, 201, "Create a judge.", new List<string> { "validationFailed", "conflict" })
            {
                BodyType = typeof(JudgeRequestBody), ResponseType = typeof(Judge)
            },
            new ApiRoute("Subjects", "GET", "/api/v1/judges/{id}", RoleEnum.Viewer, 200, "Read a judge.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Judge)
            },
            new ApiRoute("Subjects", "PUT", "/api/v1/judges/{id}", RoleEnum.TenantAdministrator, 200, "Change a judge. Absent and null fields keep their value; an empty string clears optional text.", new List<string> { "validationFailed", "notFound", "conflict" })
            {
                BodyType = typeof(JudgeRequestBody), ResponseType = typeof(Judge)
            },
            new ApiRoute("Subjects", "DELETE", "/api/v1/judges/{id}", RoleEnum.TenantAdministrator, 204, "Delete a judge.", new List<string> { "notFound" })
            {
                // No body.
            },
            new ApiRoute("Subjects", "GET", "/api/v1/secrets", RoleEnum.TenantAdministrator, 200, "List secrets.", new List<string> {  })
            {
                QueryType = typeof(SecretFilter), ResponseType = typeof(EnumerationResult<Secret>)
            },
            new ApiRoute("Subjects", "POST", "/api/v1/secrets/enumerate", RoleEnum.TenantAdministrator, 200, "List secrets. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(SecretFilter), ResponseType = typeof(EnumerationResult<Secret>)
            },
            new ApiRoute("Subjects", "POST", "/api/v1/secrets", RoleEnum.TenantAdministrator, 201, "Create a secret.", new List<string> { "validationFailed", "conflict" })
            {
                BodyType = typeof(SecretRequest), ResponseType = typeof(Secret)
            },
            new ApiRoute("Subjects", "GET", "/api/v1/secrets/{id}", RoleEnum.TenantAdministrator, 200, "Read a secret.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Secret)
            },
            new ApiRoute("Subjects", "PUT", "/api/v1/secrets/{id}", RoleEnum.TenantAdministrator, 200, "Change a secret. Absent and null fields keep their value; an empty string clears optional text.", new List<string> { "validationFailed", "notFound", "conflict" })
            {
                BodyType = typeof(SecretRequest), ResponseType = typeof(Secret)
            },
            new ApiRoute("Subjects", "DELETE", "/api/v1/secrets/{id}", RoleEnum.TenantAdministrator, 204, "Delete a secret.", new List<string> { "notFound", "inUse" })
            {
                // No body.
            },
            new ApiRoute("Catalog", "GET", "/api/v1/dimensions", RoleEnum.Viewer, 200, "List dimensions.", new List<string> {  })
            {
                QueryType = typeof(EnumerationQuery), ResponseType = typeof(EnumerationResult<DimensionInfo>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/dimensions/enumerate", RoleEnum.Viewer, 200, "List dimensions. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(EnumerationQuery), ResponseType = typeof(EnumerationResult<DimensionInfo>)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/templates", RoleEnum.Viewer, 200, "List case templates of the built-in suites, of the own suites, of both, or of one stored suite.", new List<string> { "notFound" })
            {
                QueryType = typeof(TemplateFilter), ResponseType = typeof(EnumerationResult<TemplateInfo>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/templates/enumerate", RoleEnum.Viewer, 200, "List case templates of the built-in suites, of the own suites, of both, or of one stored suite. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(TemplateFilter), ResponseType = typeof(EnumerationResult<TemplateInfo>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/templates/{id}/preview", RoleEnum.Viewer, 200, "Generate sample cases.", new List<string> { "notFound", "validationFailed" })
            {
                BodyType = typeof(TemplatePreviewRequest), ResponseType = typeof(TemplatePreviewResponse)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/templates/{id}/copy", RoleEnum.Viewer, 200, "Turn cases of a template into a written test. A test of your own that is written already is copied whole, with its parameters. Stores nothing.", new List<string> { "notFound", "validationFailed" })
            {
                BodyType = typeof(TestCopyRequest), ResponseType = typeof(TestCopyResponse)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/tests/check", RoleEnum.Viewer, 200, "Try a test: its problems, whether the correct answer passes, examples, and the result of a reply. Stores nothing and calls no model.", new List<string> { "notFound", "validationFailed" })
            {
                BodyType = typeof(TestCheckRequest), ResponseType = typeof(TestCheckResponse)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/tests/patterns", RoleEnum.Viewer, 200, "Explain regular expressions by texts that fit them, and try them on a sample. Stores nothing.", new List<string> { "validationFailed" })
            {
                BodyType = typeof(TestPatternRequest), ResponseType = typeof(TestPatternResponse)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/graders", RoleEnum.Viewer, 200, "List graders.", new List<string> {  })
            {
                QueryType = typeof(EnumerationQuery), ResponseType = typeof(EnumerationResult<GraderInfo>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/graders/enumerate", RoleEnum.Viewer, 200, "List graders. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(EnumerationQuery), ResponseType = typeof(EnumerationResult<GraderInfo>)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/telemetry/catalog", RoleEnum.Viewer, 200, "List recorded fields.", new List<string> {  })
            {
                QueryType = typeof(TelemetryFieldFilter), ResponseType = typeof(EnumerationResult<TelemetryField>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/telemetry/catalog/enumerate", RoleEnum.Viewer, 200, "List recorded fields. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(TelemetryFieldFilter), ResponseType = typeof(EnumerationResult<TelemetryField>)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/suites", RoleEnum.Viewer, 200, "List suites.", new List<string> {  })
            {
                QueryType = typeof(SuiteFilter), ResponseType = typeof(EnumerationResult<Suite>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/suites/enumerate", RoleEnum.Viewer, 200, "List suites. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(SuiteFilter), ResponseType = typeof(EnumerationResult<Suite>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/suites", RoleEnum.TenantAdministrator, 201, "Create a suite.", new List<string> { "validationFailed", "conflict", "uploadInvalid" })
            {
                BodyType = typeof(SuiteRequest), ResponseType = typeof(Suite)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/suites/{id}", RoleEnum.Viewer, 200, "Read a suite.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Suite)
            },
            new ApiRoute("Catalog", "PUT", "/api/v1/suites/{id}", RoleEnum.TenantAdministrator, 200, "Change a suite. Absent and null fields keep their value; an empty string clears optional text.", new List<string> { "validationFailed", "notFound", "conflict", "uploadInvalid", "builtIn" })
            {
                BodyType = typeof(SuiteRequest), ResponseType = typeof(Suite)
            },
            new ApiRoute("Catalog", "DELETE", "/api/v1/suites/{id}", RoleEnum.TenantAdministrator, 204, "Delete a suite.", new List<string> { "notFound", "builtIn" })
            {
                // No body.
            },
            new ApiRoute("Catalog", "POST", "/api/v1/suites/upload", RoleEnum.TenantAdministrator, 201, "Create a suite from a zip file in the request body. Query: name, description.", new List<string> { "validationFailed", "uploadInvalid", "conflict" })
            {
                BodyMediaType = "application/zip", ResponseType = typeof(Suite)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/suites/validate", RoleEnum.Viewer, 200, "Validate files without storing them.", new List<string> { "uploadInvalid" })
            {
                BodyType = typeof(SuiteRequest), ResponseType = typeof(ValidationResponse)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/suites/{id}/validate", RoleEnum.Viewer, 200, "Validate a stored suite.", new List<string> { "notFound" })
            {
                ResponseType = typeof(ValidationResponse)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/suites/{id}/files", RoleEnum.Viewer, 200, "List files.", new List<string> { "notFound" })
            {
                QueryType = typeof(SuiteFileFilter), ResponseType = typeof(EnumerationResult<SuiteFile>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/suites/{id}/files/enumerate", RoleEnum.Viewer, 200, "List files. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(SuiteFileFilter), ResponseType = typeof(EnumerationResult<SuiteFile>)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/suites/{id}/files/{fileId}", RoleEnum.Viewer, 200, "Read a file. Includes content.", new List<string> { "notFound" })
            {
                ResponseType = typeof(SuiteFile)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/suites/{id}/tests", RoleEnum.TenantAdministrator, 201, "Add a written test to a suite. The server makes its id from the name and the dimension.", new List<string> { "validationFailed", "notFound", "conflict", "builtIn" })
            {
                BodyType = typeof(TestRequest), ResponseType = typeof(TestDetail)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/suites/{id}/tests/{testId}", RoleEnum.Viewer, 200, "Read a test.", new List<string> { "notFound" })
            {
                ResponseType = typeof(TestDetail)
            },
            new ApiRoute("Catalog", "PUT", "/api/v1/suites/{id}/tests/{testId}", RoleEnum.TenantAdministrator, 200, "Change a written test. The definition replaces the stored one, and only its place in its file changes.", new List<string> { "validationFailed", "notFound", "conflict", "invalidState", "builtIn" })
            {
                BodyType = typeof(TestRequest), ResponseType = typeof(TestDetail)
            },
            new ApiRoute("Catalog", "DELETE", "/api/v1/suites/{id}/tests/{testId}", RoleEnum.TenantAdministrator, 204, "Delete a test. Query: suiteHash, the hash of the suite as you read it, required. The last test of a file takes the file with it.", new List<string> { "validationFailed", "notFound", "conflict", "builtIn" })
            {
                // No body.
            },
            new ApiRoute("Catalog", "GET", "/api/v1/suites/{id}/tests/{testId}/cases", RoleEnum.Viewer, 200, "List every case of a test: those it makes in a run with default settings, those that were changed and those that were written.", new List<string> { "notFound" })
            {
                QueryType = typeof(TestCaseFilter), ResponseType = typeof(EnumerationResult<TestCaseInfo>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/suites/{id}/tests/{testId}/cases/enumerate", RoleEnum.Viewer, 200, "List every case of a test: those it makes in a run with default settings, those that were changed and those that were written. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(TestCaseFilter), ResponseType = typeof(EnumerationResult<TestCaseInfo>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/suites/{id}/tests/{testId}/cases", RoleEnum.TenantAdministrator, 201, "Add cases to a test, or write out generated ones so that they can be changed. Works for tests that ship with Waffle too: the change belongs to the tenant.", new List<string> { "validationFailed", "notFound", "conflict", "invalidState" })
            {
                BodyType = typeof(TestCaseRequest), ResponseType = typeof(TestCasesResponse)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/suites/{id}/tests/{testId}/cases/bulk", RoleEnum.TenantAdministrator, 200, "Turn several cases of a test on or off, delete, restore or duplicate them. All or nothing.", new List<string> { "validationFailed", "notFound", "conflict", "invalidState" })
            {
                BodyType = typeof(TestCaseBulkRequest), ResponseType = typeof(TestCasesResponse)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/suites/{id}/tests/{testId}/cases/{key}", RoleEnum.Viewer, 200, "Read a case as a definition that can be changed, whatever its origin. Query: seed, the seed of a generated case, default 1.", new List<string> { "validationFailed", "notFound" })
            {
                ResponseType = typeof(TestCaseDetail)
            },
            new ApiRoute("Catalog", "PUT", "/api/v1/suites/{id}/tests/{testId}/cases/{key}", RoleEnum.TenantAdministrator, 200, "Change a case. A generated case becomes a written one that takes its place.", new List<string> { "validationFailed", "notFound", "conflict", "invalidState" })
            {
                BodyType = typeof(TestCaseUpdateRequest), ResponseType = typeof(TestCaseDetail)
            },
            new ApiRoute("Catalog", "DELETE", "/api/v1/suites/{id}/tests/{testId}/cases/{key}", RoleEnum.TenantAdministrator, 200, "Remove a case. Query: testHash, the hash of the test as you read it, required; restore, true to bring back the generated case that a changed one took the place of.", new List<string> { "validationFailed", "notFound", "conflict", "invalidState" })
            {
                ResponseType = typeof(TestCasesResponse)
            },
            new ApiRoute("Catalog", "PUT", "/api/v1/suites/{id}/tests/{testId}/changes", RoleEnum.TenantAdministrator, 200, "Change a test as a whole: whether runs use it, whether only its written cases run, its description and the numbers of its generator. Works for tests that ship with Waffle too: the change belongs to the tenant.", new List<string> { "validationFailed", "notFound", "conflict", "invalidState" })
            {
                BodyType = typeof(TestChangeRequest), ResponseType = typeof(TestDetail)
            },
            new ApiRoute("Catalog", "DELETE", "/api/v1/suites/{id}/tests/{testId}/changes", RoleEnum.TenantAdministrator, 200, "Restore the original of a test that ships with Waffle. Query: testHash, the hash of the test as you read it, required.", new List<string> { "validationFailed", "notFound", "conflict", "invalidState" })
            {
                ResponseType = typeof(TestBulkResponse)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/tests/changes", RoleEnum.Viewer, 200, "List the tests that ship with Waffle and that the tenant changed.", new List<string> {  })
            {
                QueryType = typeof(EnumerationQuery), ResponseType = typeof(EnumerationResult<TestChange>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/tests/changes/enumerate", RoleEnum.Viewer, 200, "List the tests that ship with Waffle and that the tenant changed. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(EnumerationQuery), ResponseType = typeof(EnumerationResult<TestChange>)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/tests/changes/summary", RoleEnum.Viewer, 200, "Count the tests that ship with Waffle and that the tenant changed or turned off.", new List<string> {  })
            {
                ResponseType = typeof(TestChangesSummary)
            },
            new ApiRoute("Catalog", "DELETE", "/api/v1/tests/changes", RoleEnum.TenantAdministrator, 200, "Restore the originals of all tests that ship with Waffle. Query: changesHash, the hash of all changes from the summary, required.", new List<string> { "validationFailed", "conflict" })
            {
                ResponseType = typeof(TestBulkResponse)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/tests/bulk", RoleEnum.TenantAdministrator, 200, "Turn several tests on or off, delete, restore, copy or move them, or undo that. All or nothing.", new List<string> { "validationFailed", "notFound", "conflict", "builtIn" })
            {
                BodyType = typeof(TestBulkRequest), ResponseType = typeof(TestBulkResponse)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/packs", RoleEnum.Viewer, 200, "List packs.", new List<string> {  })
            {
                QueryType = typeof(PackFilter), ResponseType = typeof(EnumerationResult<Pack>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/packs/enumerate", RoleEnum.Viewer, 200, "List packs. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(PackFilter), ResponseType = typeof(EnumerationResult<Pack>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/packs", RoleEnum.TenantAdministrator, 201, "Create a pack. An empty list of files makes a pack to fill in: it has starting files and no task.", new List<string> { "validationFailed", "conflict", "uploadInvalid" })
            {
                BodyType = typeof(PackRequest), ResponseType = typeof(Pack)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/packs/{id}", RoleEnum.Viewer, 200, "Read a pack.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Pack)
            },
            new ApiRoute("Catalog", "PUT", "/api/v1/packs/{id}", RoleEnum.TenantAdministrator, 200, "Change a pack. Absent and null fields keep their value; an empty string clears optional text.", new List<string> { "validationFailed", "notFound", "conflict", "uploadInvalid", "builtIn" })
            {
                BodyType = typeof(PackRequest), ResponseType = typeof(Pack)
            },
            new ApiRoute("Catalog", "DELETE", "/api/v1/packs/{id}", RoleEnum.TenantAdministrator, 204, "Delete a pack.", new List<string> { "notFound", "builtIn" })
            {
                // No body.
            },
            new ApiRoute("Catalog", "POST", "/api/v1/packs/upload", RoleEnum.TenantAdministrator, 201, "Create a pack from a zip file in the request body. Query: name, description.", new List<string> { "validationFailed", "uploadInvalid", "conflict" })
            {
                BodyMediaType = "application/zip", ResponseType = typeof(Pack)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/packs/validate", RoleEnum.Viewer, 200, "Validate files without storing them.", new List<string> { "uploadInvalid" })
            {
                BodyType = typeof(PackRequest), ResponseType = typeof(ValidationResponse)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/packs/{id}/validate", RoleEnum.Viewer, 200, "Validate a stored pack.", new List<string> { "notFound" })
            {
                ResponseType = typeof(ValidationResponse)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/packs/{id}/files", RoleEnum.Viewer, 200, "List files.", new List<string> { "notFound" })
            {
                QueryType = typeof(PackFileFilter), ResponseType = typeof(EnumerationResult<PackFile>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/packs/{id}/files/enumerate", RoleEnum.Viewer, 200, "List files. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(PackFileFilter), ResponseType = typeof(EnumerationResult<PackFile>)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/packs/{id}/files/{fileId}", RoleEnum.Viewer, 200, "Read a file.", new List<string> { "notFound" })
            {
                ResponseMediaType = "application/octet-stream"
            },
            new ApiRoute("Catalog", "GET", "/api/v1/packs/{id}/detail", RoleEnum.Viewer, 200, "Read a pack for people: its values, its tasks, its files, the commands a runner starts for it, and who approved it.", new List<string> { "notFound" })
            {
                ResponseType = typeof(PackDetail)
            },
            new ApiRoute("Catalog", "PUT", "/api/v1/packs/{id}/detail", RoleEnum.TenantAdministrator, 200, "Change the values, the order of the tasks and the files of a pack. Only what changes is written. The pack gets another hash, so runners have to approve it again.", new List<string> { "validationFailed", "uploadInvalid", "notFound", "conflict", "invalidState", "builtIn" })
            {
                BodyType = typeof(PackChangeRequest), ResponseType = typeof(PackDetail)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/packs/check", RoleEnum.Viewer, 200, "Try a pack or a task: its problems and warnings, and how an answer compares with the expected findings. Stores nothing and starts no command.", new List<string> { "notFound", "validationFailed", "invalidState" })
            {
                BodyType = typeof(PackCheckRequest), ResponseType = typeof(PackCheckResponse)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/packs/{id}/copy", RoleEnum.TenantAdministrator, 201, "Copy a pack, also one that ships with Waffle, byte for byte.", new List<string> { "validationFailed", "notFound", "conflict" })
            {
                BodyType = typeof(PackCopyRequest), ResponseType = typeof(Pack)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/packs/{id}/archive", RoleEnum.Viewer, 200, "Download a pack as a zip file, for the computer of a runner.", new List<string> { "notFound" })
            {
                ResponseMediaType = "application/zip"
            },
            new ApiRoute("Catalog", "POST", "/api/v1/packs/{id}/tasks", RoleEnum.TenantAdministrator, 201, "Add a task to a pack. Without an id the server makes one from the title.", new List<string> { "validationFailed", "uploadInvalid", "notFound", "conflict", "invalidState", "builtIn" })
            {
                BodyType = typeof(PackTaskRequest), ResponseType = typeof(PackTaskDetail)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/packs/{id}/tasks/{taskId}", RoleEnum.Viewer, 200, "Read a task of a pack.", new List<string> { "notFound" })
            {
                ResponseType = typeof(PackTaskDetail)
            },
            new ApiRoute("Catalog", "PUT", "/api/v1/packs/{id}/tasks/{taskId}", RoleEnum.TenantAdministrator, 200, "Change a task and its files. The task replaces the stored one, and nothing else in the document changes but the version.", new List<string> { "validationFailed", "uploadInvalid", "notFound", "conflict", "invalidState", "builtIn" })
            {
                BodyType = typeof(PackTaskRequest), ResponseType = typeof(PackTaskDetail)
            },
            new ApiRoute("Catalog", "DELETE", "/api/v1/packs/{id}/tasks/{taskId}", RoleEnum.TenantAdministrator, 204, "Delete a task. Query: packHash, the hash of the pack as you read it, required; deleteFiles, true to delete the files that only this task uses.", new List<string> { "validationFailed", "notFound", "conflict", "invalidState", "builtIn" })
            {
                // No body.
            },
            new ApiRoute("Catalog", "POST", "/api/v1/packs/{id}/tasks/{taskId}/copy", RoleEnum.TenantAdministrator, 201, "Copy a task to the end of the same pack, with files of its own.", new List<string> { "validationFailed", "notFound", "conflict", "invalidState", "builtIn" })
            {
                BodyType = typeof(PackTaskCopyRequest), ResponseType = typeof(PackTaskDetail)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/profiles", RoleEnum.Viewer, 200, "List profiles.", new List<string> {  })
            {
                QueryType = typeof(ProfileFilter), ResponseType = typeof(EnumerationResult<Profile>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/profiles/enumerate", RoleEnum.Viewer, 200, "List profiles. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(ProfileFilter), ResponseType = typeof(EnumerationResult<Profile>)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/profiles", RoleEnum.TenantAdministrator, 201, "Create a profile.", new List<string> { "validationFailed", "conflict", "profileInvalid" })
            {
                BodyType = typeof(ProfileRequest), ResponseType = typeof(Profile)
            },
            new ApiRoute("Catalog", "GET", "/api/v1/profiles/{id}", RoleEnum.Viewer, 200, "Read a profile.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Profile)
            },
            new ApiRoute("Catalog", "PUT", "/api/v1/profiles/{id}", RoleEnum.TenantAdministrator, 200, "Change a profile. Absent and null fields keep their value; an empty string clears optional text.", new List<string> { "validationFailed", "notFound", "conflict", "profileInvalid", "builtIn" })
            {
                BodyType = typeof(ProfileRequest), ResponseType = typeof(Profile)
            },
            new ApiRoute("Catalog", "DELETE", "/api/v1/profiles/{id}", RoleEnum.TenantAdministrator, 204, "Delete a profile.", new List<string> { "notFound", "builtIn" })
            {
                // No body.
            },
            new ApiRoute("Catalog", "POST", "/api/v1/profiles/validate", RoleEnum.Viewer, 200, "Validate a document without storing it.", new List<string> {  })
            {
                BodyType = typeof(ProfileRequest), ResponseType = typeof(ValidationResponse)
            },
            new ApiRoute("Catalog", "POST", "/api/v1/profiles/resolve", RoleEnum.Viewer, 200, "Resolve every setting with its origin.", new List<string> { "notFound", "profileInvalid" })
            {
                BodyType = typeof(ProfileResolveRequest), ResponseType = typeof(ProfileResolveResponse)
            },
            new ApiRoute("Runs", "POST", "/api/v1/runs/plan", RoleEnum.TenantAdministrator, 200, "Plan a run without starting it. Sends nothing to the model.", new List<string> { "validationFailed", "notFound", "profileInvalid", "selectionInvalid" })
            {
                BodyType = typeof(RunRequest), ResponseType = typeof(RunPlanResponse)
            },
            new ApiRoute("Runs", "GET", "/api/v1/runs", RoleEnum.Viewer, 200, "List runs.", new List<string> {  })
            {
                QueryType = typeof(RunFilter), ResponseType = typeof(EnumerationResult<Run>)
            },
            new ApiRoute("Runs", "POST", "/api/v1/runs/enumerate", RoleEnum.Viewer, 200, "List runs. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(RunFilter), ResponseType = typeof(EnumerationResult<Run>)
            },
            new ApiRoute("Runs", "POST", "/api/v1/runs", RoleEnum.TenantAdministrator, 201, "Create a run and queue it. Answers 200 with the first run when an idempotency key repeats.", new List<string> { "validationFailed", "notFound", "profileInvalid", "selectionInvalid", "idempotencyMismatch", "noExecutor" })
            {
                BodyType = typeof(RunRequest), ResponseType = typeof(Run)
            },
            new ApiRoute("Runs", "GET", "/api/v1/runs/{id}", RoleEnum.Viewer, 200, "Read a run.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Run)
            },
            new ApiRoute("Runs", "GET", "/api/v1/runs/{id}/request", RoleEnum.Viewer, 200, "The request that starts the same run again, to change it first. Records it names can be gone by now.", new List<string> { "notFound", "invalidState" })
            {
                ResponseType = typeof(RunRequest)
            },
            new ApiRoute("Runs", "PATCH", "/api/v1/runs/{id}", RoleEnum.TenantAdministrator, 200, "Change the name or labels.", new List<string> { "notFound", "validationFailed" })
            {
                BodyType = typeof(RunUpdateRequest), ResponseType = typeof(Run)
            },
            new ApiRoute("Runs", "DELETE", "/api/v1/runs/{id}", RoleEnum.TenantAdministrator, 204, "Delete a run with its results, content and comparisons. The run must have ended, must not be pinned and must not be the run of a baseline.", new List<string> { "notFound", "invalidState", "pinned", "inUse" })
            {
                // No body.
            },
            new ApiRoute("Runs", "POST", "/api/v1/runs/{id}/pause", RoleEnum.TenantAdministrator, 202, "Finish active trials and start no new ones.", new List<string> { "notFound", "invalidState" })
            {
                ResponseType = typeof(Run)
            },
            new ApiRoute("Runs", "POST", "/api/v1/runs/{id}/resume", RoleEnum.TenantAdministrator, 202, "Continue a paused, failed, incomplete or cancelled run from its journal.", new List<string> { "notFound", "invalidState", "noExecutor" })
            {
                ResponseType = typeof(Run)
            },
            new ApiRoute("Runs", "POST", "/api/v1/runs/{id}/cancel", RoleEnum.TenantAdministrator, 202, "Stop a run.", new List<string> { "notFound", "invalidState" })
            {
                ResponseType = typeof(Run)
            },
            new ApiRoute("Runs", "POST", "/api/v1/runs/{id}/clone", RoleEnum.TenantAdministrator, 201, "Create a run with the same request. Imported runs cannot be cloned.", new List<string> { "notFound", "invalidState", "noExecutor" })
            {
                BodyType = typeof(RunCloneRequest), ResponseType = typeof(Run)
            },
            new ApiRoute("Runs", "POST", "/api/v1/runs/{id}/replay", RoleEnum.TenantAdministrator, 201, "Create a run that repeats judging over stored transcripts.", new List<string> { "notFound", "invalidState", "noExecutor" })
            {
                BodyType = typeof(RunReplayRequest), ResponseType = typeof(Run)
            },
            new ApiRoute("Runs", "POST", "/api/v1/runs/{id}/pin", RoleEnum.TenantAdministrator, 200, "Keep the content of a run past retention.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Run)
            },
            new ApiRoute("Runs", "DELETE", "/api/v1/runs/{id}/pin", RoleEnum.TenantAdministrator, 200, "Let retention delete the content of a run again.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Run)
            },
            new ApiRoute("Runs", "GET", "/api/v1/publishing/status", RoleEnum.Viewer, 200, "Whether publishing to waffletest.com is configured, plus its sign-up link.", new List<string> {  })
            {
                ResponseType = typeof(PublishingStatusResponse)
            },
            new ApiRoute("Runs", "POST", "/api/v1/runs/{id}/publish", RoleEnum.TenantAdministrator, 200, "Publish a completed run (without raw transcripts) to waffletest.com.", new List<string> { "notFound", "validationFailed" })
            {
                BodyType = typeof(PublishRunToSaaSRequest), ResponseType = typeof(PublishRunToSaaSResponse)
            },
            new ApiRoute("Results", "GET", "/api/v1/runs/{id}/report", RoleEnum.Viewer, 200, "The Waffle report. Callers who may not read content get it without transcripts and evidence.", new List<string> { "notFound", "contentExpired" })
            {
                ResponseMediaType = "application/json"
            },
            new ApiRoute("Results", "GET", "/api/v1/runs/{id}/settings", RoleEnum.Viewer, 200, "List resolved settings.", new List<string> { "notFound" })
            {
                QueryType = typeof(RunSettingFilter), ResponseType = typeof(EnumerationResult<RunSetting>)
            },
            new ApiRoute("Results", "POST", "/api/v1/runs/{id}/settings/enumerate", RoleEnum.Viewer, 200, "List resolved settings. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(RunSettingFilter), ResponseType = typeof(EnumerationResult<RunSetting>)
            },
            new ApiRoute("Results", "GET", "/api/v1/runs/{id}/phases", RoleEnum.Viewer, 200, "List phases.", new List<string> { "notFound" })
            {
                QueryType = typeof(RunPhaseFilter), ResponseType = typeof(EnumerationResult<RunPhase>)
            },
            new ApiRoute("Results", "POST", "/api/v1/runs/{id}/phases/enumerate", RoleEnum.Viewer, 200, "List phases. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(RunPhaseFilter), ResponseType = typeof(EnumerationResult<RunPhase>)
            },
            new ApiRoute("Results", "GET", "/api/v1/runs/{id}/events", RoleEnum.Viewer, 200, "List events.", new List<string> { "notFound" })
            {
                QueryType = typeof(RunEventFilter), ResponseType = typeof(EnumerationResult<RunEvent>)
            },
            new ApiRoute("Results", "POST", "/api/v1/runs/{id}/events/enumerate", RoleEnum.Viewer, 200, "List events. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(RunEventFilter), ResponseType = typeof(EnumerationResult<RunEvent>)
            },
            new ApiRoute("Results", "GET", "/api/v1/runs/{id}/dimensions", RoleEnum.Viewer, 200, "List dimension results.", new List<string> { "notFound" })
            {
                QueryType = typeof(RunDimensionFilter), ResponseType = typeof(EnumerationResult<RunDimension>)
            },
            new ApiRoute("Results", "POST", "/api/v1/runs/{id}/dimensions/enumerate", RoleEnum.Viewer, 200, "List dimension results. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(RunDimensionFilter), ResponseType = typeof(EnumerationResult<RunDimension>)
            },
            new ApiRoute("Results", "GET", "/api/v1/runs/{id}/subdimensions", RoleEnum.Viewer, 200, "List sub-dimension results.", new List<string> { "notFound" })
            {
                QueryType = typeof(RunSubDimensionFilter), ResponseType = typeof(EnumerationResult<RunSubDimension>)
            },
            new ApiRoute("Results", "POST", "/api/v1/runs/{id}/subdimensions/enumerate", RoleEnum.Viewer, 200, "List sub-dimension results. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(RunSubDimensionFilter), ResponseType = typeof(EnumerationResult<RunSubDimension>)
            },
            new ApiRoute("Results", "GET", "/api/v1/runs/{id}/cases", RoleEnum.Viewer, 200, "List cases.", new List<string> { "notFound" })
            {
                QueryType = typeof(RunCaseFilter), ResponseType = typeof(EnumerationResult<RunCase>)
            },
            new ApiRoute("Results", "POST", "/api/v1/runs/{id}/cases/enumerate", RoleEnum.Viewer, 200, "List cases. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(RunCaseFilter), ResponseType = typeof(EnumerationResult<RunCase>)
            },
            new ApiRoute("Results", "GET", "/api/v1/runs/{id}/trials", RoleEnum.Viewer, 200, "List trials.", new List<string> { "notFound" })
            {
                QueryType = typeof(TrialFilter), ResponseType = typeof(EnumerationResult<Trial>)
            },
            new ApiRoute("Results", "POST", "/api/v1/runs/{id}/trials/enumerate", RoleEnum.Viewer, 200, "List trials. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(TrialFilter), ResponseType = typeof(EnumerationResult<Trial>)
            },
            new ApiRoute("Results", "GET", "/api/v1/runs/{id}/checks", RoleEnum.Viewer, 200, "List checks.", new List<string> { "notFound" })
            {
                QueryType = typeof(CheckFilter), ResponseType = typeof(EnumerationResult<Check>)
            },
            new ApiRoute("Results", "POST", "/api/v1/runs/{id}/checks/enumerate", RoleEnum.Viewer, 200, "List checks. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(CheckFilter), ResponseType = typeof(EnumerationResult<Check>)
            },
            new ApiRoute("Results", "GET", "/api/v1/runs/{id}/performance", RoleEnum.Viewer, 200, "List performance statistics.", new List<string> { "notFound" })
            {
                QueryType = typeof(PerformanceSummaryFilter), ResponseType = typeof(EnumerationResult<PerformanceSummary>)
            },
            new ApiRoute("Results", "POST", "/api/v1/runs/{id}/performance/enumerate", RoleEnum.Viewer, 200, "List performance statistics. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(PerformanceSummaryFilter), ResponseType = typeof(EnumerationResult<PerformanceSummary>)
            },
            new ApiRoute("Results", "GET", "/api/v1/runs/{id}/performance/overview", RoleEnum.Viewer, 200, "Read what the performance step found: completeness, suggested timeouts, context size and workloads.", new List<string> { "notFound", "contentExpired" })
            {
                ResponseType = typeof(RunPerformance)
            },
            new ApiRoute("Results", "GET", "/api/v1/runs/{id}/performance/samples", RoleEnum.Viewer, 200, "List performance samples.", new List<string> { "notFound" })
            {
                QueryType = typeof(PerformanceSampleFilter), ResponseType = typeof(EnumerationResult<PerformanceSample>)
            },
            new ApiRoute("Results", "POST", "/api/v1/runs/{id}/performance/samples/enumerate", RoleEnum.Viewer, 200, "List performance samples. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(PerformanceSampleFilter), ResponseType = typeof(EnumerationResult<PerformanceSample>)
            },
            new ApiRoute("Results", "GET", "/api/v1/runs/{id}/tasks", RoleEnum.Viewer, 200, "List pack task results.", new List<string> { "notFound" })
            {
                QueryType = typeof(TaskResultFilter), ResponseType = typeof(EnumerationResult<TaskResult>)
            },
            new ApiRoute("Results", "POST", "/api/v1/runs/{id}/tasks/enumerate", RoleEnum.Viewer, 200, "List pack task results. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(TaskResultFilter), ResponseType = typeof(EnumerationResult<TaskResult>)
            },
            new ApiRoute("Results", "GET", "/api/v1/runs/{id}/usage", RoleEnum.Viewer, 200, "Tokens and cost by dimension, template and purpose.", new List<string> { "notFound" })
            {
                ResponseType = typeof(RunUsage)
            },
            new ApiRoute("Results", "GET", "/api/v1/cases/{id}", RoleEnum.Viewer, 200, "Read a case.", new List<string> { "notFound" })
            {
                ResponseType = typeof(RunCase)
            },
            new ApiRoute("Trace", "GET", "/api/v1/runs/{id}/requests", RoleEnum.Viewer, 200, "List model requests.", new List<string> { "notFound" })
            {
                QueryType = typeof(ModelRequestFilter), ResponseType = typeof(EnumerationResult<ModelRequest>)
            },
            new ApiRoute("Trace", "POST", "/api/v1/runs/{id}/requests/enumerate", RoleEnum.Viewer, 200, "List model requests. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(ModelRequestFilter), ResponseType = typeof(EnumerationResult<ModelRequest>)
            },
            new ApiRoute("Trace", "GET", "/api/v1/runs/{id}/attempts", RoleEnum.Viewer, 200, "List request attempts.", new List<string> { "notFound" })
            {
                QueryType = typeof(RequestAttemptFilter), ResponseType = typeof(EnumerationResult<RequestAttempt>)
            },
            new ApiRoute("Trace", "POST", "/api/v1/runs/{id}/attempts/enumerate", RoleEnum.Viewer, 200, "List request attempts. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(RequestAttemptFilter), ResponseType = typeof(EnumerationResult<RequestAttempt>)
            },
            new ApiRoute("Trace", "GET", "/api/v1/runs/{id}/tool-calls", RoleEnum.Viewer, 200, "List tool calls.", new List<string> { "notFound" })
            {
                QueryType = typeof(ToolCallRecordFilter), ResponseType = typeof(EnumerationResult<ToolCallRecord>)
            },
            new ApiRoute("Trace", "POST", "/api/v1/runs/{id}/tool-calls/enumerate", RoleEnum.Viewer, 200, "List tool calls. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(ToolCallRecordFilter), ResponseType = typeof(EnumerationResult<ToolCallRecord>)
            },
            new ApiRoute("Trace", "GET", "/api/v1/runs/{id}/commands", RoleEnum.Viewer, 200, "List workspace commands.", new List<string> { "notFound" })
            {
                QueryType = typeof(WorkspaceCommandFilter), ResponseType = typeof(EnumerationResult<WorkspaceCommand>)
            },
            new ApiRoute("Trace", "POST", "/api/v1/runs/{id}/commands/enumerate", RoleEnum.Viewer, 200, "List workspace commands. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(WorkspaceCommandFilter), ResponseType = typeof(EnumerationResult<WorkspaceCommand>)
            },
            new ApiRoute("Trace", "GET", "/api/v1/runs/{id}/file-changes", RoleEnum.Viewer, 200, "List file changes.", new List<string> { "notFound" })
            {
                QueryType = typeof(FileChangeFilter), ResponseType = typeof(EnumerationResult<FileChange>)
            },
            new ApiRoute("Trace", "POST", "/api/v1/runs/{id}/file-changes/enumerate", RoleEnum.Viewer, 200, "List file changes. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(FileChangeFilter), ResponseType = typeof(EnumerationResult<FileChange>)
            },
            new ApiRoute("Trace", "GET", "/api/v1/runs/{id}/judge-votes", RoleEnum.Viewer, 200, "List judge votes.", new List<string> { "notFound" })
            {
                QueryType = typeof(JudgeVoteFilter), ResponseType = typeof(EnumerationResult<JudgeVote>)
            },
            new ApiRoute("Trace", "POST", "/api/v1/runs/{id}/judge-votes/enumerate", RoleEnum.Viewer, 200, "List judge votes. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(JudgeVoteFilter), ResponseType = typeof(EnumerationResult<JudgeVote>)
            },
            new ApiRoute("Trace", "GET", "/api/v1/runs/{id}/sessions", RoleEnum.Viewer, 200, "List conversations.", new List<string> { "notFound" })
            {
                QueryType = typeof(TrialSessionFilter), ResponseType = typeof(EnumerationResult<TrialSession>)
            },
            new ApiRoute("Trace", "POST", "/api/v1/runs/{id}/sessions/enumerate", RoleEnum.Viewer, 200, "List conversations. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(TrialSessionFilter), ResponseType = typeof(EnumerationResult<TrialSession>)
            },
            new ApiRoute("Trace", "GET", "/api/v1/runs/{id}/turns", RoleEnum.Viewer, 200, "List turns.", new List<string> { "notFound" })
            {
                QueryType = typeof(TurnFilter), ResponseType = typeof(EnumerationResult<Turn>)
            },
            new ApiRoute("Trace", "POST", "/api/v1/runs/{id}/turns/enumerate", RoleEnum.Viewer, 200, "List turns. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(TurnFilter), ResponseType = typeof(EnumerationResult<Turn>)
            },
            new ApiRoute("Trace", "GET", "/api/v1/runs/{id}/harness-events", RoleEnum.Viewer, 200, "List harness events.", new List<string> { "notFound" })
            {
                QueryType = typeof(HarnessEventFilter), ResponseType = typeof(EnumerationResult<HarnessEvent>)
            },
            new ApiRoute("Trace", "POST", "/api/v1/runs/{id}/harness-events/enumerate", RoleEnum.Viewer, 200, "List harness events. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(HarnessEventFilter), ResponseType = typeof(EnumerationResult<HarnessEvent>)
            },
            new ApiRoute("Trace", "GET", "/api/v1/trials/{id}", RoleEnum.Viewer, 200, "Read a trial.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Trial)
            },
            new ApiRoute("Trace", "GET", "/api/v1/trials/{id}/timeline", RoleEnum.Viewer, 200, "Everything recorded in a trial, in order of start.", new List<string> { "notFound" })
            {
                QueryType = typeof(EnumerationQuery), ResponseType = typeof(EnumerationResult<TimelineItem>)
            },
            new ApiRoute("Trace", "GET", "/api/v1/requests/{id}", RoleEnum.Viewer, 200, "Read a model request.", new List<string> { "notFound" })
            {
                ResponseType = typeof(ModelRequest)
            },
            new ApiRoute("Trace", "GET", "/api/v1/telemetry/requests", RoleEnum.Viewer, 200, "Search model requests across runs.", new List<string> {  })
            {
                QueryType = typeof(ModelRequestFilter), ResponseType = typeof(EnumerationResult<ModelRequest>)
            },
            new ApiRoute("Trace", "POST", "/api/v1/telemetry/requests/enumerate", RoleEnum.Viewer, 200, "Search model requests across runs. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(ModelRequestFilter), ResponseType = typeof(EnumerationResult<ModelRequest>)
            },
            new ApiRoute("Trace", "GET", "/api/v1/telemetry/tool-calls", RoleEnum.Viewer, 200, "Search tool calls across runs.", new List<string> {  })
            {
                QueryType = typeof(ToolCallRecordFilter), ResponseType = typeof(EnumerationResult<ToolCallRecord>)
            },
            new ApiRoute("Trace", "POST", "/api/v1/telemetry/tool-calls/enumerate", RoleEnum.Viewer, 200, "Search tool calls across runs. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(ToolCallRecordFilter), ResponseType = typeof(EnumerationResult<ToolCallRecord>)
            },
            new ApiRoute("Trace", "GET", "/api/v1/telemetry/commands", RoleEnum.Viewer, 200, "Search workspace commands across runs.", new List<string> {  })
            {
                QueryType = typeof(WorkspaceCommandFilter), ResponseType = typeof(EnumerationResult<WorkspaceCommand>)
            },
            new ApiRoute("Trace", "POST", "/api/v1/telemetry/commands/enumerate", RoleEnum.Viewer, 200, "Search workspace commands across runs. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(WorkspaceCommandFilter), ResponseType = typeof(EnumerationResult<WorkspaceCommand>)
            },
            new ApiRoute("Trace", "GET", "/api/v1/telemetry/checks", RoleEnum.Viewer, 200, "Search checks across runs.", new List<string> {  })
            {
                QueryType = typeof(CheckFilter), ResponseType = typeof(EnumerationResult<Check>)
            },
            new ApiRoute("Trace", "POST", "/api/v1/telemetry/checks/enumerate", RoleEnum.Viewer, 200, "Search checks across runs. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(CheckFilter), ResponseType = typeof(EnumerationResult<Check>)
            },
            new ApiRoute("Trace", "GET", "/api/v1/payloads/{id}", RoleEnum.Viewer, 200, "Read the size, hash and type of a payload.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Payload)
            },
            new ApiRoute("Trace", "GET", "/api/v1/payloads/{id}/content", RoleEnum.Viewer, 200, "Read captured content as an attachment. Recorded in the audit log. Query: offset, length (default and maximum 1 MiB). x-total-bytes holds the full size.", new List<string> { "notFound", "contentForbidden", "contentExpired", "validationFailed" })
            {
                ResponseMediaType = "application/octet-stream"
            },
            new ApiRoute("Analysis", "GET", "/api/v1/baselines", RoleEnum.Viewer, 200, "List baselines.", new List<string> {  })
            {
                QueryType = typeof(BaselineFilter), ResponseType = typeof(EnumerationResult<Baseline>)
            },
            new ApiRoute("Analysis", "POST", "/api/v1/baselines/enumerate", RoleEnum.Viewer, 200, "List baselines. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(BaselineFilter), ResponseType = typeof(EnumerationResult<Baseline>)
            },
            new ApiRoute("Analysis", "POST", "/api/v1/baselines", RoleEnum.TenantAdministrator, 201, "Create a baseline.", new List<string> { "validationFailed", "conflict" })
            {
                BodyType = typeof(BaselineRequest), ResponseType = typeof(Baseline)
            },
            new ApiRoute("Analysis", "GET", "/api/v1/baselines/{id}", RoleEnum.Viewer, 200, "Read a baseline.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Baseline)
            },
            new ApiRoute("Analysis", "PUT", "/api/v1/baselines/{id}", RoleEnum.TenantAdministrator, 200, "Change a baseline. Absent and null fields keep their value; an empty string clears optional text.", new List<string> { "validationFailed", "notFound", "conflict" })
            {
                BodyType = typeof(BaselineRequest), ResponseType = typeof(Baseline)
            },
            new ApiRoute("Analysis", "DELETE", "/api/v1/baselines/{id}", RoleEnum.TenantAdministrator, 204, "Delete a baseline.", new List<string> { "notFound" })
            {
                // No body.
            },
            new ApiRoute("Analysis", "GET", "/api/v1/comparisons", RoleEnum.Viewer, 200, "List comparisons.", new List<string> {  })
            {
                QueryType = typeof(ComparisonFilter), ResponseType = typeof(EnumerationResult<Comparison>)
            },
            new ApiRoute("Analysis", "POST", "/api/v1/comparisons/enumerate", RoleEnum.Viewer, 200, "List comparisons. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(ComparisonFilter), ResponseType = typeof(EnumerationResult<Comparison>)
            },
            new ApiRoute("Analysis", "POST", "/api/v1/comparisons", RoleEnum.TenantAdministrator, 201, "Create a comparison.", new List<string> { "validationFailed", "conflict", "comparisonInvalid" })
            {
                BodyType = typeof(ComparisonRequest), ResponseType = typeof(Comparison)
            },
            new ApiRoute("Analysis", "GET", "/api/v1/comparisons/{id}", RoleEnum.Viewer, 200, "Read a comparison.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Comparison)
            },
            new ApiRoute("Analysis", "GET", "/api/v1/comparisons/{id}/content", RoleEnum.Viewer, 200, "Download a comparison as a file. Query: format, json (default) or markdown.", new List<string> { "notFound", "invalidState", "validationFailed" })
            {
                ResponseMediaType = "application/octet-stream"
            },
            new ApiRoute("Analysis", "PUT", "/api/v1/comparisons/{id}", RoleEnum.TenantAdministrator, 200, "Change a comparison. Absent and null fields keep their value; an empty string clears optional text.", new List<string> { "validationFailed", "notFound", "conflict" })
            {
                BodyType = typeof(ComparisonRequest), ResponseType = typeof(Comparison)
            },
            new ApiRoute("Analysis", "DELETE", "/api/v1/comparisons/{id}", RoleEnum.TenantAdministrator, 204, "Delete a comparison.", new List<string> { "notFound" })
            {
                // No body.
            },
            new ApiRoute("Analysis", "GET", "/api/v1/analytics/leaderboard", RoleEnum.Viewer, 200, "Models with a range of ranks: those that cannot be told apart share it. Runs that do not qualify are listed with their reasons and without a rank.", new List<string> {  })
            {
                QueryType = typeof(AnalyticsFilter), ResponseType = typeof(EnumerationResult<LeaderboardEntry>)
            },
            new ApiRoute("Analysis", "POST", "/api/v1/analytics/leaderboard/enumerate", RoleEnum.Viewer, 200, "Models with a range of ranks: those that cannot be told apart share it. Runs that do not qualify are listed with their reasons and without a rank. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(AnalyticsFilter), ResponseType = typeof(EnumerationResult<LeaderboardEntry>)
            },
            new ApiRoute("Analysis", "GET", "/api/v1/analytics/models", RoleEnum.Viewer, 200, "Speed, use and behavior of the models on the leaderboard, in the tests their places come from.", new List<string> {  })
            {
                QueryType = typeof(AnalyticsFilter), ResponseType = typeof(EnumerationResult<ModelProfile>)
            },
            new ApiRoute("Analysis", "POST", "/api/v1/analytics/models/enumerate", RoleEnum.Viewer, 200, "Speed, use and behavior of the models on the leaderboard, in the tests their places come from. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(AnalyticsFilter), ResponseType = typeof(EnumerationResult<ModelProfile>)
            },
            new ApiRoute("Analysis", "GET", "/api/v1/analytics/test-quality", RoleEnum.Viewer, 200, "How hard each test is for the models, whether it tells good ones from weak ones, and which tests need a look.", new List<string> { "validationFailed" })
            {
                QueryType = typeof(TestQualityFilter), ResponseType = typeof(EnumerationResult<TestQualityEntry>)
            },
            new ApiRoute("Analysis", "POST", "/api/v1/analytics/test-quality/enumerate", RoleEnum.Viewer, 200, "How hard each test is for the models, whether it tells good ones from weak ones, and which tests need a look. Filter in the body.", new List<string> { "validationFailed" })
            {
                BodyType = typeof(TestQualityFilter), ResponseType = typeof(EnumerationResult<TestQualityEntry>)
            },
            new ApiRoute("Analysis", "GET", "/api/v1/analytics/test-sets", RoleEnum.Viewer, 200, "List the versions of the tests that ship with Waffle that finished runs used: the originals and each set of changes. Results are compared only within one.", new List<string> {  })
            {
                QueryType = typeof(EnumerationQuery), ResponseType = typeof(EnumerationResult<TestSetInfo>)
            },
            new ApiRoute("Analysis", "POST", "/api/v1/analytics/test-sets/enumerate", RoleEnum.Viewer, 200, "List the versions of the tests that ship with Waffle that finished runs used: the originals and each set of changes. Results are compared only within one. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(EnumerationQuery), ResponseType = typeof(EnumerationResult<TestSetInfo>)
            },
            new ApiRoute("Analysis", "GET", "/api/v1/analytics/scores", RoleEnum.Viewer, 200, "Scores of runs over time, newest first.", new List<string> {  })
            {
                QueryType = typeof(AnalyticsFilter), ResponseType = typeof(EnumerationResult<ScorePoint>)
            },
            new ApiRoute("Analysis", "POST", "/api/v1/analytics/scores/enumerate", RoleEnum.Viewer, 200, "Scores of runs over time, newest first. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(AnalyticsFilter), ResponseType = typeof(EnumerationResult<ScorePoint>)
            },
            new ApiRoute("Analysis", "GET", "/api/v1/analytics/latency", RoleEnum.Viewer, 200, "Latency by model.", new List<string> {  })
            {
                QueryType = typeof(AnalyticsFilter), ResponseType = typeof(EnumerationResult<LatencyGroup>)
            },
            new ApiRoute("Analysis", "POST", "/api/v1/analytics/latency/enumerate", RoleEnum.Viewer, 200, "Latency by model. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(AnalyticsFilter), ResponseType = typeof(EnumerationResult<LatencyGroup>)
            },
            new ApiRoute("Analysis", "GET", "/api/v1/analytics/usage", RoleEnum.Viewer, 200, "Tokens and cost by day or model.", new List<string> {  })
            {
                QueryType = typeof(AnalyticsFilter), ResponseType = typeof(EnumerationResult<UsageGroup>)
            },
            new ApiRoute("Analysis", "POST", "/api/v1/analytics/usage/enumerate", RoleEnum.Viewer, 200, "Tokens and cost by day or model. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(AnalyticsFilter), ResponseType = typeof(EnumerationResult<UsageGroup>)
            },
            new ApiRoute("Analysis", "GET", "/api/v1/analytics/errors", RoleEnum.Viewer, 200, "Errors by kind and model.", new List<string> {  })
            {
                QueryType = typeof(AnalyticsFilter), ResponseType = typeof(EnumerationResult<ErrorGroup>)
            },
            new ApiRoute("Analysis", "POST", "/api/v1/analytics/errors/enumerate", RoleEnum.Viewer, 200, "Errors by kind and model. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(AnalyticsFilter), ResponseType = typeof(EnumerationResult<ErrorGroup>)
            },
            new ApiRoute("Transfer", "POST", "/api/v1/imports", RoleEnum.TenantAdministrator, 202, "Queue the import of the report file in the request body, plain or gzip. Query: name. The job's runId names the new run, or the existing one when the same report was imported before.", new List<string> { "reportInvalid", "tooLarge" })
            {
                BodyMediaType = "application/json", ResponseType = typeof(Job)
            },
            new ApiRoute("Transfer", "POST", "/api/v1/exports", RoleEnum.TenantAdministrator, 202, "Queue an export.", new List<string> { "validationFailed", "notFound", "contentForbidden" })
            {
                BodyType = typeof(ExportRequest), ResponseType = typeof(Job)
            },
            new ApiRoute("Transfer", "GET", "/api/v1/exports/{id}/content", RoleEnum.TenantAdministrator, 200, "Download the file of a completed export job.", new List<string> { "notFound", "invalidState", "contentExpired" })
            {
                ResponseMediaType = "application/octet-stream"
            },
            new ApiRoute("Transfer", "GET", "/api/v1/jobs", RoleEnum.Viewer, 200, "List jobs.", new List<string> {  })
            {
                QueryType = typeof(JobFilter), ResponseType = typeof(EnumerationResult<Job>)
            },
            new ApiRoute("Transfer", "POST", "/api/v1/jobs/enumerate", RoleEnum.Viewer, 200, "List jobs. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(JobFilter), ResponseType = typeof(EnumerationResult<Job>)
            },
            new ApiRoute("Transfer", "GET", "/api/v1/jobs/{id}", RoleEnum.Viewer, 200, "Read a job.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Job)
            },
            new ApiRoute("Transfer", "POST", "/api/v1/jobs/{id}/cancel", RoleEnum.TenantAdministrator, 202, "Cancel a job.", new List<string> { "notFound", "invalidState" })
            {
                ResponseType = typeof(Job)
            },
            new ApiRoute("Transfer", "POST", "/api/v1/jobs/{id}/retry", RoleEnum.TenantAdministrator, 202, "Queue a failed or cancelled job again.", new List<string> { "notFound", "invalidState" })
            {
                ResponseType = typeof(Job)
            },
            new ApiRoute("Runners", "GET", "/api/v1/runners", RoleEnum.Viewer, 200, "List runners.", new List<string> {  })
            {
                QueryType = typeof(RunnerFilter), ResponseType = typeof(EnumerationResult<Runner>)
            },
            new ApiRoute("Runners", "POST", "/api/v1/runners/enumerate", RoleEnum.Viewer, 200, "List runners. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(RunnerFilter), ResponseType = typeof(EnumerationResult<Runner>)
            },
            new ApiRoute("Runners", "GET", "/api/v1/runners/{id}", RoleEnum.Viewer, 200, "Read a runner.", new List<string> { "notFound" })
            {
                ResponseType = typeof(Runner)
            },
            new ApiRoute("Runners", "GET", "/api/v1/runners/{id}/events", RoleEnum.Viewer, 200, "List events of a runner.", new List<string> { "notFound" })
            {
                QueryType = typeof(RunnerEventFilter), ResponseType = typeof(EnumerationResult<RunnerEvent>)
            },
            new ApiRoute("Runners", "POST", "/api/v1/runners/{id}/events/enumerate", RoleEnum.Viewer, 200, "List events of a runner. Filter in the body.", new List<string> { "notFound" })
            {
                BodyType = typeof(RunnerEventFilter), ResponseType = typeof(EnumerationResult<RunnerEvent>)
            },
            new ApiRoute("Runners", "GET", "/api/v1/runner-enrollments", RoleEnum.TenantAdministrator, 200, "List enrollments, without their tokens.", new List<string> {  })
            {
                QueryType = typeof(RunnerEnrollmentFilter), ResponseType = typeof(EnumerationResult<RunnerEnrollment>)
            },
            new ApiRoute("Runners", "POST", "/api/v1/runner-enrollments/enumerate", RoleEnum.TenantAdministrator, 200, "List enrollments, without their tokens. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(RunnerEnrollmentFilter), ResponseType = typeof(EnumerationResult<RunnerEnrollment>)
            },
            new ApiRoute("Runners", "POST", "/api/v1/runner-enrollments", RoleEnum.TenantAdministrator, 201, "Create a one-time enrollment token.", new List<string> { "validationFailed", "conflict" })
            {
                BodyType = typeof(RunnerEnrollmentRequest), ResponseType = typeof(RunnerEnrollmentResponse)
            },
            new ApiRoute("Runners", "POST", "/api/v1/runner-enrollments/redeem", null, 201, "Exchange a one-time token for the credential of a new runner. waffle runner enroll does this.", new List<string> { "validationFailed", "tokenInvalid", "versionMismatch", "conflict", "tooManyAttempts" })
            {
                BodyType = typeof(RunnerRedeemRequest), ResponseType = typeof(RunnerRedeemResponse)
            },
            new ApiRoute("Runners", "POST", "/api/v1/runners/{id}/revoke", RoleEnum.TenantAdministrator, 200, "Revoke the credential of a runner. Its active runs fail and keep the trials that arrived.", new List<string> { "notFound", "invalidState" })
            {
                ResponseType = typeof(Runner)
            },
            new ApiRoute("Runners", "DELETE", "/api/v1/runners/{id}", RoleEnum.TenantAdministrator, 204, "Delete a revoked runner with its events. Its runs stay.", new List<string> { "notFound", "invalidState" })
            {
                // No body.
            },
            new ApiRoute("History", "GET", "/api/v1/request-history", RoleEnum.TenantAdministrator, 200, "List requests to this server, without headers and bodies.", new List<string> {  })
            {
                QueryType = typeof(RequestHistoryEntryFilter), ResponseType = typeof(EnumerationResult<RequestHistoryEntry>)
            },
            new ApiRoute("History", "POST", "/api/v1/request-history/enumerate", RoleEnum.TenantAdministrator, 200, "List requests to this server, without headers and bodies. Filter in the body.", new List<string> {  })
            {
                BodyType = typeof(RequestHistoryEntryFilter), ResponseType = typeof(EnumerationResult<RequestHistoryEntry>)
            },
            new ApiRoute("History", "GET", "/api/v1/request-history/summary", RoleEnum.TenantAdministrator, 200, "Requests over time. More than 1,000 buckets is an error.", new List<string> { "validationFailed" })
            {
                QueryType = typeof(RequestHistorySummaryQuery), ResponseType = typeof(RequestHistorySummary)
            },
            new ApiRoute("History", "GET", "/api/v1/request-history/{id}", RoleEnum.TenantAdministrator, 200, "Read a request with headers and bodies.", new List<string> { "notFound" })
            {
                ResponseType = typeof(RequestHistoryEntry)
            },
            new ApiRoute("History", "DELETE", "/api/v1/request-history/{id}", RoleEnum.TenantAdministrator, 204, "Delete a request.", new List<string> { "notFound" })
            {
                // No body.
            },
            new ApiRoute("History", "DELETE", "/api/v1/request-history", RoleEnum.TenantAdministrator, 200, "Delete every request that matches the filter. At least one filter is required.", new List<string> { "validationFailed" })
            {
                QueryType = typeof(RequestHistoryEntryFilter), ResponseType = typeof(DeletedResponse)
            }
        };
    }
}
