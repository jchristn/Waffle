namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class RunSettingTable
    {
        internal static readonly Table<RunSetting> Map = new Table<RunSetting>("run_settings", TenantModeEnum.Required, new List<Column<RunSetting>>
        {
            new Column<RunSetting>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<RunSetting>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<RunSetting>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<RunSetting>("position", x => x.Position, (x, r, i) => x.Position = r.Int(i)),
            new Column<RunSetting>("step", x => x.Step, (x, r, i) => x.Step = r.Text(i)),
            new Column<RunSetting>("scope", x => x.Scope, (x, r, i) => x.Scope = r.TextOrNull(i)),
            new Column<RunSetting>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<RunSetting>("value", x => x.Value, (x, r, i) => x.Value = r.TextOrNull(i)),
            new Column<RunSetting>("origin", x => x.Origin, (x, r, i) => x.Origin = r.Text(i)),
            new Column<RunSetting>("origin_name", x => x.OriginName, (x, r, i) => x.OriginName = r.TextOrNull(i)),
            new Column<RunSetting>("group_name", x => x.Group, (x, r, i) => x.Group = r.Text(i)),
            new Column<RunSetting>("unit", x => x.Unit, (x, r, i) => x.Unit = r.TextOrNull(i)),
            new Column<RunSetting>("affects_results", x => x.AffectsResults, (x, r, i) => x.AffectsResults = r.FlagOrNull(i)),
            new Column<RunSetting>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "name", "scope" },
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Name, new SortColumn("name", SortKindEnum.Text, false) },
                { SortKeyEnum.Position, new SortColumn("position", SortKindEnum.Number, false) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
