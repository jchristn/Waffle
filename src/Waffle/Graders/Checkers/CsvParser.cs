namespace Waffle.Graders.Checkers
{
    using System;
    using System.Collections.Generic;
    using System.Text;

    /// <summary>
    /// RFC 4180 CSV parsing: comma separators, double-quoted fields that may contain commas, newlines and doubled
    /// quotes. Thread safe (stateless).
    /// </summary>
    public static class CsvParser
    {
        /// <summary>
        /// Parse CSV text into rows. A trailing line break does not add an empty row.
        /// </summary>
        /// <param name="text">CSV text.</param>
        /// <param name="error">Parse error, or null.</param>
        /// <returns>Rows.</returns>
        public static List<List<string>> Parse(string text, out string? error)
        {
            return Parse(text, ',', null, out error);
        }

        // With another separator, and the cells that stood in quotes, row by row, when a list for them is given.
        internal static List<List<string>> Parse(string text, char separator, List<List<bool>>? quoted, out string? error)
        {
            ArgumentNullException.ThrowIfNull(text);
            error = null;
            List<List<string>> rows = new List<List<string>>();
            List<string> row = new List<string>();
            StringBuilder field = new StringBuilder();
            string s = (text ?? "").Replace("\r\n", "\n");
            bool inQuotes = false;
            bool fieldQuoted = false;
            bool any = false;
            List<bool> marks = new List<bool>();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                any = true;
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < s.Length && s[i + 1] == '"') { field.Append('"'); i++; }
                        else inQuotes = false;
                    }
                    else field.Append(c);
                    continue;
                }
                if (c == '"')
                {
                    if (field.Length > 0 && !fieldQuoted) { error = "quote inside an unquoted field on row " + (rows.Count + 1); return rows; }
                    inQuotes = true;
                    fieldQuoted = true;
                }
                else if (c == separator)
                {
                    row.Add(field.ToString());
                    marks.Add(fieldQuoted);
                    field.Clear();
                    fieldQuoted = false;
                }
                else if (c == '\n')
                {
                    row.Add(field.ToString());
                    marks.Add(fieldQuoted);
                    field.Clear();
                    fieldQuoted = false;
                    rows.Add(row);
                    quoted?.Add(marks);
                    marks = new List<bool>();
                    row = new List<string>();
                    any = false;
                }
                else
                {
                    if (fieldQuoted) { error = "text after a closing quote on row " + (rows.Count + 1); return rows; }
                    field.Append(c);
                }
            }
            if (inQuotes) { error = "unterminated quoted field"; return rows; }
            if (any || field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString());
                marks.Add(fieldQuoted);
                rows.Add(row);
                quoted?.Add(marks);
            }
            return rows;
        }
    }
}
