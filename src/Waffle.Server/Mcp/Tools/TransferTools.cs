namespace Waffle.Server.Mcp.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Transfer;

    /// <summary>
    /// Tools that move reports in and out, and follow background jobs.
    /// </summary>
    internal static class TransferTools
    {
        private const string _Group = "Import, export and jobs";

        /// <summary>
        /// Every tool of the group.
        /// </summary>
        /// <returns>Tools.</returns>
        public static IEnumerable<McpTool> All()
        {
            yield return new McpTool(_Group, "waffle_import_report", "Import a report", RoleEnum.TenantAdministrator,
                "Stores a report of waffle run, or of another server, as a run. Returns a job, whose runId names the run when it has completed. A report that was imported before gives the run that exists.",
                new List<McpParameter>
                {
                    McpParameter.Json("report", "The report, as the JSON that waffle run --output wrote or waffle_get_run_report returned.", true),
                    McpParameter.Text("name", "Name of the run. Default: made from the report.", 256),
                    McpParameter.Id("tenantId", "Tenant for the new record. Only a system administrator of a server with several tenants needs it.", false)
                },
                ImportAsync)
            {
                Changes = true, Errors = new List<string> { ErrorCodes.ReportInvalid, ErrorCodes.TooLarge, ErrorCodes.TenantNotFound }
            };
            yield return new McpTool(_Group, "waffle_export_runs", "Export runs", RoleEnum.TenantAdministrator,
                "Starts a job that writes the reports of runs into one file. When the job has completed, waffle_get_export returns the file.",
                new List<McpParameter>
                {
                    McpParameter.Texts("runIds", "Runs with results, from waffle_enumerate_runs.", 100, 64, true),
                    McpParameter.Choice("format", "Format of the file. Default: json.", Enum.GetValues<ExportFormatEnum>().Select(v => ServerJson.EnumText(v)).ToList()),
                    McpParameter.Flag("includeTranscripts", "Whether the file holds the captured conversations. Default: true.")
                },
                async call => McpShape.Object(await call.Services.Transfer.ExportAsync(call.Caller, call.To<ExportRequest>(), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.ContentForbidden }
            };
            yield return new McpTool(_Group, "waffle_get_export", "Get an exported file", RoleEnum.TenantAdministrator,
                "Returns the file of a completed export in parts. Text comes as text, and a zip file as base64. Each call is recorded in the audit log.",
                new List<McpParameter>
                {
                    McpParameter.Id("jobId", "Job, from waffle_export_runs."),
                    McpParameter.Whole("offset", "First byte to return.", 0, Int32.MaxValue, 0),
                    McpParameter.Whole("length", "Most bytes to return.", 4, TraceTools.MaxContent, 16384)
                },
                ExportAsync)
            {
                HasContent = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidState, ErrorCodes.ContentExpired }
            };
            yield return McpLists.Create<JobFilter, Job>(_Group, "waffle_enumerate_jobs", "List background jobs",
                "Lists background jobs, such as imports and exports, with state, progress and error, newest first.",
                new List<McpParameter> { McpParameter.Text("kind", "Only this kind, such as import or export.", 64), McpParameter.Choice("state", "Only jobs in this state.", Enum.GetValues<JobStateEnum>().Select(v => ServerJson.EnumText(v)).ToList()), McpParameter.Id("runId", "Only jobs of this run.", false) }.Concat(McpLists.Common(new string[] { "created" }, null)).ToList(),
                Array.Empty<string>(), new string[] { "id", "kind", "state", "progressDone", "progressTotal", "attempts", "maxAttempts", "runId", "fileName", "errorCode", "errorMessage", "createdUtc", "completedUtc" }, "waffle_get_record with kind job returns one job.", false,
                (call, filter) => call.Services.Jobs.ListAsync(call.Caller, filter, call.Token), false, RoleEnum.Viewer);
            yield return new McpTool(_Group, "waffle_cancel_job", "Cancel a job", RoleEnum.TenantAdministrator,
                "Cancels a background job that waits or runs. waffle_retry_job queues it again.",
                new List<McpParameter>
                {
                    McpParameter.Id("jobId", "Job, from waffle_enumerate_jobs.")
                },
                async call => McpShape.Object(await call.Services.Jobs.CancelAsync(call.Caller, call.Id("jobId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Destructive = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidState }
            };
            yield return new McpTool(_Group, "waffle_retry_job", "Repeat a job", RoleEnum.TenantAdministrator,
                "Queues a job that failed or was cancelled again.",
                new List<McpParameter>
                {
                    McpParameter.Id("jobId", "Job, from waffle_enumerate_jobs.")
                },
                async call => McpShape.Object(await call.Services.Jobs.RetryAsync(call.Caller, call.Id("jobId"), call.Token).ConfigureAwait(false)))
            {
                Changes = true, Errors = new List<string> { ErrorCodes.NotFound, ErrorCodes.InvalidState }
            };
        }

        private static async Task<JsonObject> ImportAsync(McpCall call)
        {
            byte[] report = Encoding.UTF8.GetBytes(call.Arguments["report"]!.ToJsonString());
            return McpShape.Object(await call.Services.Transfer.ImportAsync(await call.InTenantAsync().ConfigureAwait(false), report, call.Text("name"), call.Token).ConfigureAwait(false));
        }

        private static async Task<JsonObject> ExportAsync(McpCall call)
        {
            ExportFile file = await call.Services.Transfer.OpenAsync(call.Caller, call.Id("jobId"), call.Token).ConfigureAwait(false);
            await using System.IO.Stream stream = file.Content;
            long offset = Math.Min(call.Whole("offset"), file.Payload.SizeBytes);
            byte[] part = new byte[(int)Math.Min(call.Whole("length"), file.Payload.SizeBytes - offset)];
            byte[] skipped = new byte[81920];
            // The stored file may be packed, and then its stream only goes forward.
            for (long left = offset; left > 0;)
            {
                int count = await stream.ReadAsync(skipped.AsMemory(0, (int)Math.Min(left, skipped.Length)), call.Token).ConfigureAwait(false);
                if (count < 1) throw new System.IO.EndOfStreamException("The stored file is shorter than its record says.");
                left -= count;
            }
            await stream.ReadExactlyAsync(part, call.Token).ConfigureAwait(false);
            JsonObject ret = new JsonObject { ["jobId"] = call.Id("jobId"), ["fileName"] = file.FileName, ["contentType"] = file.Payload.ContentType };
            return TraceTools.Part(ret, part, offset, file.Payload.SizeBytes);
        }
    }
}
