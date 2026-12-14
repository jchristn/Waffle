namespace Waffle.Judging
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Detects a model family from a model name with a small built-in prefix map. The name is lowercased and split
    /// at "/", ".", ":" and "@"; the family is the first map entry that some part starts with. Families:
    /// anthropic (claude), openai (gpt, chatgpt, codex, o1 to o9), google (gemini, gemma), meta (llama), qwen
    /// (qwen, qwq), mistral (mistral, mixtral, codestral, ministral, magistral, devstral), deepseek, microsoft (phi),
    /// xai (grok), cohere (command). Thread safe (stateless).
    /// </summary>
    public static class ModelFamily
    {
        private static readonly List<KeyValuePair<string, string>> _Map = new List<KeyValuePair<string, string>>
        {
            new KeyValuePair<string, string>("claude", "anthropic"),
            new KeyValuePair<string, string>("chatgpt", "openai"),
            new KeyValuePair<string, string>("gpt", "openai"),
            new KeyValuePair<string, string>("codex", "openai"),
            new KeyValuePair<string, string>("gemini", "google"),
            new KeyValuePair<string, string>("gemma", "google"),
            new KeyValuePair<string, string>("llama", "meta"),
            new KeyValuePair<string, string>("qwen", "qwen"),
            new KeyValuePair<string, string>("qwq", "qwen"),
            new KeyValuePair<string, string>("mistral", "mistral"),
            new KeyValuePair<string, string>("mixtral", "mistral"),
            new KeyValuePair<string, string>("codestral", "mistral"),
            new KeyValuePair<string, string>("ministral", "mistral"),
            new KeyValuePair<string, string>("magistral", "mistral"),
            new KeyValuePair<string, string>("devstral", "mistral"),
            new KeyValuePair<string, string>("deepseek", "deepseek"),
            new KeyValuePair<string, string>("phi", "microsoft"),
            new KeyValuePair<string, string>("grok", "xai"),
            new KeyValuePair<string, string>("command", "cohere")
        };

        private static readonly Regex _OSeries = new Regex(@"^o[1-9](\b|-|$)", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        /// <summary>
        /// Detect the family.
        /// </summary>
        /// <param name="model">Model name.</param>
        /// <returns>Family id, or null when unknown.</returns>
        public static string? Detect(string? model)
        {
            if (String.IsNullOrWhiteSpace(model)) return null;
            List<string> parts = model.Trim().ToLowerInvariant().Split(new char[] { '/', '.', ':', '@' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            foreach (KeyValuePair<string, string> kvp in _Map)
                if (parts.Any(p => p.StartsWith(kvp.Key, StringComparison.Ordinal))) return kvp.Value;
            if (parts.Any(p => _OSeries.IsMatch(p))) return "openai";
            return null;
        }
    }
}
