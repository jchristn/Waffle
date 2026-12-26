namespace Waffle.Server.Core.Database
{
    using System.Collections.Generic;
    using System.Linq;

    internal sealed class SortColumn
    {
        internal string Name { get; }

        internal SortKindEnum Kind { get; }

        internal bool Nullable { get; }

        /// <summary>
        /// Column whose value puts a record above all others whatever its sort value is, or null.
        /// </summary>
        internal string? RankColumn { get; }

        /// <summary>
        /// Values of that column that do.
        /// </summary>
        internal IReadOnlyList<string> RankValues { get; }

        internal SortColumn(string name, SortKindEnum kind, bool nullable, string? rankColumn = null, IEnumerable<string>? rankValues = null)
        {
            Name = Require.NotBlank(name, nameof(name));
            Kind = Require.Defined(kind, nameof(kind));
            Nullable = nullable;
            RankColumn = rankColumn == null ? null : Require.NotBlank(rankColumn, nameof(rankColumn));
            RankValues = (rankValues ?? Enumerable.Empty<string>()).ToList();
        }

        /// <summary>
        /// 1 for a record above the others, otherwise 0.
        /// </summary>
        internal int Rank(object? value)
        {
            return RankValues.Contains(value is System.Enum name ? ServerJson.EnumText(name) : value as string ?? "") ? 1 : 0;
        }

        /// <summary>
        /// The same as an SQL expression.
        /// </summary>
        internal string RankSql(SqlConditions conditions)
        {
            return "CASE WHEN " + RankColumn + " IN (" + System.String.Join(", ", RankValues.Select(v => conditions.Add(v))) + ") THEN 1 ELSE 0 END";
        }
    }
}
