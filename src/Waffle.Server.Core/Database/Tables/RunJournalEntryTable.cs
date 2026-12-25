namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class RunJournalEntryTable
    {
        internal static readonly Table<RunJournalEntry> Map = new Table<RunJournalEntry>("run_journal", TenantModeEnum.Required, new List<Column<RunJournalEntry>>
        {
            new Column<RunJournalEntry>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<RunJournalEntry>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<RunJournalEntry>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<RunJournalEntry>("epoch", x => x.Epoch, (x, r, i) => x.Epoch = r.Int(i)),
            new Column<RunJournalEntry>("kind", x => x.Kind, (x, r, i) => x.Kind = r.Text(i)),
            new Column<RunJournalEntry>("entry_key", x => x.EntryKey, (x, r, i) => x.EntryKey = r.Text(i)),
            new Column<RunJournalEntry>("document", x => x.Document, (x, r, i) => x.Document = r.Text(i)),
            new Column<RunJournalEntry>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedDescending
        };
    }
}
