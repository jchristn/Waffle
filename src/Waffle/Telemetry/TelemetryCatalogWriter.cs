namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;

    /// <summary>
    /// Writes the JSON schema of telemetry records and the field tables of docs/TELEMETRY.md from TelemetryCatalog. Thread
    /// safe (stateless).
    /// </summary>
    public static class TelemetryCatalogWriter
    {
        /// <summary>
        /// The JSON schema of one line of a trace. Each kind of record is a complete definition of its own.
        /// </summary>
        /// <returns>JSON with a line break at the end.</returns>
        public static string ToJsonSchema()
        {
            using (MemoryStream buffer = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
                {
                    w.WriteStartObject();
                    w.WriteString("$schema", "https://json-schema.org/draft/2020-12/schema");
                    w.WriteString("$id", "https://github.com/jchristn/waffle/schemas/waffle-telemetry-" + TelemetryRecord.CurrentSchemaVersion + ".schema.json");
                    w.WriteString("title", "Waffle telemetry record " + TelemetryRecord.CurrentSchemaVersion);
                    w.WriteString("description", "One line of a .trace.jsonl.gz file. Property names are camelCase; enums are written as their names; a value that is missing is left out and its reason is in \"missing\". Fields and kinds are only added within 1.x.");
                    w.WriteStartArray("oneOf");
                    foreach (TelemetryKind k in TelemetryCatalog.Kinds)
                    {
                        w.WriteStartObject();
                        w.WriteString("$ref", "#/$defs/" + k.Kind);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    w.WriteStartObject("$defs");
                    foreach (TelemetryKind k in TelemetryCatalog.Kinds) Kind(w, k);
                    w.WriteEndObject();
                    w.WriteEndObject();
                }
                return Encoding.UTF8.GetString(buffer.ToArray()).Replace("\r\n", "\n") + "\n";
            }
        }

        /// <summary>
        /// The field tables, in Markdown.
        /// </summary>
        /// <returns>Markdown with a line break at the end.</returns>
        public static string ToMarkdown()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("### Every record\n\n");
            Table(sb, TelemetryCatalog.Common);
            foreach (TelemetryKind k in TelemetryCatalog.Kinds)
            {
                sb.Append("\n### ").Append(k.Kind).Append("\n\n").Append(k.Description).Append(" Recorded from level `").Append(Camel(k.Level.ToString())).Append("`.\n\n");
                Table(sb, TelemetryCatalog.Fields(k.Kind));
            }
            return sb.ToString();
        }

        private static void Table(StringBuilder sb, IReadOnlyList<TelemetryField> fields)
        {
            sb.Append("| Field | Type | Unit | Level | Source | Sensitivity | Description |\n|---|---|---|---|---|---|---|\n");
            foreach (TelemetryField f in fields)
            {
                sb.Append("| `").Append(f.Name).Append("` | ").Append(Camel(f.Type.ToString())).Append(" | ").Append(f.Unit).Append(" | ").Append(Camel(f.Level.ToString())).Append(" | ")
                    .Append(Camel(f.Source.ToString())).Append(" | ").Append(Camel(f.Sensitivity.ToString())).Append(" | ").Append(f.Description.Replace("|", "\\|"));
                if (f.AllowedValues.Count > 0) sb.Append(" One of ").Append(String.Join(", ", f.AllowedValues.Select(v => "`" + v + "`"))).Append('.');
                sb.Append(" |\n");
            }
        }

        private static void Kind(Utf8JsonWriter w, TelemetryKind kind)
        {
            w.WriteStartObject(kind.Kind.ToString());
            w.WriteString("description", kind.Description);
            w.WriteString("type", "object");
            w.WriteStartObject("properties");
            foreach (TelemetryField f in TelemetryCatalog.Common.Concat(TelemetryCatalog.Fields(kind.Kind))) Field(w, f, kind);
            w.WriteEndObject();
            w.WriteStartArray("required");
            foreach (TelemetryField f in TelemetryCatalog.Common.Where(f => f.Always)) w.WriteStringValue(f.Name);
            if (kind.Kind != TelemetryRecordKindEnum.Run) w.WriteStringValue("parentId");
            w.WriteEndArray();
            w.WriteEndObject();
        }

        private static void Field(Utf8JsonWriter w, TelemetryField f, TelemetryKind kind)
        {
            w.WriteStartObject(f.Name);
            w.WriteString("description", f.Unit.Length > 0 ? f.Description + " Unit: " + f.Unit + "." : f.Description);
            switch (f.Type)
            {
                case TelemetryFieldTypeEnum.Integer: w.WriteString("type", "integer"); break;
                case TelemetryFieldTypeEnum.Number: w.WriteString("type", "number"); break;
                case TelemetryFieldTypeEnum.Boolean: w.WriteString("type", "boolean"); break;
                case TelemetryFieldTypeEnum.Time:
                    w.WriteString("type", "string");
                    w.WriteString("format", "date-time");
                    break;
                case TelemetryFieldTypeEnum.List:
                    w.WriteString("type", "array");
                    Items(w, "string");
                    break;
                case TelemetryFieldTypeEnum.Objects:
                    w.WriteString("type", "array");
                    Items(w, "object");
                    break;
                case TelemetryFieldTypeEnum.Map:
                    w.WriteString("type", "object");
                    if (f.Kind == null && f.Name == "missing") Values(w, Enum.GetNames<TelemetryMissingEnum>());
                    if (f.Kind == null && f.Name == "origins") Values(w, Enum.GetNames<TelemetryOriginEnum>());
                    break;
                default: w.WriteString("type", "string"); break;
            }
            if (f.Kind == null && f.Name == "kind") w.WriteString("const", kind.Kind.ToString());
            else if (f.AllowedValues.Count > 0)
            {
                w.WriteStartArray("enum");
                foreach (string v in f.AllowedValues) w.WriteStringValue(v);
                w.WriteEndArray();
            }
            w.WriteEndObject();
        }

        private static void Items(Utf8JsonWriter w, string type)
        {
            w.WriteStartObject("items");
            w.WriteString("type", type);
            w.WriteEndObject();
        }

        private static void Values(Utf8JsonWriter w, string[] allowed)
        {
            w.WriteStartObject("additionalProperties");
            w.WriteStartArray("enum");
            foreach (string v in allowed) w.WriteStringValue(v);
            w.WriteEndArray();
            w.WriteEndObject();
        }

        private static string Camel(string name)
        {
            return Char.ToLowerInvariant(name[0]) + name.Substring(1);
        }
    }
}
