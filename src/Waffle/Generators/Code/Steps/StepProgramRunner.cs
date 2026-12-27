namespace Waffle.Generators.Code.Steps
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// Runs step programs over tables in memory. A program is a list of at most a few dozen steps without loops, and it
    /// cannot reach files, processes or the network. Steps, rows, columns, text length, numbers, work and time are
    /// limited. Not thread safe.
    /// </summary>
    public class StepProgramRunner
    {
        /// <summary>
        /// Largest number, without its sign, that a program may use or compute.
        /// </summary>
        public const long MaxNumber = 1000000000000;

        private readonly StepLimits _Limits;
        private readonly Stopwatch _Time = new Stopwatch();
        private int _Work = 0;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="limits">Limits. Not null.</param>
        public StepProgramRunner(StepLimits limits)
        {
            ArgumentNullException.ThrowIfNull(limits);
            _Limits = limits;
        }

        /// <summary>
        /// Run a program.
        /// </summary>
        /// <param name="steps">Steps. Not null.</param>
        /// <param name="tables">Tables by name. Not null.</param>
        /// <param name="start">Name of the table the program starts with. Not null.</param>
        /// <returns>The table after the last step.</returns>
        /// <exception cref="StepProgramException">A step fails or a limit is reached.</exception>
        public StepTable Run(IReadOnlyList<StepInstruction> steps, IReadOnlyDictionary<string, StepTable> tables, string start)
        {
            Guard.NoNulls(steps, nameof(steps));
            Guard.NoNullValues(tables, nameof(tables));
            ArgumentNullException.ThrowIfNull(start);
            if (steps.Count > _Limits.MaxSteps) throw new StepProgramException("more than " + _Limits.MaxSteps + " steps");
            StepTable table = Table(tables, start);
            _Work = 0;
            _Time.Restart();
            for (int i = 0; i < steps.Count; i++)
            {
                try
                {
                    table = Apply(steps[i], table, tables);
                }
                catch (StepProgramException e)
                {
                    throw new StepProgramException("step " + (i + 1) + ": " + e.Message, e);
                }
            }
            return table;
        }

        private StepTable Apply(StepInstruction s, StepTable table, IReadOnlyDictionary<string, StepTable> tables)
        {
            Work(table.Rows.Count + 1);
            switch (s.Kind)
            {
                case StepKindEnum.Keep: return Keep(s, table);
                case StepKindEnum.Derive: return Derive(s, table);
                case StepKindEnum.Sort: return Sort(s, table);
                case StepKindEnum.Take:
                    StepTable first = new StepTable(table.Columns);
                    first.Rows.AddRange(table.Rows.Take(s.Count));
                    return first;
                case StepKindEnum.Group: return Group(s, table);
                default: return Join(s, table, Table(tables, s.Other));
            }
        }

        private static StepTable Keep(StepInstruction s, StepTable table)
        {
            int field = table.IndexOf(s.Field);
            int other = s.Other.Length > 0 ? table.IndexOf(s.Other) : -1;
            StepTable ret = new StepTable(table.Columns);
            foreach (StepValue[] row in table.Rows)
                if (Holds(s.Operator, row[field].CompareTo(other < 0 ? s.Left : row[other]))) ret.Rows.Add(row);
            return ret;
        }

        private static bool Holds(string op, int order)
        {
            switch (op)
            {
                case "==": return order == 0;
                case "!=": return order != 0;
                case "<": return order < 0;
                case "<=": return order <= 0;
                case ">": return order > 0;
                case ">=": return order >= 0;
                default: throw new StepProgramException("there is no comparison '" + op + "'");
            }
        }

        private StepTable Derive(StepInstruction s, StepTable table)
        {
            int left = s.Left.Text == null ? -1 : table.IndexOf(s.Left.Text);
            int right = s.Right.Text == null ? -1 : table.IndexOf(s.Right.Text);
            StepTable ret = new StepTable(table.Columns);
            int target = Column(ret, s.Field);
            foreach (StepValue[] row in table.Rows)
            {
                decimal a = Number(left < 0 ? s.Left : row[left]);
                decimal b = Number(right < 0 ? s.Right : row[right]);
                decimal value;
                switch (s.Operator)
                {
                    case "+": value = a + b; break;
                    case "-": value = a - b; break;
                    case "*": value = a * b; break;
                    default: throw new StepProgramException("there is no sign '" + s.Operator + "'");
                }
                StepValue[] wide = Widen(row, ret.Columns.Count);
                wide[target] = Small(value);
                ret.Rows.Add(wide);
            }
            return ret;
        }

        private StepTable Sort(StepInstruction s, StepTable table)
        {
            int field = table.IndexOf(s.Field);
            // A sort visits a row about as often as the number of rows has binary digits.
            Work(table.Rows.Count * 12);
            // Checked here, because an exception inside the comparison would be wrapped.
            foreach (StepValue[] row in table.Rows) row[field].CompareTo(table.Rows[0][field]);
            Comparer<StepValue> comparer = Comparer<StepValue>.Create((a, b) => a.CompareTo(b));
            StepTable ret = new StepTable(table.Columns);
            // OrderBy keeps the order of equal rows.
            ret.Rows.AddRange(s.Operator == "down" ? table.Rows.OrderByDescending(r => r[field], comparer) : table.Rows.OrderBy(r => r[field], comparer));
            return ret;
        }

        private static StepTable Group(StepInstruction s, StepTable table)
        {
            int by = table.IndexOf(s.Field);
            int of = s.Operator == "count" ? -1 : table.IndexOf(s.Left.Text ?? "");
            if (s.Other == s.Field) throw new StepProgramException("the new column needs another name than '" + s.Field + "'");
            StepTable ret = new StepTable(new string[] { s.Field, s.Other });
            Dictionary<string, StepValue[]> groups = new Dictionary<string, StepValue[]>(StringComparer.Ordinal);
            foreach (StepValue[] row in table.Rows)
            {
                StepValue value = of < 0 ? new StepValue(1) : row[of];
                if (s.Operator == "sum") Number(value);
                StepValue[]? group;
                if (!groups.TryGetValue(row[by].Key(), out group))
                {
                    group = new StepValue[] { row[by], value };
                    groups[row[by].Key()] = group;
                    ret.Rows.Add(group);
                }
                else if (s.Operator == "sum" || s.Operator == "count") group[1] = Small(group[1].Number + value.Number);
                else if (s.Operator == "max" ? value.CompareTo(group[1]) > 0 : value.CompareTo(group[1]) < 0) group[1] = value;
            }
            return ret;
        }

        private StepTable Join(StepInstruction s, StepTable table, StepTable other)
        {
            int by = table.IndexOf(s.Field);
            int key = other.IndexOf(s.Field);
            Work(other.Rows.Count);
            ILookup<string, StepValue[]> matches = other.Rows.ToLookup(r => r[key].Key(), StringComparer.Ordinal);
            StepTable ret = new StepTable(table.Columns);
            List<int> targets = other.Columns.Select(c => Column(ret, c)).ToList();
            foreach (StepValue[] row in table.Rows)
            {
                foreach (StepValue[] match in matches[row[by].Key()])
                {
                    Work(1);
                    if (ret.Rows.Count >= _Limits.MaxRows) throw new StepProgramException("the table has more than " + _Limits.MaxRows + " rows");
                    StepValue[] wide = Widen(row, ret.Columns.Count);
                    for (int i = 0; i < targets.Count; i++) wide[targets[i]] = match[i];
                    ret.Rows.Add(wide);
                }
            }
            return ret;
        }

        private int Column(StepTable table, string name)
        {
            int at = table.Columns.IndexOf(name);
            if (at >= 0) return at;
            if (table.Columns.Count >= _Limits.MaxColumns) throw new StepProgramException("the table has more than " + _Limits.MaxColumns + " columns");
            table.Columns.Add(name);
            return table.Columns.Count - 1;
        }

        private static StepValue[] Widen(StepValue[] row, int columns)
        {
            StepValue[] ret = new StepValue[columns];
            row.CopyTo(ret, 0);
            return ret;
        }

        private static decimal Number(StepValue value)
        {
            return value.Text == null ? value.Number : throw new StepProgramException("the text '" + value.Text + "' is not a number");
        }

        private static StepValue Small(decimal value)
        {
            return Math.Abs(value) <= MaxNumber ? new StepValue(value) : throw new StepProgramException("a number is larger than " + MaxNumber);
        }

        private static StepTable Table(IReadOnlyDictionary<string, StepTable> tables, string name)
        {
            StepTable? table;
            return tables.TryGetValue(name, out table) ? table : throw new StepProgramException("there is no table '" + name + "'");
        }

        private void Work(int rows)
        {
            _Work += rows;
            if (_Work > _Limits.MaxWork) throw new StepProgramException("the program does too much work (more than " + _Limits.MaxWork + " rows visited)");
            if (_Time.Elapsed > _Limits.MaxTime) throw new StepProgramException("the program runs longer than " + _Limits.MaxTime.TotalSeconds.ToString(CultureInfo.InvariantCulture) + " seconds");
        }
    }
}
