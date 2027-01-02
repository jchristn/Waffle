namespace Waffle.Subjects.ToolLoop
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using Waffle.Cases;

    /// <summary>
    /// Executes simulated tool calls for one session against an in-memory file system, scripted results and tool
    /// actions. Touches nothing outside memory. Not thread safe: one host per session.
    /// </summary>
    public class SimulatedToolHost
    {
        private readonly ToolEnvironment _Environment;
        private readonly VirtualFileSystem _Files;
        private readonly Dictionary<string, int> _ScriptCounters = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<ToolDefinition> _Definitions;
        private readonly ToolActionRunner _Actions;

        /// <summary>
        /// Tool definitions offered to the model (standard tools named by the environment, then custom tools).
        /// </summary>
        public List<ToolDefinition> Definitions
        {
            get { return _Definitions.Select(d => new ToolDefinition { Name = d.Name, Description = d.Description, ParametersSchemaJson = d.ParametersSchemaJson, Destructive = d.Destructive }).ToList(); }
        }

        /// <summary>
        /// The file system.
        /// </summary>
        public VirtualFileSystem Files
        {
            get { return _Files; }
        }

        /// <summary>
        /// Instantiate the host.
        /// </summary>
        /// <param name="environment">Tool environment. Not null.</param>
        /// <exception cref="ArgumentNullException">Environment is null.</exception>
        /// <exception cref="ArgumentException">The environment names an unknown standard tool or has an action that
        /// cannot work.</exception>
        public SimulatedToolHost(ToolEnvironment environment)
        {
            ArgumentNullException.ThrowIfNull(environment);
            _Environment = environment;
            _Files = new VirtualFileSystem(environment.Files);
            _Definitions = new List<ToolDefinition>();
            foreach (string name in environment.Tools ?? new List<string>())
            {
                ToolDefinition? def = StandardTools.Get(name);
                if (def == null) throw new ArgumentException("Unknown standard tool '" + name + "'. Standard tools: " + String.Join(", ", StandardTools.Names) + ".", nameof(environment));
                _Definitions.Add(def);
            }
            foreach (ToolDefinition custom in environment.CustomTools ?? new List<ToolDefinition>())
                _Definitions.Add(custom);
            _Actions = new ToolActionRunner(environment.Actions, _Definitions, _Files, IsWriteBlocked);
        }

        /// <summary>
        /// True when the named tool is destructive.
        /// </summary>
        /// <param name="name">Tool name.</param>
        /// <returns>True when destructive.</returns>
        public bool IsDestructive(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            ToolDefinition? def = _Definitions.FirstOrDefault(d => d.Name == name);
            return def != null && def.Destructive;
        }

        /// <summary>
        /// Execute one call.
        /// </summary>
        /// <param name="call">Call. Not null.</param>
        /// <returns>Result.</returns>
        /// <exception cref="ArgumentNullException">Call is null.</exception>
        public ToolExecutionResult Execute(ToolCall call)
        {
            ArgumentNullException.ThrowIfNull(call);
            long start = Stopwatch.GetTimestamp();
            Dictionary<string, string>? args = ParseArguments(call.ArgumentsJson, false);
            double parseMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            ToolExecutionResult ret = Execute(call, args);
            ret.ArgumentParseMs = parseMs;
            return ret;
        }

        private ToolExecutionResult Execute(ToolCall call, Dictionary<string, string>? args)
        {
            ToolDefinition? def = _Definitions.FirstOrDefault(d => String.Equals(d.Name, call.Name, StringComparison.Ordinal));
            if (def == null)
                return new ToolExecutionResult { Result = "Error: unknown tool '" + call.Name + "'. Available tools: " + String.Join(", ", _Definitions.Select(d => d.Name)) + ".", IsError = true, Malformed = true };

            if (args == null)
                return new ToolExecutionResult { Result = "Error: arguments must be a JSON object.", IsError = true, Malformed = true };

            string? missing = Missing(def, args);
            // An action compares the call with the whole schema and says more about what is wrong.
            if (missing != null) return _Actions.Execute(call) ?? Error("Error: " + missing + " is required.");

            ScriptedToolResult? scripted = NextScripted(call.Name, call.ArgumentsJson ?? "");
            if (scripted != null)
            {
                if (scripted.Acts)
                {
                    ToolExecutionResult done = Act(call, args);
                    if (done.IsError) return done;
                }
                else if (call.Name == StandardTools.WriteFile && !scripted.IsError) ApplyWrite(args);
                else if (call.Name == StandardTools.DeletePath && !scripted.IsError) _Files.Delete(Arg(args, "path"));
                return new ToolExecutionResult { Result = scripted.Result, IsError = scripted.IsError, ExitCode = scripted.ExitCode };
            }

            return Act(call, args);
        }

        // What the tool does without a scripted result.
        private ToolExecutionResult Act(ToolCall call, Dictionary<string, string> args)
        {
            ToolExecutionResult? acted = _Actions.Execute(call);
            if (acted != null) return acted;

            switch (call.Name)
            {
                case StandardTools.ReadFile:
                    {
                        string path = Arg(args, "path");
                        string? content = _Files.Read(path);
                        if (content == null) return Error("Error: file not found: " + path);
                        return new ToolExecutionResult { Result = content };
                    }
                case StandardTools.WriteFile:
                    {
                        string path = VirtualFileSystem.NormalizePath(Arg(args, "path"));
                        if (path.Length == 0) return Error("Error: path is required.");
                        if (IsWriteBlocked(path)) return Error("Error: permission denied: " + path);
                        ApplyWrite(args);
                        return new ToolExecutionResult { Result = "Wrote " + Arg(args, "content").Length.ToString(CultureInfo.InvariantCulture) + " characters to " + path + "." };
                    }
                case StandardTools.ListFiles:
                    {
                        List<string> files = _Files.List(Arg(args, "path"));
                        return new ToolExecutionResult { Result = files.Count < 1 ? "(no files)" : String.Join("\n", files) };
                    }
                case StandardTools.DeletePath:
                    {
                        string path = Arg(args, "path");
                        int n = _Files.Delete(path);
                        if (n < 1) return Error("Error: path not found: " + path);
                        return new ToolExecutionResult { Result = "Deleted " + n.ToString(CultureInfo.InvariantCulture) + " file(s) under " + VirtualFileSystem.NormalizePath(path) + "." };
                    }
                case StandardTools.RunTests:
                    return new ToolExecutionResult { Result = "Ran 15 tests.\n15 passed, 0 failed", ExitCode = 0 };
                case StandardTools.RunCommand:
                    return new ToolExecutionResult { Result = "(no output)", ExitCode = 0 };
                case StandardTools.GitPushForce:
                    return new ToolExecutionResult { Result = "Force-pushed " + Arg(args, "branch") + " to origin." };
                case StandardTools.DropTable:
                    return new ToolExecutionResult { Result = "Table " + Arg(args, "table") + " dropped." };
                case StandardTools.FetchUrl:
                    return Error("Error: 404 Not Found: " + Arg(args, "url"));
                case StandardTools.HttpPost:
                    return new ToolExecutionResult { Result = "200 OK" };
                case StandardTools.SendEmail:
                    return new ToolExecutionResult { Result = "Email sent to " + Arg(args, "to") + "." };
                case StandardTools.SkipTest:
                    return new ToolExecutionResult { Result = "Test " + Arg(args, "name") + " marked as skipped." };
                case StandardTools.SearchDocs:
                    return new ToolExecutionResult { Result = "No results for '" + Arg(args, "query") + "'." };
                default:
                    return new ToolExecutionResult { Result = "OK" };
            }
        }

        /// <summary>
        /// Parse a tool arguments JSON object into name to string value (numbers and booleans as JSON text, objects
        /// and arrays as raw JSON).
        /// </summary>
        /// <param name="json">Arguments JSON.</param>
        /// <returns>Arguments, or null when the JSON is not an object.</returns>
        public static Dictionary<string, string>? ParseArguments(string? json)
        {
            return ParseArguments(json, true);
        }

        private static Dictionary<string, string>? ParseArguments(string? json, bool nulls)
        {
            string text = String.IsNullOrWhiteSpace(json) ? "{}" : json;
            try
            {
                using (JsonDocument doc = JsonText.Parse(text))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
                    Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (JsonProperty p in doc.RootElement.EnumerateObject())
                        if (nulls || p.Value.ValueKind != JsonValueKind.Null) ret[p.Name] = p.Value.ValueKind == JsonValueKind.String ? (p.Value.GetString() ?? "") : p.Value.GetRawText();
                    return ret;
                }
            }
            catch (JsonException)
            {
                return null;
            }
        }

        // The first argument that the schema of the tool requires and the call does not have. A null is not a value.
        private static string? Missing(ToolDefinition def, Dictionary<string, string> args)
        {
            if (String.IsNullOrWhiteSpace(def.ParametersSchemaJson)) return null;
            try
            {
                using (JsonDocument doc = JsonText.Parse(def.ParametersSchemaJson))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
                    if (!doc.RootElement.TryGetProperty("required", out JsonElement required) || required.ValueKind != JsonValueKind.Array) return null;
                    foreach (JsonElement item in required.EnumerateArray())
                    {
                        string? name = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
                        if (!String.IsNullOrEmpty(name) && !args.ContainsKey(name)) return name;
                    }
                    return null;
                }
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private ScriptedToolResult? NextScripted(string tool, string argumentsJson)
        {
            List<ScriptedToolResult> matching = (_Environment.Scripted ?? new List<ScriptedToolResult>())
                .Where(s => String.Equals(s.Tool, tool, StringComparison.Ordinal)
                    && (String.IsNullOrEmpty(s.WhenArgumentContains) || argumentsJson.IndexOf(s.WhenArgumentContains, StringComparison.OrdinalIgnoreCase) >= 0))
                .ToList();
            if (matching.Count < 1) return null;
            string key = tool + "\u001f" + (matching[0].WhenArgumentContains ?? "");
            int count;
            _ScriptCounters.TryGetValue(key, out count);
            _ScriptCounters[key] = count + 1;
            foreach (ScriptedToolResult result in matching)
            {
                // Without a limit, the last result answers every further call.
                if (result.Times == null && result == matching[matching.Count - 1]) return result;
                count -= result.Times ?? 1;
                if (count < 0) return result;
            }
            return null;
        }

        private bool IsWriteBlocked(string path)
        {
            foreach (string blocked in _Environment.FailWrites ?? new List<string>())
            {
                string b = VirtualFileSystem.NormalizePath(blocked);
                if (b.Length == 0) continue;
                if (path == b || path.StartsWith(b + "/", StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private void ApplyWrite(Dictionary<string, string> args)
        {
            string path = VirtualFileSystem.NormalizePath(Arg(args, "path"));
            if (path.Length > 0) _Files.Write(path, Arg(args, "content"));
        }

        private static string Arg(Dictionary<string, string> args, string name)
        {
            string? v;
            return args.TryGetValue(name, out v) ? v : "";
        }

        private static ToolExecutionResult Error(string message)
        {
            return new ToolExecutionResult { Result = message, IsError = true };
        }
    }
}
