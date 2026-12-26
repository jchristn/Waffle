namespace Waffle.Server.Core.Transfer
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Jobs;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Results;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Starts imports and exports, and gives finished files back.
    /// </summary>
    public sealed class TransferService
    {
        private readonly IDatabase _Database;
        private readonly ContentStore _Store;
        private readonly ContentService _Content;
        private readonly JobService _Jobs;
        private readonly AuditService _Audit;
        private readonly RestSettings _Settings;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="store">Content store.</param>
        /// <param name="content">Content reader.</param>
        /// <param name="jobs">Jobs.</param>
        /// <param name="audit">Audit log.</param>
        /// <param name="settings">Settings with the upload limit.</param>
        public TransferService(IDatabase database, ContentStore store, ContentService content, JobService jobs, AuditService audit, RestSettings settings)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Store = Require.NotNull(store, nameof(store));
            _Content = Require.NotNull(content, nameof(content));
            _Jobs = Require.NotNull(jobs, nameof(jobs));
            _Audit = Require.NotNull(audit, nameof(audit));
            _Settings = Require.NotNull(settings, nameof(settings));
        }

        /// <summary>Check a report file and queue its import.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="body">Report, plain or gzip.</param>
        /// <param name="name">Name of the run, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Job.</returns>
        public async Task<Job> ImportAsync(Caller caller, byte[] body, string? name, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Require.NotNull(body, nameof(body));
            string? given = String.IsNullOrWhiteSpace(name) ? null : name.Trim();
            if (given?.Length > 256) throw ServerException.Invalid("name", "tooLong", "`name` may have at most 256 characters.");
            byte[] json = await UnpackAsync(body, token).ConfigureAwait(false);
            // The caller learns about a wrong file at once, not from a failed job.
            ReportStore.Parse(json);
            string tenantId = await WriteTenant.FindAsync(_Database, caller, token).ConfigureAwait(false);
            Job job = new Job { TenantId = tenantId, Kind = ImportJob.KindName, CreatedByUserId = caller.User.Id };
            PayloadBatch payloads = new PayloadBatch(_Store, tenantId, null);
            await payloads.AddAsync(json, "application/json", "content", "job", job.Id, "input", token).ConfigureAwait(false);
            WriteBatch batch = new WriteBatch();
            payloads.AddTo(batch);
            await _Database.ApplyAsync(batch, token).ConfigureAwait(false);
            string hash = FileSet.HashOf(json);
            job.Payload = ServerJson.Serialize(new ImportInput { Hash = hash, Name = given });
            Job ret = await _Jobs.EnqueueAsync(job, token).ConfigureAwait(false);
            await _Audit.RecordAsync(caller, "importStarted", "job", ret.Id, given, tenantId: ret.TenantId, token: token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Queue an export.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Runs and format.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Job.</returns>
        public async Task<Job> ExportAsync(Caller caller, ExportRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Require.NotNull(request, nameof(request));
            if (request.RunIds == null || request.RunIds.Count < 1) throw ServerException.Invalid("runIds", "required", "Send at least one run.");
            if (request.RunIds.Count > 100) throw ServerException.Invalid("runIds", "outOfRange", "Send at most 100 runs.");
            string? tenantId = null;
            List<string> names = new List<string>();
            foreach (string id in request.RunIds.Distinct())
            {
                Run run = await _Database.Runs.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("run", id);
                if (run.ReportPayloadId == null) throw ServerException.Invalid("runIds", "noReport", "The run " + run.Name + " has no report yet.", "name", run.Name);
                tenantId ??= run.TenantId;
                names.Add(run.Name);
                if (tenantId != run.TenantId) throw ServerException.Invalid("runIds", "severalTenants", "All runs must belong to one tenant.");
            }
            bool transcripts = request.IncludeTranscripts ?? true;
            if (transcripts && !caller.CanReadContent) throw new ServerException(ErrorCodes.ContentForbidden, "You may not read conversations. Set `includeTranscripts` to false.");
            ExportInput input = new ExportInput { RunIds = request.RunIds.Distinct().ToList(), Format = request.Format ?? ExportFormatEnum.Json, IncludeTranscripts = transcripts, IncludeEvidence = caller.CanReadContent };
            Job ret = await _Jobs.EnqueueAsync(new Job { TenantId = tenantId, Kind = ExportJob.KindName, CreatedByUserId = caller.User.Id, Payload = ServerJson.Serialize(input) }, token).ConfigureAwait(false);
            await _Audit.RecordAsync(caller, "exportStarted", "job", ret.Id, String.Join(", ", names), tenantId: tenantId, token: token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Open the file of an export.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Job.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>File name and description of the file.</returns>
        public async Task<ExportFile> OpenAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Job job = await _Jobs.ReadAsync(caller, id, token).ConfigureAwait(false);
            if (job.Kind != ExportJob.KindName) throw ServerException.NotFound("export", id);
            if (job.State != JobStateEnum.Completed || job.PayloadId == null || job.TenantId == null) throw ServerException.InvalidState(ServerJson.EnumText(job.State), "The export has not completed.");
            Payload payload = await _Database.Payloads.ReadAsync(TenantScope.For(job.TenantId), job.PayloadId, token).ConfigureAwait(false) ?? throw new ServerException(ErrorCodes.ContentExpired, "The file no longer exists.");
            Stream stream = _Content.Open(payload);
            await _Audit.RecordAsync(caller, "exportDownloaded", "job", id, job.FileName, tenantId: job.TenantId, token: token).ConfigureAwait(false);
            return new ExportFile(job.FileName ?? "export", payload, stream);
        }

        private async Task<byte[]> UnpackAsync(byte[] body, CancellationToken token)
        {
            if (body.Length < 1) throw new ServerException(ErrorCodes.ReportInvalid, "The body is empty. Send the report file.");
            if (body.Length < 2 || body[0] != 0x1f || body[1] != 0x8b) return body;
            long limit = Math.Min(_Settings.MaxUploadBytes * 4, 1073741824);
            using GZipStream zip = new GZipStream(new MemoryStream(body, false), CompressionMode.Decompress);
            using MemoryStream ret = new MemoryStream();
            byte[] buffer = new byte[81920];
            try
            {
                int count;
                while ((count = await zip.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
                {
                    if (ret.Length + count > limit) throw new ServerException(ErrorCodes.TooLarge, "The unpacked report is larger than " + limit + " bytes.");
                    ret.Write(buffer, 0, count);
                }
            }
            catch (InvalidDataException e)
            {
                throw new ServerException(ErrorCodes.ReportInvalid, "The file is not a readable gzip file.", null, null, e);
            }
            return ret.ToArray();
        }
    }
}
