namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Server.Core.Enums;

    internal sealed class Table<T> where T : class
    {
        private List<string> _Search = new List<string>();
        private Dictionary<SortKeyEnum, SortColumn> _Sorts = new Dictionary<SortKeyEnum, SortColumn>();
        private EnumerationOrderEnum _DefaultOrder = EnumerationOrderEnum.CreatedDescending;

        internal string Name { get; }

        internal TenantModeEnum Mode { get; }

        internal List<Column<T>> Columns { get; }

        internal bool SearchesContent { get; set; } = false;

        internal List<string> Search
        {
            get { return _Search; }
            set { _Search = Require.NoNulls(value) ?? new List<string>(); }
        }

        internal string? Parent { get; set; }

        internal Dictionary<SortKeyEnum, SortColumn> Sorts
        {
            get { return _Sorts; }
            set { _Sorts = Require.NotNull(value); }
        }

        internal EnumerationOrderEnum DefaultOrder
        {
            get { return _DefaultOrder; }
            set { _DefaultOrder = Require.Defined(value); }
        }

        internal Table(string name, TenantModeEnum mode, List<Column<T>> columns)
        {
            Name = Require.NotBlank(name, nameof(name));
            Mode = Require.Defined(mode, nameof(mode));
            Columns = Require.NotNull(columns, nameof(columns));
        }

        internal List<Column<T>> Select(bool details)
        {
            return details ? Columns : Columns.Where(c => !c.Detail).ToList();
        }

        internal Column<T> Column(string name)
        {
            return Columns.FirstOrDefault(c => c.Name == name) ?? throw new InvalidOperationException("Table " + Name + " has no column " + name + ".");
        }
    }
}
