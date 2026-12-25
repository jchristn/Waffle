namespace Waffle.Graders
{
    using System;

    /// <summary>
    /// Finds the best one-to-one assignment of rows to columns (Hungarian algorithm, rows x rows x columns steps).
    /// Thread safe (stateless).
    /// </summary>
    public static class OneToOneAssignment
    {
        /// <summary>
        /// Assign rows to columns so that the sum of the values is as large as possible. No column is used twice. A pair
        /// with a value of 0 or less is never assigned.
        /// </summary>
        /// <param name="values">Value of each row and column pair. Not null. At most 4,000,000,000,000 each.</param>
        /// <returns>For each row the column assigned to it, or -1.</returns>
        /// <exception cref="ArgumentNullException">Values is null.</exception>
        public static int[] Solve(long[,] values)
        {
            ArgumentNullException.ThrowIfNull(values);
            int rows = values.GetLength(0);
            int real = values.GetLength(1);
            int[] ret = new int[rows];
            Array.Fill(ret, -1);
            if (rows == 0 || real == 0) return ret;

            // One spare column per row, worth nothing, lets a row stay unassigned.
            int columns = real + rows;
            long[] rowPotential = new long[rows + 1];
            long[] columnPotential = new long[columns + 1];
            int[] owner = new int[columns + 1];
            int[] previous = new int[columns + 1];
            for (int row = 1; row <= rows; row++)
            {
                owner[0] = row;
                int column = 0;
                long[] slack = new long[columns + 1];
                Array.Fill(slack, Int64.MaxValue);
                bool[] used = new bool[columns + 1];
                do
                {
                    used[column] = true;
                    int current = owner[column];
                    long delta = Int64.MaxValue;
                    int next = 0;
                    for (int j = 1; j <= columns; j++)
                    {
                        if (used[j]) continue;
                        long value = j <= real ? Math.Max(0, values[current - 1, j - 1]) : 0;
                        long cost = -value - rowPotential[current] - columnPotential[j];
                        if (cost < slack[j])
                        {
                            slack[j] = cost;
                            previous[j] = column;
                        }
                        if (slack[j] < delta)
                        {
                            delta = slack[j];
                            next = j;
                        }
                    }
                    for (int j = 0; j <= columns; j++)
                    {
                        if (used[j])
                        {
                            rowPotential[owner[j]] += delta;
                            columnPotential[j] -= delta;
                        }
                        else if (slack[j] != Int64.MaxValue) slack[j] -= delta;
                    }
                    column = next;
                }
                while (owner[column] != 0);
                while (column != 0)
                {
                    int before = previous[column];
                    owner[column] = owner[before];
                    column = before;
                }
            }
            for (int j = 1; j <= real; j++)
                if (owner[j] != 0 && values[owner[j] - 1, j - 1] > 0) ret[owner[j] - 1] = j - 1;
            return ret;
        }
    }
}
