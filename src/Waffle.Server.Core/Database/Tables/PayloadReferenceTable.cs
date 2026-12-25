namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class PayloadReferenceTable
    {
        internal static readonly Table<PayloadReference> Map = new Table<PayloadReference>("payload_references", TenantModeEnum.Required, new List<Column<PayloadReference>>
        {
            new Column<PayloadReference>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<PayloadReference>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<PayloadReference>("payload_id", x => x.PayloadId, (x, r, i) => x.PayloadId = r.Text(i)),
            new Column<PayloadReference>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.TextOrNull(i)),
            new Column<PayloadReference>("owner_type", x => x.OwnerType, (x, r, i) => x.OwnerType = r.Text(i)),
            new Column<PayloadReference>("owner_id", x => x.OwnerId, (x, r, i) => x.OwnerId = r.Text(i)),
            new Column<PayloadReference>("field", x => x.Field, (x, r, i) => x.Field = r.Text(i)),
            new Column<PayloadReference>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedDescending
        };
    }
}
