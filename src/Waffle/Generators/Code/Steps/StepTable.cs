namespace Waffle.Generators.Code.Steps
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// A table: column names and rows with one value per column.
    /// </summary>
    public class StepTable
    {
        /// <summary>
        /// Column names.
        /// </summary>
        public List<string> Columns { get; }

        /// <summary>
        /// Rows.
        /// </summary>
        public List<StepValue[]> Rows { get; } = new List<StepValue[]>();

        /// <summary>
        /// Instantiate an empty table.
        /// </summary>
        /// <param name="columns">Column names. Not null.</param>
        public StepTable(IEnumerable<string> columns)
        {
            Columns = Guard.NoNulls(columns, nameof(columns)).ToList();
        }

        /// <summary>
        /// Add a row.
        /// </summary>
        /// <param name="values">Texts and whole numbers, one per column. Not null.</param>
        /// <exception cref="ArgumentException">The number of values or their type is wrong.</exception>
        public void Add(params object[] values)
        {
            Guard.NoNulls(values, nameof(values));
            if (values.Length != Columns.Count) throw new ArgumentException("The table has " + Columns.Count + " columns.", nameof(values));
            Rows.Add(values.Select(v => v is string s ? new StepValue(s) : v is int n ? new StepValue(n) : throw new ArgumentException("A value must be a text or a whole number.", nameof(values))).ToArray());
        }

        /// <summary>
        /// Position of a column.
        /// </summary>
        /// <param name="name">Column name. Not null.</param>
        /// <returns>Index.</returns>
        /// <exception cref="StepProgramException">There is no such column.</exception>
        public int IndexOf(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            int at = Columns.IndexOf(name);
            return at >= 0 ? at : throw new StepProgramException("there is no column '" + name + "'");
        }

        /// <summary>
        /// The table with some of its columns only.
        /// </summary>
        /// <param name="columns">Column names. Not null.</param>
        /// <returns>New table.</returns>
        /// <exception cref="StepProgramException">There is no such column.</exception>
        public StepTable Select(IReadOnlyList<string> columns)
        {
            Guard.NoNulls(columns, nameof(columns));
            List<int> at = columns.Select(IndexOf).ToList();
            StepTable ret = new StepTable(columns);
            ret.Rows.AddRange(Rows.Select(r => at.Select(i => r[i]).ToArray()));
            return ret;
        }

        /// <summary>
        /// The table as comma-separated text with a header line.
        /// </summary>
        /// <returns>Text ending with a newline.</returns>
        public string ToText()
        {
            StringBuilder sb = new StringBuilder(String.Join(",", Columns)).Append('\n');
            foreach (StepValue[] row in Rows) sb.Append(String.Join(",", row.Select(v => v.Show()))).Append('\n');
            return sb.ToString();
        }
    }
}
