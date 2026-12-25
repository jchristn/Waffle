namespace Waffle.Server.Core.Transfer
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Reporting;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Jobs;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Results;

    /// <summary>
    /// Writes reports to a file: the report itself for one run, a zip file for several.
    /// </summary>
    public sealed class ExportJob : IJobHandler
    {
        /// <summary>
        /// Name of the kind.
        /// </summary>
        public const string KindName = "export";

        private readonly IDatabase _Database;
        private readonly ContentStore _Store;
        private readonly ReportStore _Reports;

        /// <inheritdoc />
        public string Kind
        {
            get { return KindName; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="store">Content store.</param>
        /// <param name="reports">Report store.</param>
        public ExportJob(IDatabase database, ContentStore store, ReportStore reports)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Store = Require.NotNull(store, nameof(store));
            _Reports = Require.NotNull(reports, nameof(reports));
        }

        /// <inheritdoc />
        public async Task RunAsync(JobContext context, CancellationToken token)
        {
            Require.NotNull(context, nameof(context));
            ExportInput input = context.Input<ExportInput>();
            string tenantId = context.Job.TenantId ?? throw new InvalidOperationException("An export needs a tenant.");
            string extension = input.Format == ExportFormatEnum.Markdown ? ".md" : ".json";
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            byte[] file = Array.Empty<byte>();
            using MemoryStream memory = new MemoryStream();
            using (ZipArchive? zip = input.RunIds.Count > 1 ? new ZipArchive(memory, ZipArchiveMode.Create, true) : null)
            {
                for (int i = 0; i < input.RunIds.Count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    context.Progress(i, input.RunIds.Count);
                    Run run = await _Database.Runs.ReadAsync(TenantScope.For(tenantId), input.RunIds[i], token).ConfigureAwait(false) ?? throw ServerException.NotFound("run", input.RunIds[i]);
                    byte[] json = await _Reports.ReadAsync(run, input.IncludeTranscripts, input.IncludeEvidence, token).ConfigureAwait(false);
                    byte[] content = input.Format == ExportFormatEnum.Markdown ? Encoding.UTF8.GetBytes(MarkdownReportWriter.Render(ReportStore.Parse(json))) : json;
                    string name = FileName(run.Name);
                    if (!names.Add(name)) names.Add(name = name + "-" + run.Id);
                    if (zip == null)
                    {
                        file = content;
                        context.Job.FileName = name + extension;
                        context.Job.RunId = run.Id;
                        continue;
                    }
                    using Stream entry = zip.CreateEntry(name + extension, CompressionLevel.Optimal).Open();
                    await entry.WriteAsync(content, token).ConfigureAwait(false);
                }
            }
            if (input.RunIds.Count > 1)
            {
                file = memory.ToArray();
                context.Job.FileName = "waffle-reports.zip";
            }
            string type = input.RunIds.Count > 1 ? "application/zip" : input.Format == ExportFormatEnum.Markdown ? "text/markdown" : "application/json";
            PayloadBatch payloads = new PayloadBatch(_Store, tenantId, null);
            context.Job.PayloadId = await payloads.AddAsync(file, type, "export", "job", context.Job.Id, "file", token).ConfigureAwait(false);
            // A second attempt must not leave a second reference.
            WriteBatch batch = new WriteBatch().ReleaseOwner("job", context.Job.Id);
            payloads.AddTo(batch);
            await _Database.ApplyAsync(batch, token).ConfigureAwait(false);
            context.Progress(input.RunIds.Count, input.RunIds.Count);
        }

        private static string FileName(string name)
        {
            string ret = String.Concat(name.Select(c => Char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' ? c : '-')).Trim('-', '.');
            return ret.Length < 1 ? "report" : ret.Length > 100 ? ret.Substring(0, 100) : ret;
        }
    }
}
