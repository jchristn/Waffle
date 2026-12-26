namespace Test.Shared.Server.Docs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// The settings in two files of the dashboard: the English names and descriptions that the other languages are
    /// translated from, and the settings of the mock server. Both come from <see cref="SettingsCatalog"/>.
    /// </summary>
    internal static class SettingsTexts
    {
        private const string _Title = "serverSetting.";
        private const string _Help = "serverSettingHelp.";
        private static readonly string[] _State = new string[] { "value", "isSet", "overridden", "pendingRestart" };
        private static readonly JsonSerializerOptions _Indented = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        private static readonly JsonSerializerOptions _Line = new JsonSerializerOptions(ServerJson.Options) { WriteIndented = false, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        /// <summary>
        /// The English catalog of the dashboard with the names and descriptions of the settings, and none of settings that
        /// do not exist. Every other text stays.
        /// </summary>
        /// <param name="catalog">Content of <c>en.json</c>.</param>
        /// <returns>New content.</returns>
        internal static string English(string catalog)
        {
            ArgumentNullException.ThrowIfNull(catalog);
            SortedDictionary<string, string> texts = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> text in JsonSerializer.Deserialize<Dictionary<string, string>>(catalog) ?? new Dictionary<string, string>())
            {
                if (!text.Key.StartsWith(_Title, StringComparison.Ordinal) && !text.Key.StartsWith(_Help, StringComparison.Ordinal)) texts[text.Key] = text.Value;
            }
            foreach (SettingDefinition setting in SettingsCatalog.All)
            {
                texts[_Title + setting.Name] = setting.Title;
                texts[_Help + setting.Name] = setting.Description;
            }
            return JsonSerializer.Serialize(texts, _Indented).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
        }

        /// <summary>
        /// The settings of the mock server, one in a line. What the mock server pretends about a setting stays: its value,
        /// and whether the environment sets it or it waits for a restart.
        /// </summary>
        /// <param name="mock">Content of <c>mock/settings.json</c>.</param>
        /// <returns>New content.</returns>
        internal static string Mock(string mock)
        {
            ArgumentNullException.ThrowIfNull(mock);
            Dictionary<string, JsonObject> old = (JsonNode.Parse(mock) as JsonArray ?? new JsonArray()).OfType<JsonObject>().ToDictionary(s => s["name"]!.GetValue<string>(), s => s);
            List<string> lines = new List<string>();
            foreach (SettingInfo setting in SettingsManager.Load(null, n => null).Describe().Settings)
            {
                JsonObject line = JsonSerializer.SerializeToNode(setting, _Line)!.AsObject();
                if (old.TryGetValue(setting.Name, out JsonObject? before)) foreach (string field in _State) line[field] = before[field]?.DeepClone();
                lines.Add("  " + line.ToJsonString(_Line));
            }
            return "[\n" + String.Join(",\n", lines) + "\n]\n";
        }
    }
}
