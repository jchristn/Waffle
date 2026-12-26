namespace Waffle.Server.Mcp
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Voltaic.Mcp;
    using Waffle.Reporting;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Requests;

    /// <summary>
    /// Reference documents a client can read as resources. They are the same for every caller.
    /// </summary>
    internal static class McpResourceTable
    {
        private const string _FirstVersion = "1.0";

        /// <summary>
        /// Every resource, without its text.
        /// </summary>
        public static IReadOnlyList<McpResource> All { get; } = new List<McpResource>
        {
            new McpResource { Uri = "waffle://catalog/dimensions", Name = "dimensions", Title = "Dimensions", Description = "What every dimension measures, its selection groups and its number of templates.", MimeType = "application/json" },
            new McpResource { Uri = "waffle://catalog/telemetry", Name = "telemetry", Title = "Telemetry fields", Description = "Every recorded field with its type, unit, description and whether it may hold private text.", MimeType = "application/json" },
            new McpResource { Uri = "waffle://schemas/report", Name = "report-schema", Title = "Report schema", Description = "JSON schema of the reports this server writes, version " + EvaluationReport.CurrentSchemaVersion + ".", MimeType = "application/schema+json" },
            new McpResource { Uri = "waffle://schemas/report/" + _FirstVersion, Name = "report-schema-" + _FirstVersion, Title = "Report schema " + _FirstVersion, Description = "JSON schema of older reports, version " + _FirstVersion + ". They can still be imported.", MimeType = "application/schema+json" }
        };

        /// <summary>
        /// Read a resource.
        /// </summary>
        /// <param name="services">Services.</param>
        /// <param name="uri">One of the addresses in <see cref="All"/>.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Text.</returns>
        public static async Task<string> ReadAsync(ServerServices services, string uri, CancellationToken token)
        {
            Require.NotNull(services, nameof(services));
            Require.NotBlank(uri, nameof(uri));
            EnumerationQuery every = new EnumerationQuery { MaxResults = EnumerationQuery.MaxPageSize };
            switch (uri)
            {
                case "waffle://catalog/dimensions":
                    return ServerJson.Serialize((await services.Catalog.ListDimensionsAsync(every, token).ConfigureAwait(false)).Objects);
                case "waffle://catalog/telemetry":
                    return ServerJson.Serialize(services.Catalog.ListTelemetryFields(new TelemetryFieldFilter { MaxResults = EnumerationQuery.MaxPageSize }).Objects);
                case "waffle://schemas/report":
                    return await SchemaAsync(EvaluationReport.CurrentSchemaVersion, token).ConfigureAwait(false);
                case "waffle://schemas/report/" + _FirstVersion:
                    return await SchemaAsync(_FirstVersion, token).ConfigureAwait(false);
                default:
                    throw new ArgumentException("There is no resource " + uri + ".", nameof(uri));
            }
        }

        private static async Task<string> SchemaAsync(string version, CancellationToken token)
        {
            using Stream stream = typeof(McpResourceTable).Assembly.GetManifestResourceStream("waffle-report-" + version + ".schema.json") ?? throw new InvalidOperationException("The report schema " + version + " is missing.");
            using StreamReader reader = new StreamReader(stream);
            return await reader.ReadToEndAsync(token).ConfigureAwait(false);
        }
    }
}
