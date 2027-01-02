namespace Waffle.Server.Core.Database.Postgresql.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// What the model of a subject and of a run runs on.
    /// </summary>
    internal static class SchemaV7
    {
        internal static readonly IReadOnlyList<string> Statements = new List<string>
        {
            "ALTER TABLE subjects ADD COLUMN hardware TEXT COLLATE \"C\"",
            "ALTER TABLE runs ADD COLUMN hardware TEXT COLLATE \"C\"",
            // The address of a known service says it for earlier runs too.
            "UPDATE runs SET hardware = 'Ollama Cloud' WHERE subject_access = 'api' AND (endpoint_host = 'ollama.com' OR endpoint_host LIKE '%.ollama.com')",
            "UPDATE runs SET hardware = 'OpenAI' WHERE subject_access = 'api' AND (endpoint_host = 'openai.com' OR endpoint_host LIKE '%.openai.com' OR (endpoint_host IS NULL AND provider = 'openai'))",
            "UPDATE runs SET hardware = 'Anthropic' WHERE subject_access = 'api' AND (endpoint_host = 'anthropic.com' OR endpoint_host LIKE '%.anthropic.com' OR (endpoint_host IS NULL AND provider = 'anthropic'))",
            "UPDATE runs SET hardware = 'Google' WHERE subject_access = 'api' AND (endpoint_host LIKE '%.googleapis.com' OR (endpoint_host IS NULL AND provider = 'gemini'))"
        };
    }
}
