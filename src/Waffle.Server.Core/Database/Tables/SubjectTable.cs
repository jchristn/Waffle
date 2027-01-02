namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class SubjectTable
    {
        internal static readonly Table<Subject> Map = new Table<Subject>("subjects", TenantModeEnum.Required, new List<Column<Subject>>
        {
            new Column<Subject>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Subject>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<Subject>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<Subject>("description", x => x.Description, (x, r, i) => x.Description = r.TextOrNull(i)),
            new Column<Subject>("access", x => x.Access, (x, r, i) => x.Access = r.Enum<SubjectAccessEnum>(i)),
            new Column<Subject>("provider", x => x.Provider, (x, r, i) => x.Provider = r.TextOrNull(i)),
            new Column<Subject>("endpoint", x => x.Endpoint, (x, r, i) => x.Endpoint = r.TextOrNull(i)),
            new Column<Subject>("model", x => x.Model, (x, r, i) => x.Model = r.TextOrNull(i)),
            new Column<Subject>("hardware", x => x.Hardware, (x, r, i) => x.Hardware = r.TextOrNull(i)),
            new Column<Subject>("auth", x => x.Auth, (x, r, i) => x.Auth = r.Text(i)),
            new Column<Subject>("auth_header", x => x.AuthHeader, (x, r, i) => x.AuthHeader = r.TextOrNull(i)),
            new Column<Subject>("secret_id", x => x.SecretId, (x, r, i) => x.SecretId = r.TextOrNull(i)),
            new Column<Subject>("key_reference", x => x.KeyReference, (x, r, i) => x.KeyReference = r.TextOrNull(i)),
            new Column<Subject>("headers", x => x.Headers, (x, r, i) => x.Headers = r.Map(i)),
            new Column<Subject>("header_secrets", x => x.HeaderSecrets, (x, r, i) => x.HeaderSecrets = r.Map(i)),
            new Column<Subject>("timeout_seconds", x => x.TimeoutSeconds, (x, r, i) => x.TimeoutSeconds = r.Int(i)),
            new Column<Subject>("enable_tools", x => x.EnableTools, (x, r, i) => x.EnableTools = r.Flag(i)),
            new Column<Subject>("harness", x => x.Harness, (x, r, i) => x.Harness = r.TextOrNull(i)),
            new Column<Subject>("command", x => x.Command, (x, r, i) => x.Command = r.TextOrNull(i)),
            new Column<Subject>("runner_only", x => x.RunnerOnly, (x, r, i) => x.RunnerOnly = r.Flag(i)),
            new Column<Subject>("input_price_per_million_tokens", x => x.InputPricePerMillionTokens, (x, r, i) => x.InputPricePerMillionTokens = r.MoneyOrNull(i)),
            new Column<Subject>("output_price_per_million_tokens", x => x.OutputPricePerMillionTokens, (x, r, i) => x.OutputPricePerMillionTokens = r.MoneyOrNull(i)),
            new Column<Subject>("labels", x => x.Labels, (x, r, i) => x.Labels = r.Map(i)),
            new Column<Subject>("active", x => x.Active, (x, r, i) => x.Active = r.Flag(i)),
            new Column<Subject>("last_test_utc", x => x.LastTestUtc, (x, r, i) => x.LastTestUtc = r.TimeOrNull(i)),
            new Column<Subject>("last_test_succeeded", x => x.LastTestSucceeded, (x, r, i) => x.LastTestSucceeded = r.FlagOrNull(i)),
            new Column<Subject>("last_test_message", x => x.LastTestMessage, (x, r, i) => x.LastTestMessage = r.TextOrNull(i)),
            new Column<Subject>("updated_utc", x => x.UpdatedUtc, (x, r, i) => x.UpdatedUtc = r.Time(i)),
            new Column<Subject>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "name", "description", "model", "endpoint" },
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Name, new SortColumn("name", SortKindEnum.Text, false) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedDescending
        };
    }
}
