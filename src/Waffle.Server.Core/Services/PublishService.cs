namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Runtime.InteropServices;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Results;
    using Waffle.Server.Core.Security;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Publishes completed Waffle benchmark runs (stripped of raw transcripts) to waffletest.com.
    /// </summary>
    public sealed class PublishService
    {
        private readonly IDatabase _Database;
        private readonly ReportStore _Reports;
        private readonly SettingsManager _Settings;
        private readonly LoggingModule _Logging;
        private readonly HttpClient _Http;

        /// <summary>
        /// Instantiate PublishService.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="reports">Report store.</param>
        /// <param name="settings">Live settings manager.</param>
        /// <param name="logging">Logger.</param>
        /// <param name="httpClient">Optional HTTP client.</param>
        public PublishService(
            IDatabase database,
            ReportStore reports,
            SettingsManager settings,
            LoggingModule logging,
            HttpClient? httpClient = null)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Reports = Require.NotNull(reports, nameof(reports));
            _Settings = Require.NotNull(settings, nameof(settings));
            _Logging = Require.NotNull(logging, nameof(logging));
            _Http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        }

        /// <summary>
        /// Return non-secret waffletest.com publishing status and sign-up link.
        /// </summary>
        /// <param name="caller">Authenticated caller.</param>
        /// <returns>PublishingStatusResponse.</returns>
        public PublishingStatusResponse Status(Caller caller)
        {
            Require.NotNull(caller, nameof(caller));
            PublishingSettings cfg = _Settings.Current.Publishing;
            string endpoint = cfg.Endpoint.TrimEnd('/');
            return new PublishingStatusResponse
            {
                Enabled = cfg.Enabled,
                Configured = !String.IsNullOrWhiteSpace(cfg.ApiKey),
                AutoPublishAll = cfg.AutoPublishAll,
                Endpoint = endpoint,
                SignupUrl = endpoint + "/signup",
                Visibility = cfg.Visibility
            };
        }

        /// <summary>
        /// Publish one stored Waffle run to waffletest.com (or configured WaffleSaaS endpoint).
        /// </summary>
        /// <param name="caller">Authenticated caller (TenantAdministrator or higher).</param>
        /// <param name="runId">Local run identifier.</param>
        /// <param name="request">Optional per-publish overrides.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>PublishRunToSaaSResponse.</returns>
        public async Task<PublishRunToSaaSResponse> PublishRunAsync(
            Caller caller,
            string runId,
            PublishRunToSaaSRequest? request,
            CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Require.NotBlank(runId, nameof(runId));

            Run? run = await _Database.Runs.ReadAsync(caller.Scope, runId, token).ConfigureAwait(false);
            if (run == null) throw ServerException.NotFound("run", runId);

            return await PublishStoredRunAsync(run, request, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Auto-publish a completed run when publishing.enabled and publishing.autoPublishAll are true.
        /// Never throws out of background completion hooks.
        /// </summary>
        /// <param name="run">Completed run.</param>
        /// <param name="token">Cancellation token.</param>
        public async Task TryAutoPublishAsync(Run run, CancellationToken token = default)
        {
            Require.NotNull(run, nameof(run));
            PublishingSettings cfg = _Settings.Current.Publishing;
            if (!cfg.Enabled || !cfg.AutoPublishAll || String.IsNullOrWhiteSpace(cfg.ApiKey)) return;
            if (run.State != RunStateEnum.Completed || run.ReportPayloadId == null) return;

            try
            {
                PublishRunToSaaSResponse res = await PublishStoredRunAsync(run, null, token).ConfigureAwait(false);
                if (res.Published)
                {
                    _Logging.Info("[Publishing] Auto-published run " + run.Id + " to " + res.PublicUrl);
                }
                else
                {
                    _Logging.Warn("[Publishing] Auto-publish skipped/failed for " + run.Id + ": " + res.Error);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _Logging.Warn("[Publishing] Auto-publish error for " + run.Id + ": " + ex.Message);
            }
        }

        private async Task<PublishRunToSaaSResponse> PublishStoredRunAsync(
            Run run,
            PublishRunToSaaSRequest? request,
            CancellationToken token)
        {
            PublishingSettings cfg = _Settings.Current.Publishing;
            string endpoint = !String.IsNullOrWhiteSpace(request?.Endpoint) ? request.Endpoint.Trim().TrimEnd('/') : cfg.Endpoint.TrimEnd('/');
            string apiKey = cfg.ApiKey;

            if (String.IsNullOrWhiteSpace(apiKey))
            {
                return new PublishRunToSaaSResponse
                {
                    RunId = run.Id,
                    Published = false,
                    Endpoint = endpoint,
                    Error = "Configure publishing.apiKey in Settings before publishing to waffletest.com."
                };
            }

            if (run.ReportPayloadId == null)
            {
                throw ServerException.Invalid("runId", "invalid", "The run does not have a completed report to publish.");
            }

            // Read transcript-stripped report JSON directly from ReportStore.
            byte[] reportBytes = await _Reports.ReadAsync(run, false, false, token).ConfigureAwait(false);
            using JsonDocument reportDoc = JsonDocument.Parse(reportBytes);

            string visibility = !String.IsNullOrWhiteSpace(request?.Visibility) ? request.Visibility.Trim() : cfg.Visibility;
            string? label = !String.IsNullOrWhiteSpace(request?.Label) ? request.Label.Trim() : (String.IsNullOrWhiteSpace(cfg.Label) ? null : cfg.Label);
            string? gpuModel = !String.IsNullOrWhiteSpace(request?.GpuModel) ? request.GpuModel.Trim() : (String.IsNullOrWhiteSpace(cfg.GpuModel) ? null : cfg.GpuModel);
            double? gpuVramGb = request?.GpuVramGb ?? (cfg.GpuVramGb > 0 ? cfg.GpuVramGb : null);
            string? hostingType = !String.IsNullOrWhiteSpace(request?.HostingType) ? request.HostingType.Trim() : (cfg.HostingType == "Unknown" ? null : cfg.HostingType);

            Dictionary<string, object?> hw = new Dictionary<string, object?>
            {
                { "os", RuntimeInformation.OSDescription },
                { "cpuCores", Environment.ProcessorCount }
            };
            if (!String.IsNullOrWhiteSpace(gpuModel)) hw["gpuModel"] = gpuModel;
            if (gpuVramGb.HasValue && gpuVramGb.Value > 0) hw["gpuVramGb"] = gpuVramGb.Value;
            if (!String.IsNullOrWhiteSpace(hostingType)) hw["hostingType"] = hostingType;

            Dictionary<string, object?> payload = new Dictionary<string, object?>
            {
                { "visibility", visibility },
                { "label", label },
                { "notes", request?.Notes },
                { "hardware", hw },
                { "report", reportDoc.RootElement.Clone() }
            };

            string payloadJson = JsonSerializer.Serialize(payload);
            using HttpRequestMessage httpReq = new HttpRequestMessage(HttpMethod.Post, endpoint + "/v1.0/runs/publish");
            httpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            httpReq.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            httpReq.Content = new StringContent(payloadJson, Encoding.UTF8, "application/json");

            using HttpResponseMessage httpResp = await _Http.SendAsync(httpReq, token).ConfigureAwait(false);
            string respBody = await httpResp.Content.ReadAsStringAsync(token).ConfigureAwait(false);
            if (!httpResp.IsSuccessStatusCode)
            {
                return new PublishRunToSaaSResponse
                {
                    RunId = run.Id,
                    Published = false,
                    Endpoint = endpoint,
                    Error = "HTTP " + (int)httpResp.StatusCode + ": " + respBody
                };
            }

            string? remoteId = null;
            string? publicUrl = null;
            try
            {
                using JsonDocument respDoc = JsonDocument.Parse(respBody);
                JsonElement root = respDoc.RootElement;
                if (root.TryGetProperty("run", out JsonElement runEl) && runEl.TryGetProperty("id", out JsonElement idEl))
                {
                    remoteId = idEl.GetString();
                }

                if (root.TryGetProperty("publicUrl", out JsonElement urlEl))
                {
                    publicUrl = urlEl.GetString();
                }
            }
            catch (JsonException)
            {
            }

            return new PublishRunToSaaSResponse
            {
                RunId = run.Id,
                Published = true,
                Endpoint = endpoint,
                RemoteRunId = remoteId,
                PublicUrl = publicUrl
            };
        }
    }
}
