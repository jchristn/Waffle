namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using Waffle.Server.Core.Responses;
    using Waffle.Suites;

    /// <summary>
    /// The parts of the text of a test that can change without its common text: whether it is on, its cases and the numbers of its generator.
    /// </summary>
    internal static class TestJson
    {
        /// <summary>
        /// Names of these parts. The options are among them, although only their numbers can change.
        /// </summary>
        internal static IReadOnlyList<string> Parts { get; } = new List<string> { "enabled", "casesOnly", "cases", "without", "description", "options" };

        /// <summary>
        /// The written cases.
        /// </summary>
        /// <param name="test">Test.</param>
        /// <returns>The list in the test, which is added when it has none.</returns>
        internal static JsonArray Cases(JsonObject test)
        {
            return List(test, "cases");
        }

        /// <summary>
        /// Keys of the generated cases that are left out.
        /// </summary>
        /// <param name="test">Test.</param>
        /// <returns>Keys.</returns>
        internal static List<string> Without(JsonObject test)
        {
            Require.NotNull(test, nameof(test));
            return test["without"] is JsonArray list ? list.Select(n => n?.GetValue<string>() ?? "").ToList() : new List<string>();
        }

        /// <summary>
        /// Leave a generated case out, or bring it back.
        /// </summary>
        /// <param name="test">Test.</param>
        /// <param name="key">Key.</param>
        /// <param name="leftOut">Whether to leave it out.</param>
        internal static void LeaveOut(JsonObject test, string key, bool leftOut)
        {
            Require.NotBlank(key, nameof(key));
            List<string> without = Without(test);
            without.RemoveAll(k => k == key);
            if (leftOut) without.Add(key);
            without = without.OrderBy(k => CaseKeys.Variant(k) ?? Int32.MaxValue).ThenBy(k => k, StringComparer.Ordinal).ToList();
            test["without"] = new JsonArray(without.Select(k => (JsonNode?)JsonValue.Create(k)).ToArray());
        }

        /// <summary>
        /// Key of a written case.
        /// </summary>
        /// <param name="own">Case.</param>
        /// <returns>Key.</returns>
        internal static string KeyOf(JsonNode? own)
        {
            return Text(own, "replaces") ?? CaseKeys.OwnPrefix + Text(own, "id");
        }

        /// <summary>
        /// A text of an object.
        /// </summary>
        /// <param name="node">Object.</param>
        /// <param name="name">Name of the text.</param>
        /// <returns>Text, or null.</returns>
        internal static string? Text(JsonNode? node, string name)
        {
            Require.NotBlank(name, nameof(name));
            return node is JsonObject item && item[name] is JsonValue value && value.TryGetValue(out string? text) ? text : null;
        }

        /// <summary>
        /// A switch of an object.
        /// </summary>
        /// <param name="node">Object.</param>
        /// <param name="name">Name.</param>
        /// <param name="absent">Value when it is absent.</param>
        /// <returns>Value.</returns>
        internal static bool Is(JsonNode? node, string name, bool absent)
        {
            Require.NotBlank(name, nameof(name));
            return node is JsonObject item && item[name] is JsonValue value && value.TryGetValue(out bool found) ? found : absent;
        }

        /// <summary>
        /// Turn a test or a written case on or off.
        /// </summary>
        /// <param name="node">Test or case.</param>
        /// <param name="on">Whether runs use it.</param>
        internal static void Enable(JsonNode? node, bool on)
        {
            JsonObject item = Require.NotNull(node as JsonObject, nameof(node));
            if (on) item.Remove("enabled");
            else item["enabled"] = false;
        }

        /// <summary>
        /// Leave out what says nothing, so that a test without changes is the original again.
        /// </summary>
        /// <param name="test">Test.</param>
        internal static void Tidy(JsonObject test)
        {
            Require.NotNull(test, nameof(test));
            foreach (string name in new string[] { "cases", "without" }) if (test[name] is JsonArray list && list.Count < 1) test.Remove(name);
            if (Is(test, "enabled", true) && test.ContainsKey("enabled")) test.Remove("enabled");
            if (!Is(test, "casesOnly", false)) test.Remove("casesOnly");
        }

        /// <summary>
        /// The test as its generator or its text makes it, without written cases and with every generated one.
        /// </summary>
        /// <param name="test">Test.</param>
        /// <returns>Copy.</returns>
        internal static JsonObject Bare(JsonObject test)
        {
            JsonObject ret = (JsonObject)Require.NotNull(test, nameof(test)).DeepClone();
            foreach (string name in new string[] { "enabled", "casesOnly", "cases", "without" }) ret.Remove(name);
            return ret;
        }

        /// <summary>
        /// The numbers that its generator takes.
        /// </summary>
        /// <param name="test">Test now.</param>
        /// <param name="original">Original.</param>
        /// <returns>Options, by name.</returns>
        internal static List<TestOption> Options(JsonElement test, JsonElement original)
        {
            List<TestOption> ret = new List<TestOption>();
            if (original.ValueKind != JsonValueKind.Object || !original.TryGetProperty("options", out JsonElement given) || given.ValueKind != JsonValueKind.Object) return ret;
            JsonElement now = test.ValueKind == JsonValueKind.Object && test.TryGetProperty("options", out JsonElement changed) && changed.ValueKind == JsonValueKind.Object ? changed : given;
            foreach (JsonProperty option in given.EnumerateObject().OrderBy(o => o.Name, StringComparer.Ordinal))
            {
                List<int>? first = Numbers(option.Value);
                if (first == null || ret.Any(o => o.Name == option.Name)) continue;
                List<int>? values = now.TryGetProperty(option.Name, out JsonElement value) ? Numbers(value) : null;
                ret.Add(new TestOption { Name = option.Name, List = option.Value.ValueKind == JsonValueKind.Array, Values = values ?? first, Original = first });
            }
            return ret;
        }

        /// <summary>
        /// Codes of <see cref="TestDifferences"/>.
        /// </summary>
        /// <param name="test">Test now.</param>
        /// <param name="original">Original.</param>
        /// <returns>Codes in the order of the contract.</returns>
        internal static List<string> Differences(JsonObject test, JsonObject original)
        {
            Require.NotNull(test, nameof(test));
            Require.NotNull(original, nameof(original));
            List<string> ret = new List<string>();
            JsonArray cases = test["cases"] as JsonArray ?? new JsonArray();
            if (!Is(test, "enabled", true)) ret.Add(TestDifferences.Off);
            if (Is(test, "casesOnly", false)) ret.Add(TestDifferences.CasesOnly);
            if (Text(test, "description") != Text(original, "description")) ret.Add(TestDifferences.Description);
            if (!JsonNode.DeepEquals(test["options"], original["options"])) ret.Add(TestDifferences.Options);
            if (cases.Any(c => Text(c, "replaces") == null)) ret.Add(TestDifferences.CasesAdded);
            if (cases.Any(c => Text(c, "replaces") != null)) ret.Add(TestDifferences.CasesChanged);
            if (Without(test).Count > 0) ret.Add(TestDifferences.CasesRemoved);
            return ret;
        }

        private static List<int>? Numbers(JsonElement value)
        {
            List<JsonElement> items = value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().ToList() : new List<JsonElement> { value };
            List<int> ret = new List<int>();
            foreach (JsonElement item in items)
            {
                if (item.ValueKind != JsonValueKind.Number || !item.TryGetInt32(out int number) || number < 0 || number > 1000000) return null;
                ret.Add(number);
            }
            return ret.Count < 1 || ret.Count > 100 ? null : ret;
        }

        private static JsonArray List(JsonObject test, string name)
        {
            Require.NotNull(test, nameof(test));
            if (test[name] is JsonArray known) return known;
            JsonArray ret = new JsonArray();
            test[name] = ret;
            return ret;
        }
    }
}
