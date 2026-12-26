namespace Waffle.Server.Core.Database
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// Builds the conditions of a query. Column names come from code; values always travel as parameters.
    /// </summary>
    public sealed class SqlConditions
    {
        private readonly List<string> _Clauses = new List<string>();
        private readonly List<object?> _Values = new List<object?>();

        internal IReadOnlyList<object?> Values
        {
            get { return _Values; }
        }

        internal string Where
        {
            get { return _Clauses.Count < 1 ? "" : " WHERE " + String.Join(" AND ", _Clauses); }
        }

        internal SqlConditions()
        {
        }

        /// <summary>
        /// The column equals a value. Null adds no condition.
        /// </summary>
        /// <param name="column">Column.</param>
        /// <param name="value">Value.</param>
        public void Equal(string column, object? value)
        {
            Require.NotNull(column, nameof(column));
            Compare(column, " = ", value);
        }

        /// <summary>
        /// The column is at least a value. Null adds no condition.
        /// </summary>
        /// <param name="column">Column.</param>
        /// <param name="value">Value.</param>
        public void AtLeast(string column, object? value)
        {
            Require.NotNull(column, nameof(column));
            Compare(column, " >= ", value);
        }

        /// <summary>
        /// The column is at most a value. Null adds no condition.
        /// </summary>
        /// <param name="column">Column.</param>
        /// <param name="value">Value.</param>
        public void AtMost(string column, object? value)
        {
            Require.NotNull(column, nameof(column));
            Compare(column, " <= ", value);
        }

        /// <summary>
        /// The run has a label. Null for both adds no condition.
        /// </summary>
        /// <param name="name">Label name.</param>
        /// <param name="value">Label value, or null for any value.</param>
        public void Label(string? name, string? value)
        {
            if (name == null && value == null) return;
            string clause = "EXISTS (SELECT 1 FROM run_labels WHERE run_labels.run_id = runs.id";
            if (name != null) clause += " AND run_labels.name = " + Add(name);
            if (value != null) clause += " AND run_labels.value = " + Add(value);
            _Clauses.Add(clause + ")");
        }

        internal string Add(object? value)
        {
            _Values.Add(value);
            return "@p" + (_Values.Count - 1).ToString(CultureInfo.InvariantCulture);
        }

        internal void Raw(string clause)
        {
            _Clauses.Add(Require.NotBlank(clause, nameof(clause)));
        }

        /// <summary>
        /// The column equals a value, or a JSON map in another column has it as a value. Null adds no condition.
        /// </summary>
        internal void EqualOrInMap(string column, string map, string? value)
        {
            Require.NotBlank(column, nameof(column));
            Require.NotBlank(map, nameof(map));
            if (value == null) return;
            // Names of the map are header names, and a value follows a colon.
            string text = ServerJson.Serialize(value).Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);
            _Clauses.Add("(" + column + " = " + Add(value) + " OR " + map + " LIKE " + Add("%:" + text + "%") + " ESCAPE '\\')");
        }

        /// <summary>
        /// A JSON list of plain words has this one. Null adds no condition.
        /// </summary>
        internal void InList(string column, string? word)
        {
            Require.NotBlank(column, nameof(column));
            if (word != null) _Clauses.Add(column + " LIKE " + Add("%\"" + word.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal) + "\"%") + " ESCAPE '\\'");
        }

        internal void Below(string column, object? value)
        {
            Compare(column, " < ", value);
        }

        internal void In<T>(string column, IReadOnlyCollection<T> values)
        {
            Require.NotNull(values, nameof(values));
            _Clauses.Add(values.Count < 1 ? "1 = 0" : column + " IN (" + String.Join(", ", values.Select(v => Add(v))) + ")");
        }

        internal void Search(IReadOnlyList<string> columns, string? text)
        {
            if (text == null) return;
            if (columns.Count < 1)
            {
                _Clauses.Add("1 = 0");
                return;
            }
            // Only A to Z are folded, because that is what lower() does in SQLite and in the C collation of PostgreSQL.
            string folded = String.Concat(text.Select(c => c >= 'A' && c <= 'Z' ? (char)(c + 32) : c));
            string pattern = Add("%" + folded.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal) + "%");
            _Clauses.Add("(" + String.Join(" OR ", columns.Select(c => "lower(" + c + ") LIKE " + pattern + " ESCAPE '\\'")) + ")");
        }

        internal void Tenant(TenantModeEnum mode, TenantScope scope)
        {
            Require.NotNull(scope, nameof(scope));
            if (mode == TenantModeEnum.Global || scope.TenantId == null) return;
            string value = Add(scope.TenantId);
            _Clauses.Add(mode == TenantModeEnum.BuiltIn ? "(tenant_id = " + value + " OR tenant_id IS NULL)" : "tenant_id = " + value);
        }

        private void Compare(string column, string comparison, object? value)
        {
            Require.NotBlank(column, nameof(column));
            if (value != null) _Clauses.Add(column + comparison + Add(value));
        }
    }
}
