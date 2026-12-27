namespace Waffle.Generators.Code.Steps
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;

    /// <summary>
    /// Writes and reads the tests of a step program as JSON. Thread safe (stateless).
    /// </summary>
    public static class StepCaseFile
    {
        /// <summary>
        /// Write tests.
        /// </summary>
        /// <param name="cases">Tests. Not null.</param>
        /// <returns>JSON array.</returns>
        public static string Write(IEnumerable<StepCase> cases)
        {
            IReadOnlyCollection<StepCase> all = Guard.NoNulls(cases, nameof(cases));
            using (MemoryStream stream = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(stream))
                {
                    w.WriteStartArray();
                    foreach (StepCase c in all)
                    {
                        w.WriteStartObject();
                        w.WriteStartObject("tables");
                        foreach (KeyValuePair<string, StepTable> t in c.Tables)
                        {
                            w.WritePropertyName(t.Key);
                            Table(w, t.Value);
                        }
                        w.WriteEndObject();
                        w.WritePropertyName("expected");
                        Table(w, c.Expected);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                }
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        /// <summary>
        /// Read tests.
        /// </summary>
        /// <param name="json">JSON array. Not null.</param>
        /// <returns>Tests.</returns>
        /// <exception cref="FormatException">Not a list of tests.</exception>
        public static List<StepCase> Read(string json)
        {
            ArgumentNullException.ThrowIfNull(json);
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json))
                {
                    List<StepCase> ret = new List<StepCase>();
                    foreach (JsonElement e in doc.RootElement.EnumerateArray())
                    {
                        StepCase c = new StepCase(Table(e.GetProperty("expected")));
                        foreach (JsonProperty t in e.GetProperty("tables").EnumerateObject()) c.Tables[t.Name] = Table(t.Value);
                        ret.Add(c);
                    }
                    return ret;
                }
            }
            catch (Exception e) when (e is JsonException || e is InvalidOperationException || e is KeyNotFoundException || e is ArgumentException)
            {
                throw new FormatException("Not a list of step program tests: " + e.Message, e);
            }
        }

        private static void Table(Utf8JsonWriter w, StepTable table)
        {
            w.WriteStartObject();
            w.WriteStartArray("columns");
            foreach (string c in table.Columns) w.WriteStringValue(c);
            w.WriteEndArray();
            w.WriteStartArray("rows");
            foreach (StepValue[] row in table.Rows)
            {
                w.WriteStartArray();
                foreach (StepValue v in row)
                {
                    if (v.Text != null) w.WriteStringValue(v.Text);
                    else w.WriteNumberValue(v.Number);
                }
                w.WriteEndArray();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }

        private static StepTable Table(JsonElement e)
        {
            StepTable ret = new StepTable(e.GetProperty("columns").EnumerateArray().Select(c => c.GetString() ?? ""));
            foreach (JsonElement row in e.GetProperty("rows").EnumerateArray())
            {
                StepValue[] values = row.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? new StepValue(v.GetString() ?? "") : new StepValue(v.GetDecimal())).ToArray();
                if (values.Length != ret.Columns.Count) throw new ArgumentException("A row does not have one value per column.");
                ret.Rows.Add(values);
            }
            return ret;
        }
    }
}
