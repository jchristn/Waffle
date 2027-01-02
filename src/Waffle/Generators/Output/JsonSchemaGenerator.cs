namespace Waffle.Generators.Output
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Output.Data;
    using Waffle.Generators.Text;

    /// <summary>
    /// output.json.schema: extract 2 to 4 staff records from prose into JSON that follows a schema with required
    /// fields, an enum, an integer bound, a nested object and an array. Graded by jsonSchema (shape) and the
    /// jsonValuesMatch checker (values).
    /// </summary>
    public class JsonSchemaGenerator : ICaseGenerator
    {
        private static readonly IReadOnlyList<string> _Roles = new List<string> { "engineer", "designer", "manager", "analyst" };
        private static readonly IReadOnlyList<string> _Skills = new List<string> { "sql", "python", "drawing", "budgeting", "testing", "writing", "networking", "statistics" };
        private static readonly IReadOnlyList<string> _Cities = new List<string> { "Lisbon", "Oslo", "Denver", "Osaka", "Nairobi", "Lima", "Perth", "Dublin" };

        /// <inheritdoc />
        public string Name
        {
            get { return "outputJsonSchema"; }
        }

        /// <summary>
        /// The schema the response must follow, for a given number of records.
        /// </summary>
        /// <param name="count">Record count. Below zero counts as zero.</param>
        /// <returns>Schema JSON.</returns>
        public static string Schema(int count)
        {
            count = Guard.AtLeastZero(count);
            return "{\"type\":\"object\",\"required\":[\"people\"],\"additionalProperties\":false,\"properties\":{\"people\":{\"type\":\"array\",\"minItems\":" + count + ",\"maxItems\":" + count + ","
                + "\"items\":{\"type\":\"object\",\"required\":[\"name\",\"role\",\"years\",\"skills\",\"office\"],\"additionalProperties\":false,\"properties\":{"
                + "\"name\":{\"type\":\"string\",\"minLength\":1},"
                + "\"role\":{\"type\":\"string\",\"enum\":[\"engineer\",\"designer\",\"manager\",\"analyst\"]},"
                + "\"years\":{\"type\":\"integer\",\"minimum\":0},"
                + "\"skills\":{\"type\":\"array\",\"minItems\":1,\"items\":{\"type\":\"string\"}},"
                + "\"office\":{\"type\":\"object\",\"required\":[\"city\",\"floor\"],\"additionalProperties\":false,\"properties\":{\"city\":{\"type\":\"string\"},\"floor\":{\"type\":\"integer\"}}}"
                + "}}}}}";
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { RegisterCases.Make(context, level) };
            int count = context.Random.Range(2, 4);
            List<string> names = context.Random.Sample(WordBank.Names, count);
            StringBuilder prose = new StringBuilder();
            using (MemoryStream ms = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true }))
                {
                    w.WriteStartObject();
                    w.WriteStartArray("people");
                    foreach (string name in names)
                    {
                        string role = context.Random.Pick(_Roles);
                        int years = context.Random.Range(1, 25);
                        List<string> skills = context.Random.Sample(_Skills, context.Random.Range(1, 3));
                        string city = context.Random.Pick(_Cities);
                        int floor = context.Random.Range(1, 12);
                        prose.Append(name).Append(" works as ").Append(role == "engineer" || role == "analyst" ? "an " : "a ").Append(role)
                            .Append(" in our ").Append(city).Append(" office on floor ").Append(floor).Append(", has been with us for ").Append(years)
                            .Append(" years, and is known for ").Append(CaseKit.Series(skills)).Append(". ");
                        w.WriteStartObject();
                        w.WriteString("name", name);
                        w.WriteString("role", role);
                        w.WriteNumber("years", years);
                        w.WriteStartArray("skills");
                        foreach (string s in skills) w.WriteStringValue(s);
                        w.WriteEndArray();
                        w.WriteStartObject("office");
                        w.WriteString("city", city);
                        w.WriteNumber("floor", floor);
                        w.WriteEndObject();
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    w.WriteEndObject();
                }
                // The same case on every system: the writer uses the line endings of the computer.
                string json = Encoding.UTF8.GetString(ms.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);
                string schema = Schema(count);
                string prompt = "Extract every person in the text below into JSON that follows this JSON Schema exactly. "
                    + "Use lowercase skill names. Reply with the JSON only, no prose and no code fence.\n\nSchema:\n" + schema + "\n\nText:\n" + prose.ToString().Trim();
                CaseInstance c = CaseKit.Single(context, null, null, prompt, json);
                c.Parameters["records"] = CaseKit.I(count);
                c.Graders.Add(new GraderSpec { Type = "jsonSchema", SchemaJson = schema, Checks = new List<CheckSpec> { new CheckSpec { Id = "json" } } });
                CaseKit.Grader(c, "checker", CaseKit.Checker("values", "jsonValuesMatch", new Dictionary<string, string> { ["expected"] = json }));
                CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, OutputFlaws.WrapJson(json));
                if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                return new List<CaseInstance> { c };
            }
        }
    }
}
