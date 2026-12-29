namespace Waffle.Server.Routes
{
    using System;
    using System.Globalization;
    using System.Collections.Generic;
    using System.Text;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Http;

    /// <summary>
    /// Subjects, judges, secrets, catalog, suites, packs and profiles.
    /// </summary>
    public static class CatalogRoutes
    {
        /// <summary>
        /// Bind the handlers.
        /// </summary>
        /// <param name="map">Handlers.</param>
        /// <param name="services">Services.</param>
        public static void Bind(HandlerMap map, ServerServices services)
        {
            Require.NotNull(map, nameof(map));
            Require.NotNull(services, nameof(services));
            SubjectService subjects = services.Subjects;
            map.BindList<SubjectFilter, Subject>("/api/v1/subjects", (c, f) => subjects.ListSubjectsAsync(c.Caller, f, c.Token));
            map.Bind("POST /api/v1/subjects", c => subjects.CreateSubjectAsync(c.Caller, c.Read<SubjectRequest>(), c.Token));
            map.Bind("POST /api/v1/subjects/models", c => subjects.ListEndpointModelsAsync(c.Caller, c.Read<SubjectModelsRequest>(), c.Token));
            map.Bind("GET /api/v1/subjects/{id}", c => subjects.ReadSubjectAsync(c.Caller, c.Id, c.Token));
            map.Bind("PUT /api/v1/subjects/{id}", c => subjects.UpdateSubjectAsync(c.Caller, c.Id, c.Read<SubjectRequest>(), c.Token));
            map.BindEmpty("DELETE /api/v1/subjects/{id}", c => subjects.DeleteSubjectAsync(c.Caller, c.Id, c.Token));
            map.Bind("POST /api/v1/subjects/{id}/test", c => subjects.TestSubjectAsync(c.Caller, c.Id, c.Token));
            map.Bind("GET /api/v1/subjects/{id}/models", c => subjects.ListModelsAsync(c.Caller, c.Id, c.Filter<EnumerationQuery>(), c.Token));

            map.BindList<JudgeFilter, Judge>("/api/v1/judges", (c, f) => subjects.ListJudgesAsync(c.Caller, f, c.Token));
            map.Bind("POST /api/v1/judges", c => subjects.CreateJudgeAsync(c.Caller, c.Read<JudgeRequestBody>(), c.Token));
            map.Bind("GET /api/v1/judges/{id}", c => subjects.ReadJudgeAsync(c.Caller, c.Id, c.Token));
            map.Bind("PUT /api/v1/judges/{id}", c => subjects.UpdateJudgeAsync(c.Caller, c.Id, c.Read<JudgeRequestBody>(), c.Token));
            map.BindEmpty("DELETE /api/v1/judges/{id}", c => subjects.DeleteJudgeAsync(c.Caller, c.Id, c.Token));

            map.BindList<SecretFilter, Secret>("/api/v1/secrets", (c, f) => subjects.ListSecretsAsync(c.Caller, f, c.Token));
            map.Bind("POST /api/v1/secrets", c => subjects.CreateSecretAsync(c.Caller, c.Read<SecretRequest>(), c.Token));
            map.Bind("GET /api/v1/secrets/{id}", c => subjects.ReadSecretAsync(c.Caller, c.Id, c.Token));
            map.Bind("PUT /api/v1/secrets/{id}", c => subjects.UpdateSecretAsync(c.Caller, c.Id, c.Read<SecretRequest>(), c.Token));
            map.BindEmpty("DELETE /api/v1/secrets/{id}", c => subjects.DeleteSecretAsync(c.Caller, c.Id, c.Token));

            CatalogService catalog = services.Catalog;
            map.BindList<EnumerationQuery, DimensionInfo>("/api/v1/dimensions", (c, f) => catalog.ListDimensionsAsync(f, c.Token));
            map.BindList<TemplateFilter, TemplateInfo>("/api/v1/templates", (c, f) => catalog.ListTemplatesAsync(c.Caller, f, c.Token));
            map.Bind("POST /api/v1/templates/{id}/preview", c => catalog.PreviewAsync(c.Caller, c.Id, c.Read<TemplatePreviewRequest>(), c.Token));
            TestService tests = services.Tests;
            map.Bind("POST /api/v1/templates/{id}/copy", c => tests.CopyAsync(c.Caller, c.Id, c.Read<TestCopyRequest>(), c.Token));
            map.Bind("POST /api/v1/tests/patterns", c => tests.PatternsAsync(c.Caller, c.Read<TestPatternRequest>(), c.Token));
            map.Bind("POST /api/v1/tests/check", c => tests.CheckAsync(c.Caller, c.Read<TestCheckRequest>(), c.Token));
            map.Bind("POST /api/v1/suites/{id}/tests", c => tests.CreateAsync(c.Caller, c.Id, c.Read<TestRequest>(), c.Token));
            map.Bind("GET /api/v1/suites/{id}/tests/{testId}", c => tests.ReadAsync(c.Caller, c.Id, c.Parameter("testId"), c.Token));
            map.Bind("PUT /api/v1/suites/{id}/tests/{testId}", c => tests.UpdateAsync(c.Caller, c.Id, c.Parameter("testId"), c.Read<TestRequest>(), c.Token));
            map.BindEmpty("DELETE /api/v1/suites/{id}/tests/{testId}", c => tests.DeleteAsync(c.Caller, c.Id, c.Parameter("testId"), Query(c, "suiteHash"), c.Token));
            // The services of these routes follow. The types and rules are final.
            TestCaseService cases = services.TestCases;
            TestBulkService bulk = services.TestBulk;
            map.BindList<TestCaseFilter, TestCaseInfo>("/api/v1/suites/{id}/tests/{testId}/cases", (c, f) => cases.ListAsync(c.Caller, c.Id, c.Parameter("testId"), f, c.Token));
            map.Bind("POST /api/v1/suites/{id}/tests/{testId}/cases", c => cases.AddAsync(c.Caller, c.Id, c.Parameter("testId"), c.Read<TestCaseRequest>(), c.Token));
            map.Bind("POST /api/v1/suites/{id}/tests/{testId}/cases/bulk", c => cases.BulkAsync(c.Caller, c.Id, c.Parameter("testId"), c.Read<TestCaseBulkRequest>(), c.Token));
            map.Bind("GET /api/v1/suites/{id}/tests/{testId}/cases/{key}", c => cases.ReadAsync(c.Caller, c.Id, c.Parameter("testId"), c.Parameter("key"), Number(c, "seed"), c.Token));
            map.Bind("PUT /api/v1/suites/{id}/tests/{testId}/cases/{key}", c => cases.UpdateAsync(c.Caller, c.Id, c.Parameter("testId"), c.Parameter("key"), c.Read<TestCaseUpdateRequest>(), c.Token));
            map.Bind("DELETE /api/v1/suites/{id}/tests/{testId}/cases/{key}", c => cases.DeleteAsync(c.Caller, c.Id, c.Parameter("testId"), c.Parameter("key"), Query(c, "testHash"), Flag(c, "restore"), c.Token));
            map.Bind("PUT /api/v1/suites/{id}/tests/{testId}/changes", c => cases.ChangeAsync(c.Caller, c.Id, c.Parameter("testId"), c.Read<TestChangeRequest>(), c.Token));
            map.Bind("DELETE /api/v1/suites/{id}/tests/{testId}/changes", c => bulk.RestoreAsync(c.Caller, c.Id, c.Parameter("testId"), Query(c, "testHash"), c.Token));
            map.BindList<EnumerationQuery, TestChange>("/api/v1/tests/changes", (c, f) => bulk.ListChangesAsync(c.Caller, f, c.Token));
            map.Bind("GET /api/v1/tests/changes/summary", c => bulk.SummaryAsync(c.Caller, c.Token));
            map.Bind("DELETE /api/v1/tests/changes", c => bulk.RestoreAllAsync(c.Caller, Query(c, "changesHash"), c.Token));
            map.Bind("POST /api/v1/tests/bulk", c => bulk.RunAsync(c.Caller, c.Read<TestBulkRequest>(), c.Token));
            map.BindList<EnumerationQuery, GraderInfo>("/api/v1/graders", (c, f) => Task.FromResult(catalog.ListGraders(f)));
            map.BindList<TelemetryFieldFilter, TelemetryField>("/api/v1/telemetry/catalog", (c, f) => Task.FromResult(catalog.ListTelemetryFields(f)));

            map.BindList<SuiteFilter, Suite>("/api/v1/suites", (c, f) => catalog.ListSuitesAsync(c.Caller, f, c.Token));
            map.Bind("POST /api/v1/suites", c => catalog.CreateSuiteAsync(c.Caller, c.Read<SuiteRequest>(), c.Token));
            map.Bind("GET /api/v1/suites/{id}", c => catalog.ReadSuiteAsync(c.Caller, c.Id, c.Token));
            map.Bind("PUT /api/v1/suites/{id}", c => catalog.UpdateSuiteAsync(c.Caller, c.Id, c.Read<SuiteRequest>(), c.Token));
            map.BindEmpty("DELETE /api/v1/suites/{id}", c => catalog.DeleteSuiteAsync(c.Caller, c.Id, c.Token));
            map.Bind("POST /api/v1/suites/upload", c => catalog.CreateSuiteAsync(c.Caller, Query(c, "name"), Query(c, "description"), Unzip(c, services), c.Token));
            map.Bind("POST /api/v1/suites/validate", c => catalog.ValidateSuiteAsync(c.Read<SuiteRequest>(), c.Token));
            map.Bind("POST /api/v1/suites/{id}/validate", c => catalog.ValidateSuiteAsync(c.Caller, c.Id, c.Token));
            map.BindList<SuiteFileFilter, SuiteFile>("/api/v1/suites/{id}/files", (c, f) => catalog.ListSuiteFilesAsync(c.Caller, c.Id, f, c.Token));
            map.Bind("GET /api/v1/suites/{id}/files/{fileId}", c => catalog.ReadSuiteFileAsync(c.Caller, c.Id, c.Parameter("fileId"), c.Token));

            PackService packs = services.Packs;
            map.Bind("GET /api/v1/packs/{id}/detail", c => packs.ReadAsync(c.Caller, c.Id, c.Token));
            map.Bind("PUT /api/v1/packs/{id}/detail", c => packs.UpdateAsync(c.Caller, c.Id, c.Read<PackChangeRequest>(), c.Token));
            map.Bind("POST /api/v1/packs/check", c => packs.CheckAsync(c.Caller, c.Read<PackCheckRequest>(), c.Token));
            map.Bind("POST /api/v1/packs/{id}/copy", c => packs.CopyAsync(c.Caller, c.Id, c.Read<PackCopyRequest>(), c.Token));
            map.Bind("POST /api/v1/packs/{id}/tasks", c => packs.CreateTaskAsync(c.Caller, c.Id, c.Read<PackTaskRequest>(), c.Token));
            map.Bind("GET /api/v1/packs/{id}/tasks/{taskId}", c => packs.ReadTaskAsync(c.Caller, c.Id, c.Parameter("taskId"), c.Token));
            map.Bind("PUT /api/v1/packs/{id}/tasks/{taskId}", c => packs.UpdateTaskAsync(c.Caller, c.Id, c.Parameter("taskId"), c.Read<PackTaskRequest>(), c.Token));
            map.BindEmpty("DELETE /api/v1/packs/{id}/tasks/{taskId}", c => packs.DeleteTaskAsync(c.Caller, c.Id, c.Parameter("taskId"), Query(c, "packHash"), Flag(c, "deleteFiles"), c.Token));
            map.Bind("POST /api/v1/packs/{id}/tasks/{taskId}/copy", c => packs.CopyTaskAsync(c.Caller, c.Id, c.Parameter("taskId"), c.Read<PackTaskCopyRequest>(), c.Token));
            map.Bind("GET /api/v1/packs/{id}/archive", async c =>
            {
                KeyValuePair<string, byte[]> archive = await packs.ArchiveAsync(c.Caller, c.Id, c.Token).ConfigureAwait(false);
                return ApiContent.From(archive.Value, "application/zip").AsAttachment(archive.Key + ".zip");
            });
            map.BindList<PackFilter, Pack>("/api/v1/packs", (c, f) => catalog.ListPacksAsync(c.Caller, f, c.Token));
            map.Bind("POST /api/v1/packs", c => catalog.CreatePackAsync(c.Caller, c.Read<PackRequest>(), c.Token));
            map.Bind("GET /api/v1/packs/{id}", c => catalog.ReadPackAsync(c.Caller, c.Id, c.Token));
            map.Bind("PUT /api/v1/packs/{id}", c => catalog.UpdatePackAsync(c.Caller, c.Id, c.Read<PackRequest>(), c.Token));
            map.BindEmpty("DELETE /api/v1/packs/{id}", c => catalog.DeletePackAsync(c.Caller, c.Id, c.Token));
            map.Bind("POST /api/v1/packs/upload", c => catalog.CreatePackAsync(c.Caller, Query(c, "name"), Query(c, "description"), Unzip(c, services), c.Token));
            map.Bind("POST /api/v1/packs/validate", c => Task.FromResult(catalog.ValidatePack(c.Read<PackRequest>())));
            map.Bind("POST /api/v1/packs/{id}/validate", c => catalog.ValidatePackAsync(c.Caller, c.Id, c.Token));
            map.BindList<PackFileFilter, PackFile>("/api/v1/packs/{id}/files", (c, f) => catalog.ListPackFilesAsync(c.Caller, c.Id, f, c.Token));
            map.Bind("GET /api/v1/packs/{id}/files/{fileId}", async c =>
            {
                PackFile file = await catalog.ReadPackFileAsync(c.Caller, c.Id, c.Parameter("fileId"), c.Token).ConfigureAwait(false);
                byte[] content = file.PayloadId == null ? await packs.BytesAsync(c.Caller, c.Id, file.Path, c.Token).ConfigureAwait(false) : await services.Contents.ReadAllAsync(file.TenantId, file.PayloadId, c.Token).ConfigureAwait(false) ?? Array.Empty<byte>();
                return ApiContent.From(content, "application/octet-stream").AsAttachment(file.Path.Substring(file.Path.LastIndexOf('/') + 1));
            });

            ProfileService profiles = services.Profiles;
            map.BindList<ProfileFilter, Profile>("/api/v1/profiles", (c, f) => profiles.ListAsync(c.Caller, f, c.Token));
            map.Bind("POST /api/v1/profiles", c => profiles.CreateAsync(c.Caller, c.Read<ProfileRequest>(), c.Token));
            map.Bind("GET /api/v1/profiles/{id}", c => profiles.ReadAsync(c.Caller, c.Id, c.Token));
            map.Bind("PUT /api/v1/profiles/{id}", c => profiles.UpdateAsync(c.Caller, c.Id, c.Read<ProfileRequest>(), c.Token));
            map.BindEmpty("DELETE /api/v1/profiles/{id}", c => profiles.DeleteAsync(c.Caller, c.Id, c.Token));
            map.Bind("POST /api/v1/profiles/validate", c => Task.FromResult(ProfileService.Validate(c.Read<ProfileRequest>())));
            map.Bind("POST /api/v1/profiles/resolve", c => profiles.ResolveAsync(c.Caller, c.Read<ProfileResolveRequest>(), c.Token));
        }

        private static int? Number(ApiCall call, string name)
        {
            string? value = Query(call, name);
            if (String.IsNullOrEmpty(value)) return null;
            return Int32.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int ret) ? ret : throw ServerException.Invalid(name, "invalid", "`" + name + "` must be a whole number.");
        }

        private static bool Flag(ApiCall call, string name)
        {
            string? value = Query(call, name);
            return !String.IsNullOrEmpty(value) && (Boolean.TryParse(value, out bool ret) ? ret : throw ServerException.Invalid(name, "invalid", "`" + name + "` must be true or false."));
        }

        private static string? Query(ApiCall call, string name)
        {
            return call.Query.TryGetValue(name, out string? value) ? value : null;
        }

        private static FileSet Unzip(ApiCall call, ServerServices services)
        {
            return FileSet.FromZip(call.Body, services.Settings.Current.Rest.MaxUploadBytes);
        }
    }
}
