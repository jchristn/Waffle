namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class RunCaseTable
    {
        internal static readonly Table<RunCase> Map = new Table<RunCase>("run_cases", TenantModeEnum.Required, new List<Column<RunCase>>
        {
            new Column<RunCase>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<RunCase>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<RunCase>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<RunCase>("position", x => x.Position, (x, r, i) => x.Position = r.Int(i)),
            new Column<RunCase>("case_key", x => x.CaseKey, (x, r, i) => x.CaseKey = r.Text(i)),
            new Column<RunCase>("case_name", x => x.CaseName, (x, r, i) => x.CaseName = r.TextOrNull(i)),
            new Column<RunCase>("template", x => x.Template, (x, r, i) => x.Template = r.Text(i)),
            new Column<RunCase>("dimension", x => x.Dimension, (x, r, i) => x.Dimension = r.Text(i)),
            new Column<RunCase>("sub_dimension", x => x.SubDimension, (x, r, i) => x.SubDimension = r.Text(i)),
            new Column<RunCase>("kind", x => x.Kind, (x, r, i) => x.Kind = r.Text(i)),
            new Column<RunCase>("variant", x => x.Variant, (x, r, i) => x.Variant = r.Int(i)),
            new Column<RunCase>("paraphrase_index", x => x.ParaphraseIndex, (x, r, i) => x.ParaphraseIndex = r.Int(i)),
            new Column<RunCase>("parameters", x => x.Parameters, (x, r, i) => x.Parameters = r.Map(i)),
            new Column<RunCase>("status", x => x.Status, (x, r, i) => x.Status = r.Text(i)),
            new Column<RunCase>("reason", x => x.Reason, (x, r, i) => x.Reason = r.TextOrNull(i)),
            new Column<RunCase>("score", x => x.Score, (x, r, i) => x.Score = r.NumberOrNull(i)),
            new Column<RunCase>("pass_all", x => x.PassAll, (x, r, i) => x.PassAll = r.Flag(i)),
            new Column<RunCase>("pass_any", x => x.PassAny, (x, r, i) => x.PassAny = r.Flag(i)),
            new Column<RunCase>("trial_count", x => x.TrialCount, (x, r, i) => x.TrialCount = r.Int(i)),
            new Column<RunCase>("error_count", x => x.ErrorCount, (x, r, i) => x.ErrorCount = r.Int(i)),
            new Column<RunCase>("truncated_trials", x => x.TruncatedTrials, (x, r, i) => x.TruncatedTrials = r.Int(i)),
            new Column<RunCase>("prompt_too_long", x => x.PromptTooLong, (x, r, i) => x.PromptTooLong = r.Flag(i)),
            new Column<RunCase>("duration_ms", x => x.DurationMs, (x, r, i) => x.DurationMs = r.Long(i)),
            new Column<RunCase>("input_tokens", x => x.InputTokens, (x, r, i) => x.InputTokens = r.Long(i)),
            new Column<RunCase>("output_tokens", x => x.OutputTokens, (x, r, i) => x.OutputTokens = r.Long(i)),
            new Column<RunCase>("completed_trials", x => x.CompletedTrials, (x, r, i) => x.CompletedTrials = r.Int(i)),
            new Column<RunCase>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "case_key", "template", "case_name" },
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("position", SortKindEnum.Number, false) },
                { SortKeyEnum.Score, new SortColumn("score", SortKindEnum.Number, true) },
                { SortKeyEnum.Duration, new SortColumn("duration_ms", SortKindEnum.Number, false) },
                { SortKeyEnum.Tokens, new SortColumn("output_tokens", SortKindEnum.Number, false) },
                { SortKeyEnum.Name, new SortColumn("case_key", SortKindEnum.Text, false) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
