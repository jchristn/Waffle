namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Runtime.InteropServices;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;

    /// <summary>
    /// waffle publish: publish a Waffle JSON benchmark report (without transcripts) to waffletest.com.
    /// </summary>
    public class PublishCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "publish"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Publish a Waffle JSON benchmark report to waffletest.com."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "publish <report.json> [--endpoint <url>] [--api-key <key>] [options]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 1; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return new List<OptionDefinition>
            {
                OptionDefinition.Str("--endpoint", "<url>", "Target WaffleTest SaaS base URL.", "https://waffletest.com"),
                new OptionDefinition { Name = "--api-key", Kind = OptionKindEnum.String, ValueName = "<key>", Help = "Bearer API key (or set WAFFLETEST_API_KEY).", Secret = true },
                OptionDefinition.Str("--visibility", "<mode>", "Run visibility: Public or Unlisted.", "Public", new List<string> { "Public", "Unlisted" }),
                OptionDefinition.Str("--label", "<text>", "Optional submitter label."),
                OptionDefinition.Str("--notes", "<text>", "Optional notes."),
                OptionDefinition.Str("--gpu", "<model>", "GPU model metadata (for example 'NVIDIA RTX 4090')."),
                OptionDefinition.Num("--vram-gb", OptionKindEnum.Double, "<gb>", "GPU VRAM in gigabytes.", 0, 65536),
                OptionDefinition.Str("--hosting-type", "<kind>", "Hosting type: Local, Cloud, or SelfHosted.", "Unknown", new List<string> { "Unknown", "Local", "Cloud", "SelfHosted" })
            };
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);

            if (a.Positionals.Count == 0)
            {
                throw new CliUsageException("Pass the path to a Waffle JSON report file.");
            }

            string path = env.ResolvePath(a.Positionals[0]);
            if (!File.Exists(path))
            {
                await env.Stderr.WriteLineAsync("Error: Report file not found: " + path).ConfigureAwait(false);
                return ExitCodes.Failure;
            }

            string json = await File.ReadAllTextAsync(path, token).ConfigureAwait(false);
            string endpoint = (a.GetString("--endpoint") ?? "https://waffletest.com").Trim().TrimEnd('/');
            string? apiKey = a.GetString("--api-key") ?? env.GetEnvironmentVariable("WAFFLETEST_API_KEY");
            if (String.IsNullOrWhiteSpace(apiKey))
            {
                await env.Stderr.WriteLineAsync("Error: Provide --api-key or set WAFFLETEST_API_KEY. Create an account at " + endpoint + "/signup.").ConfigureAwait(false);
                return ExitCodes.Failure;
            }

            return await PublishJsonAsync(
                env,
                json,
                endpoint,
                apiKey.Trim(),
                a.GetString("--visibility") ?? "Public",
                a.GetString("--label"),
                a.GetString("--notes"),
                a.GetString("--gpu"),
                a.GetDouble("--vram-gb"),
                a.GetString("--hosting-type"),
                token).ConfigureAwait(false);
        }

        /// <summary>
        /// Publish a raw Waffle JSON report string to a WaffleSaaS endpoint.
        /// </summary>
        internal static async Task<int> PublishJsonAsync(
            CliEnvironment env,
            string reportJson,
            string endpoint,
            string apiKey,
            string visibility,
            string? label,
            string? notes,
            string? gpuModel,
            double? vramGb,
            string? hostingType,
            CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(reportJson);
            ArgumentNullException.ThrowIfNull(endpoint);
            ArgumentNullException.ThrowIfNull(apiKey);
            if (vramGb.HasValue && (Double.IsNaN(vramGb.Value) || vramGb.Value < 0 || vramGb.Value > 65536))
            {
                throw new ArgumentOutOfRangeException(nameof(vramGb), "VRAM must be between 0 and 65536 GB.");
            }

            using JsonDocument doc = JsonDocument.Parse(reportJson);
            Dictionary<string, object?> hw = new Dictionary<string, object?>
            {
                { "os", RuntimeInformation.OSDescription },
                { "cpuCores", Environment.ProcessorCount }
            };
            if (!String.IsNullOrWhiteSpace(gpuModel)) hw["gpuModel"] = gpuModel.Trim();
            if (vramGb.HasValue && vramGb.Value > 0) hw["gpuVramGb"] = vramGb.Value;
            if (!String.IsNullOrWhiteSpace(hostingType) && !String.Equals(hostingType, "Unknown", StringComparison.OrdinalIgnoreCase))
            {
                hw["hostingType"] = hostingType.Trim();
            }

            Dictionary<string, object?> payload = new Dictionary<string, object?>
            {
                { "visibility", visibility },
                { "label", label },
                { "notes", notes },
                { "hardware", hw },
                { "report", doc.RootElement.Clone() }
            };

            string body = JsonSerializer.Serialize(payload);
            using HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, endpoint.TrimEnd('/') + "/v1.0/runs/publish");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            req.Content = new StringContent(body, Encoding.UTF8, "application/json");

            using HttpResponseMessage resp = await client.SendAsync(req, token).ConfigureAwait(false);
            string respText = await resp.Content.ReadAsStringAsync(token).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                await env.Stderr.WriteLineAsync("Error: Publish failed (HTTP " + (int)resp.StatusCode + "): " + respText).ConfigureAwait(false);
                return ExitCodes.Failure;
            }

            string? publicUrl = null;
            try
            {
                using JsonDocument rdoc = JsonDocument.Parse(respText);
                if (rdoc.RootElement.TryGetProperty("publicUrl", out JsonElement urlEl)) publicUrl = urlEl.GetString();
            }
            catch (JsonException)
            {
            }

            await env.Stdout.WriteLineAsync("Published to " + (publicUrl ?? endpoint)).ConfigureAwait(false);
            return ExitCodes.Success;
        }
    }
}
