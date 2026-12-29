namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Data.Common;
    using System.Text.Json;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// What differs between the databases beyond their schema.
    /// </summary>
    internal abstract class SqlDialect
    {
        internal abstract string TimeFloor { get; }

        internal abstract string Day(string column);

        internal abstract string EpochSeconds(string column);

        internal abstract bool IsUniqueViolation(DbException exception);

        /// <summary>Name of the unique index that refused a record, or "" when the database does not say.</summary>
        internal abstract string UniqueIndex(DbException exception);

        internal abstract bool IsForeignKeyViolation(DbException exception);

        internal abstract bool IsUnavailable(DbException exception);

        internal abstract object Flag(bool value);

        internal abstract object Time(DateTime value);

        internal abstract object Money(decimal value);

        internal object Parameter(object? value)
        {
            switch (value)
            {
                case null: return DBNull.Value;
                case bool flag: return Flag(flag);
                case DateTime time: return Time(Require.Utc(time));
                case decimal money: return Money(money);
                case Enum name: return ServerJson.EnumText(name);
                case List<RunMessage> messages: return JsonSerializer.Serialize(messages);
                case List<ChangedTest> tests: return JsonSerializer.Serialize(tests);
                case List<TaskMutant> mutants: return JsonSerializer.Serialize(mutants);
                case List<string> list: return JsonSerializer.Serialize(list);
                case Dictionary<string, string> map: return JsonSerializer.Serialize(map);
                case Dictionary<string, double> numbers: return JsonSerializer.Serialize(numbers);
                case JsonElement json: return json.GetRawText();
                // PostgreSQL cannot store U+0000 in text.
                case string text: return text.Contains('\0', StringComparison.Ordinal) ? text.Replace('\0', '\uFFFD') : text;
                default: return value;
            }
        }

        internal string Sort(SortColumn column)
        {
            if (!column.Nullable) return column.Name;
            // Records without a value sort before all others, in both databases.
            string floor = column.Kind == SortKindEnum.Text ? "''" : column.Kind == SortKindEnum.Time ? TimeFloor : "-1";
            return "COALESCE(" + column.Name + ", " + floor + ")";
        }

        internal string SortValue(SortColumn column, object? value, SqlConditions conditions)
        {
            if (value != null) return conditions.Add(value);
            return column.Kind == SortKindEnum.Text ? "''" : column.Kind == SortKindEnum.Time ? TimeFloor : "-1";
        }
    }
}
