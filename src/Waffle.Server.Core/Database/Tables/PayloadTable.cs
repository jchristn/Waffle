namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class PayloadTable
    {
        internal static readonly Table<Payload> Map = new Table<Payload>("payloads", TenantModeEnum.Required, new List<Column<Payload>>
        {
            new Column<Payload>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Payload>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<Payload>("hash", x => x.Hash, (x, r, i) => x.Hash = r.Text(i)),
            new Column<Payload>("size_bytes", x => x.SizeBytes, (x, r, i) => x.SizeBytes = r.Long(i)),
            new Column<Payload>("stored_bytes", x => x.StoredBytes, (x, r, i) => x.StoredBytes = r.Long(i)),
            new Column<Payload>("content_type", x => x.ContentType, (x, r, i) => x.ContentType = r.Text(i)),
            new Column<Payload>("sensitivity", x => x.Sensitivity, (x, r, i) => x.Sensitivity = r.Text(i)),
            new Column<Payload>("expired_utc", x => x.ExpiredUtc, (x, r, i) => x.ExpiredUtc = r.TimeOrNull(i)),
            new Column<Payload>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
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
