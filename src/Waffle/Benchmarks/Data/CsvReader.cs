namespace Waffle.Benchmarks.Data
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;

    /// <summary>
    /// Reads comma separated values with quotes (RFC 4180). Thread safe (stateless).
    /// </summary>
    internal static class CsvReader
    {
        /// <summary>
        /// Read the rows of a file with a header.
        /// </summary>
        /// <param name="text">Content of the file.</param>
        /// <returns>Rows as values by column name.</returns>
        /// <exception cref="InvalidDataException">A quote is never closed, or a row has another number of values than the header.</exception>
        internal static List<Dictionary<string, string>> Read(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            List<List<string>> rows = Rows(text.TrimStart('\uFEFF'));
            List<Dictionary<string, string>> ret = new List<Dictionary<string, string>>();
            for (int r = 1; r < rows.Count; r++)
            {
                if (rows[r].Count != rows[0].Count) throw new InvalidDataException("Row " + r + " has " + rows[r].Count + " values, but the header has " + rows[0].Count + ".");
                Dictionary<string, string> row = new Dictionary<string, string>(StringComparer.Ordinal);
                for (int c = 0; c < rows[0].Count; c++) row[rows[0][c]] = rows[r][c];
                ret.Add(row);
            }
            return ret;
        }

        private static List<List<string>> Rows(string text)
        {
            List<List<string>> rows = new List<List<string>>();
            List<string> row = new List<string>();
            StringBuilder value = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c != '"') value.Append(c);
                    else if (i + 1 < text.Length && text[i + 1] == '"') value.Append(text[++i]);
                    else quoted = false;
                }
                else if (c == '"') quoted = true;
                else if (c == ',') Take(row, value);
                else if (c == '\n')
                {
                    Take(row, value);
                    // An empty line is no row.
                    if (row.Count > 1 || row[0].Length > 0) rows.Add(row);
                    row = new List<string>();
                }
                else if (c != '\r') value.Append(c);
            }
            if (quoted) throw new InvalidDataException("A quote is never closed.");
            if (value.Length > 0 || row.Count > 0)
            {
                Take(row, value);
                rows.Add(row);
            }
            return rows;
        }

        private static void Take(List<string> row, StringBuilder value)
        {
            row.Add(value.ToString());
            value.Clear();
        }
    }
}
