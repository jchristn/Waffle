namespace Waffle.Generators.Code.Steps
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One test of a step program: input tables and the expected result.
    /// </summary>
    public class StepCase
    {
        /// <summary>
        /// Input tables by name.
        /// </summary>
        public Dictionary<string, StepTable> Tables { get; } = new Dictionary<string, StepTable>(StringComparer.Ordinal);

        /// <summary>
        /// Expected rows with the graded columns only.
        /// </summary>
        public StepTable Expected { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="expected">Expected result. Not null.</param>
        public StepCase(StepTable expected)
        {
            ArgumentNullException.ThrowIfNull(expected);
            Expected = expected;
        }

        /// <summary>
        /// Compare a result with the expected one. Columns that are not graded are ignored; the order of rows counts.
        /// </summary>
        /// <param name="result">Result of a program. Not null.</param>
        /// <returns>The first difference, or null when the result is right.</returns>
        public string? Difference(StepTable result)
        {
            ArgumentNullException.ThrowIfNull(result);
            StepTable got;
            try
            {
                got = result.Select(Expected.Columns);
            }
            catch (StepProgramException e)
            {
                return "in the result " + e.Message;
            }
            if (got.Rows.Count != Expected.Rows.Count) return got.Rows.Count + " rows instead of " + Expected.Rows.Count;
            for (int i = 0; i < got.Rows.Count; i++)
                for (int k = 0; k < Expected.Columns.Count; k++)
                    if (got.Rows[i][k].Key() != Expected.Rows[i][k].Key()) return "row " + (i + 1) + " has " + Expected.Columns[k] + " " + got.Rows[i][k].Show() + " instead of " + Expected.Rows[i][k].Show();
            return null;
        }
    }
}
