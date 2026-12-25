namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;

    /// <summary>
    /// An output schema that is a JSON Schema. The JSON may be the whole output or a fenced block in it. Thread safe.
    /// </summary>
    public sealed class JsonPackOutputSchema : IPackOutputSchema
    {
        private readonly string _Schema;

        /// <summary>
        /// Instantiate the schema.
        /// </summary>
        /// <param name="schemaJson">JSON Schema with the keywords that outputSchema of a pack may use. Not blank.</param>
        /// <exception cref="ArgumentException">Blank, not JSON, or not a schema that can be checked.</exception>
        public JsonPackOutputSchema(string schemaJson)
        {
            Guard.NotBlank(schemaJson, nameof(schemaJson));
            List<PackProblem> problems = new List<PackProblem>();
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(schemaJson)) PackSchemaChecker.Check(doc.RootElement, "$", problems);
            }
            catch (JsonException ex)
            {
                throw new ArgumentException("The schema is not valid JSON: " + ex.Message, nameof(schemaJson), ex);
            }
            if (problems.Count > 0) throw new ArgumentException("The schema cannot be used: " + String.Join("; ", problems.Take(5).Select(p => p.ToString())), nameof(schemaJson));
            _Schema = schemaJson;
        }

        /// <inheritdoc />
        public string? FindProblem(string output)
        {
            ArgumentNullException.ThrowIfNull(output);
            return RubricTaskGrader.SchemaProblem(_Schema, output);
        }
    }
}
