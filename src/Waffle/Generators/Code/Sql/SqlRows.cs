namespace Waffle.Generators.Code.Sql
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;

    /// <summary>
    /// Rows of a result as JSON and as text, and the comparison of two results. Columns count by their position. A number is
    /// equal to the same number of another type or written as text.
    /// </summary>
    internal static class SqlRows
    {
        internal static string Json(IEnumerable<object?[]> rows)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(ms, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
                {
                    w.WriteStartArray();
                    foreach (object?[] row in rows)
                    {
                        w.WriteStartArray();
                        foreach (object? v in row)
                        {
                            if (v == null) w.WriteNullValue();
                            else if (v is long n) w.WriteNumberValue(n);
                            else w.WriteStringValue((string)v);
                        }
                        w.WriteEndArray();
                    }
                    w.WriteEndArray();
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        internal static string Json(IEnumerable<string> texts)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(ms, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
                {
                    w.WriteStartArray();
                    foreach (string t in texts) w.WriteStringValue(t);
                    w.WriteEndArray();
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        // Throws JsonException or InvalidOperationException for anything but an array of arrays of plain values.
        internal static List<List<object?>> Read(JsonElement rows)
        {
            return rows.EnumerateArray().Select(r => r.EnumerateArray().Select(Value).ToList()).ToList();
        }

        private static object? Value(JsonElement e)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.Null: return null;
                case JsonValueKind.Number: return e.TryGetInt64(out long n) ? (object)n : e.GetDouble();
                case JsonValueKind.String: return e.GetString();
                default: throw new InvalidOperationException("A value of a row must be a number, a text or null.");
            }
        }

        internal static string Text(IReadOnlyList<object?> row)
        {
            return String.Join(" | ", row.Select(Text));
        }

        internal static string Text(object? value)
        {
            if (value == null) return "NULL";
            if (value is byte[] bytes) return "(" + bytes.Length.ToString(CultureInfo.InvariantCulture) + " bytes)";
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        }

        /// <summary>
        /// Why a result is not the expected one, or null when it is.
        /// </summary>
        internal static string? Difference(IReadOnlyList<List<object?>> expected, IReadOnlyList<List<object?>> actual, bool ordered)
        {
            if (actual.Count > 0 && expected.Count > 0 && actual[0].Count != expected[0].Count) return "gives " + actual[0].Count + " columns, expected " + expected[0].Count;
            List<List<object?>> left = actual.ToList();
            for (int i = 0; i < expected.Count; i++)
            {
                int at = ordered ? (left.Count > 0 && Same(expected[i], left[0]) ? 0 : -1) : left.FindIndex(r => Same(expected[i], r));
                if (at < 0)
                {
                    string given = ordered ? (left.Count > 0 ? "(" + Text(left[0]) + ")" : "nothing") : "no such row";
                    return "row " + (i + 1) + ": expected (" + Text(expected[i]) + "), got " + given;
                }
                left.RemoveAt(at);
            }
            return left.Count > 0 ? "has " + left.Count + " rows too many, such as (" + Text(left[0]) + ")" : null;
        }

        private static bool Same(List<object?> expected, List<object?> actual)
        {
            return expected.Count == actual.Count && Enumerable.Range(0, expected.Count).All(i => Same(expected[i], actual[i]));
        }

        internal static bool Same(object? expected, object? actual)
        {
            if (expected == null || actual == null) return expected == null && actual == null;
            double? a = Number(expected);
            double? b = Number(actual);
            if (a != null && b != null) return Math.Abs(a.Value - b.Value) <= 1e-9 * Math.Max(1, Math.Abs(a.Value));
            return expected is string x && actual is string y && String.Equals(x, y, StringComparison.Ordinal);
        }

        private static double? Number(object value)
        {
            if (value is long n) return n;
            if (value is double d) return d;
            return value is string s && Double.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double parsed) ? parsed : null;
        }
    }
}
