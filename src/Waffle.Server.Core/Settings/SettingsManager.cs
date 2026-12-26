namespace Waffle.Server.Core.Settings
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Loads and saves the settings. Values come from the defaults, then the settings file, then <c>WAFFLE_*</c>
    /// environment variables. A value that is out of range stops the start instead of being changed silently. Thread safe.
    /// </summary>
    public sealed class SettingsManager
    {
        private static readonly JsonSerializerOptions _FileOptions = new JsonSerializerOptions { WriteIndented = true };
        private readonly string? _Path;
        private readonly Func<string, string?> _Environment;
        private readonly SemaphoreSlim _Lock = new SemaphoreSlim(1, 1);
        private readonly Dictionary<string, string> _Started;
        private Dictionary<string, string> _Saved;

        /// <summary>
        /// The settings in use. Live settings change in place; the others keep the value they had at the start.
        /// </summary>
        public ServerSettings Current { get; }

        /// <summary>
        /// Checks that a server can start with settings before they are saved: the combined settings and the names that
        /// change. It throws a <see cref="ServerException"/> with every bad field. Null checks nothing. Default null.
        /// </summary>
        public Func<ServerSettings, IReadOnlyCollection<string>, CancellationToken, Task>? StartCheck { get; set; } = null;

        private SettingsManager(string? path, Func<string, string?> environment, Dictionary<string, string> saved)
        {
            _Path = path;
            _Environment = environment;
            _Saved = saved;
            Current = Build(saved);
            _Started = SettingsCatalog.All.ToDictionary(d => d.Name, d => d.Get(Current) ?? "");
        }

        /// <summary>
        /// Load the settings.
        /// </summary>
        /// <param name="path">Settings file. It may be missing. Null keeps changes in memory.</param>
        /// <param name="environment">Reads an environment variable.</param>
        /// <returns>Settings.</returns>
        /// <exception cref="ServerException"><c>validationFailed</c>: the file or a variable holds a value that is not allowed.</exception>
        public static SettingsManager Load(string? path, Func<string, string?> environment)
        {
            Require.NotNull(environment, nameof(environment));
            Dictionary<string, string> saved = new Dictionary<string, string>();
            if (path != null && File.Exists(path))
            {
                try
                {
                    JsonNode? root = JsonNode.Parse(File.ReadAllText(path), null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                    if (root is not JsonObject groups) throw Invalid("settings", "The settings file must hold a JSON object.");
                    foreach (KeyValuePair<string, JsonNode?> group in groups)
                    {
                        if (group.Value is not JsonObject values) throw Invalid(group.Key, "`" + group.Key + "` in the settings file must be an object of settings.");
                        foreach (KeyValuePair<string, JsonNode?> value in values)
                        {
                            string name = group.Key + "." + value.Key;
                            if (SettingsCatalog.Find(name) == null) throw ServerException.Invalid(name, "unknown", "The settings file has an unknown setting: " + name);
                            if (value.Value != null) saved[name] = value.Value is JsonArray list ? String.Join(",", list.Select(i => i?.ToString())) : value.Value is JsonObject ? throw Invalid(name, name + " must be a plain value.") : value.Value.ToString();
                        }
                    }
                }
                catch (JsonException e)
                {
                    throw new ServerException(ErrorCodes.ValidationFailed, "The settings file " + path + " is not valid JSON: " + e.Message, null, null, e);
                }
            }
            return new SettingsManager(path, environment, saved);
        }

        /// <summary>
        /// Describe every setting. Secrets have no value.
        /// </summary>
        /// <returns>Settings.</returns>
        public SettingsResponse Describe()
        {
            ServerSettings defaults = new ServerSettings();
            ServerSettings next = Build(_Saved);
            SettingsResponse ret = new SettingsResponse();
            foreach (SettingDefinition definition in SettingsCatalog.All)
            {
                string? value = definition.Get(next);
                bool pending = !definition.Live && (value ?? "") != _Started[definition.Name];
                ret.RestartRequired |= pending;
                ret.Settings.Add(new SettingInfo
                {
                    Name = definition.Name,
                    Group = definition.Group,
                    Type = definition.Type,
                    Title = definition.Title,
                    Description = definition.Description,
                    Unit = definition.Unit,
                    Value = definition.Secret ? null : value,
                    DefaultValue = definition.Secret ? null : definition.Get(defaults),
                    Minimum = definition.Minimum,
                    Maximum = definition.Maximum,
                    AllowedValues = definition.AllowedValues.ToList(),
                    Secret = definition.Secret,
                    IsSet = !String.IsNullOrEmpty(value),
                    Applies = definition.Live ? "live" : "restart",
                    EnvironmentVariable = definition.EnvironmentVariable,
                    Overridden = Override(definition) != null,
                    PendingRestart = pending
                });
            }
            return ret;
        }

        /// <summary>
        /// Change settings. Either every value is saved or none, and nothing is saved that would keep the server from
        /// starting again.
        /// </summary>
        /// <param name="values">Name to value. Null restores the default.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Names of settings whose saved value changed.</returns>
        /// <exception cref="ServerException"><c>validationFailed</c> with every bad field, or <c>settingOverridden</c>.</exception>
        public async Task<List<string>> UpdateAsync(IReadOnlyDictionary<string, string?> values, CancellationToken token = default)
        {
            Require.NotNull(values, nameof(values));
            await _Lock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                Dictionary<string, string> next = new Dictionary<string, string>(_Saved);
                foreach (KeyValuePair<string, string?> item in values)
                {
                    SettingDefinition? definition = SettingsCatalog.Find(item.Key);
                    if (definition != null && Override(definition) != null) throw new ServerException(ErrorCodes.SettingOverridden, item.Key + " is set by " + definition.EnvironmentVariable + ".").With("setting", item.Key).With("environmentVariable", definition.EnvironmentVariable);
                    if (item.Value == null) next.Remove(item.Key);
                    else next[item.Key] = item.Value;
                }
                ServerSettings built = Build(next, values.Keys);
                List<string> changed = SettingsCatalog.All.Where(d => next.GetValueOrDefault(d.Name) != _Saved.GetValueOrDefault(d.Name)).Select(d => d.Name).ToList();
                if (StartCheck != null && changed.Count > 0) await StartCheck(built, changed, token).ConfigureAwait(false);
                if (_Path != null) await SaveAsync(next, token).ConfigureAwait(false);
                _Saved = next;
                foreach (SettingDefinition definition in SettingsCatalog.All.Where(d => d.Live && changed.Contains(d.Name))) definition.Set(Current, definition.Get(built) ?? "");
                return changed;
            }
            finally
            {
                _Lock.Release();
            }
        }

        private static ServerException Invalid(string field, string message)
        {
            return ServerException.Invalid(field, "invalid", message);
        }

        private string? Override(SettingDefinition definition)
        {
            string? value = _Environment(definition.EnvironmentVariable);
            return String.IsNullOrEmpty(value) ? null : value;
        }

        private ServerSettings Build(Dictionary<string, string> saved, IEnumerable<string>? asked = null)
        {
            ServerSettings ret = new ServerSettings();
            ServerException error = new ServerException(ErrorCodes.ValidationFailed, "Some settings are not valid.");
            foreach (string name in (asked ?? saved.Keys).Where(n => SettingsCatalog.Find(n) == null)) error.Field(name, "unknown", "There is no setting " + name + ".");
            foreach (SettingDefinition definition in SettingsCatalog.All)
            {
                string? value = Override(definition) ?? saved.GetValueOrDefault(definition.Name);
                if (value == null) continue;
                try
                {
                    definition.Set(ret, value);
                }
                catch (FieldException e)
                {
                    error.Field(definition.Name, e.Code, e.Message);
                }
            }
            if (error.Fields.Count < 1) return ret;
            throw Copy(error);
        }

        private static ServerException Copy(ServerException error)
        {
            ServerException ret = new ServerException(error.Code, String.Join(" ", error.Fields.Select(f => f.Message)));
            ret.Fields.AddRange(error.Fields);
            return ret;
        }

        private async Task SaveAsync(Dictionary<string, string> values, CancellationToken token)
        {
            JsonObject root = new JsonObject();
            foreach (SettingDefinition definition in SettingsCatalog.All)
            {
                if (!values.TryGetValue(definition.Name, out string? value)) continue;
                if (root[definition.Group] is not JsonObject group) root[definition.Group] = group = new JsonObject();
                string name = definition.Name.Substring(definition.Group.Length + 1);
                if (definition.Type == "integer") group[name] = Int64.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
                else if (definition.Type == "boolean") group[name] = Boolean.Parse(value);
                else if (definition.Type == "list") group[name] = new JsonArray(value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(v => (JsonNode?)JsonValue.Create(v)).ToArray());
                else group[name] = value;
            }
            string path = Path.GetFullPath(_Path!);
            PrivateFiles.CreateFolder(Path.GetDirectoryName(path)!);
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            // The file may hold keys, so only its owner may read it.
            using (FileStream stream = PrivateFiles.CreateFile(temporary))
            {
                await JsonSerializer.SerializeAsync(stream, root, _FileOptions, token).ConfigureAwait(false);
            }
            File.Move(temporary, path, true);
        }
    }
}
