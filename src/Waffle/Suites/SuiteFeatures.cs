namespace Waffle.Suites
{
    using System;
    using System.Linq;
    using System.Text.Json;

    /// <summary>
    /// Tells whether a document needs a version of Waffle that knows changes of built-in tests and own cases. An older version
    /// refuses such a document. Thread safe (stateless).
    /// </summary>
    public static class SuiteFeatures
    {
        private static readonly string[] _TemplateFields = new string[] { "enabled", "cases", "without", "casesOnly", "sessions", "toolIterations" };

        /// <summary>
        /// Whether a document is one with changes of a built-in suite.
        /// </summary>
        /// <param name="content">Text of the document. Not null.</param>
        /// <returns>True when it is a JSON object with the field <c>changes</c>. False for text that is not JSON.</returns>
        /// <exception cref="ArgumentNullException">Content is null.</exception>
        public static bool IsChanges(string content)
        {
            ArgumentNullException.ThrowIfNull(content);
            if (!content.Contains("changes", StringComparison.Ordinal) && !content.Contains('\\')) return false;
            return Test(content, HasChanges);
        }

        /// <summary>
        /// Whether a document holds changes of a built-in suite, or a suite file with a field that came with them: enabled, cases,
        /// without, casesOnly, sessions and toolIterations of a template, actions of its tools, and referenceToolCalls and given of a turn.
        /// </summary>
        /// <param name="content">Text of the document. Not null.</param>
        /// <returns>True when it does. False for text that is not JSON, and for fixtures and phrase lists.</returns>
        /// <exception cref="ArgumentNullException">Content is null.</exception>
        public static bool NeedsSuiteChanges(string content)
        {
            ArgumentNullException.ThrowIfNull(content);
            return Test(content, root => HasChanges(root) || Items(root, "templates").Any(IsNew));
        }

        private static bool Test(string content, Func<JsonElement, bool> test)
        {
            try
            {
                using (JsonDocument doc = JsonText.Parse(content, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip })) return test(doc.RootElement);
            }
            catch (JsonException)
            {
                return false;
            }
        }

        private static bool HasChanges(JsonElement root)
        {
            return root.ValueKind == JsonValueKind.Object && root.TryGetProperty("changes", out _);
        }

        // An older version refuses the name of a field whatever its value is.
        private static bool IsNew(JsonElement template)
        {
            if (template.ValueKind != JsonValueKind.Object) return false;
            if (_TemplateFields.Any(f => template.TryGetProperty(f, out _))) return true;
            if (template.TryGetProperty("tools", out JsonElement tools) && tools.ValueKind == JsonValueKind.Object && tools.TryGetProperty("actions", out _)) return true;
            return Items(template, "turns").Any(t => t.ValueKind == JsonValueKind.Object && (t.TryGetProperty("referenceToolCalls", out _) || t.TryGetProperty("given", out _)));
        }

        private static JsonElement[] Items(JsonElement element, string name)
        {
            return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray().ToArray() : Array.Empty<JsonElement>();
        }
    }
}
