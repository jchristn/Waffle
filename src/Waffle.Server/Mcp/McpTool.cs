namespace Waffle.Server.Mcp
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// One tool with its role, parameters and handler.
    /// </summary>
    internal sealed class McpTool
    {
        private readonly IReadOnlyList<string> _Errors = Array.Empty<string>();

        /// <summary>
        /// Group in the documentation.
        /// </summary>
        public string Group { get; }

        /// <summary>
        /// Name.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Short title.
        /// </summary>
        public string Title { get; }

        /// <summary>
        /// Lowest role that may call it.
        /// </summary>
        public RoleEnum Role { get; }

        /// <summary>
        /// What it does, for the model that chooses it.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// Parameters, in order.
        /// </summary>
        public IReadOnlyList<McpParameter> Parameters { get; }

        /// <summary>
        /// Runs the tool and returns an object with the result.
        /// </summary>
        public Func<McpCall, Task<JsonObject>> Handler { get; }

        /// <summary>
        /// Error codes beside the ones every tool may return.
        /// </summary>
        public IReadOnlyList<string> Errors
        {
            get { return _Errors; }
            init { _Errors = Require.NotNull(value).All(ErrorCodes.Statuses.ContainsKey) ? value : throw new ArgumentException("An error code is not known.", nameof(value)); }
        }

        /// <summary>
        /// Whether it changes stored records or sends requests to a model.
        /// </summary>
        public bool Changes { get; init; } = false;

        /// <summary>
        /// Whether it stops work that is in progress.
        /// </summary>
        public bool Destructive { get; init; } = false;

        /// <summary>
        /// Whether it reaches a model endpoint.
        /// </summary>
        public bool CallsModel { get; init; } = false;

        /// <summary>
        /// Whether its result may hold text written by an evaluated model or a command.
        /// </summary>
        public bool HasContent { get; init; } = false;

        /// <summary>
        /// Whether it returns pages.
        /// </summary>
        public bool IsList { get; init; } = false;

        /// <summary>
        /// Create a tool.
        /// </summary>
        /// <param name="group">Group in the documentation.</param>
        /// <param name="name">Name.</param>
        /// <param name="title">Short title.</param>
        /// <param name="role">Lowest role that may call it.</param>
        /// <param name="description">What it does.</param>
        /// <param name="parameters">Parameters with different names.</param>
        /// <param name="handler">Handler.</param>
        public McpTool(string group, string name, string title, RoleEnum role, string description, IReadOnlyList<McpParameter> parameters, Func<McpCall, Task<JsonObject>> handler)
        {
            Group = Require.NotBlank(group, nameof(group));
            Name = Require.NotBlank(name, nameof(name));
            Title = Require.NotBlank(title, nameof(title));
            Role = Require.Defined(role, nameof(role));
            Description = Require.NotBlank(description, nameof(description));
            Parameters = Require.NotNull(parameters, nameof(parameters));
            Handler = Require.NotNull(handler, nameof(handler));
            if (parameters.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() != parameters.Count) throw new ArgumentException("The tool " + name + " has two parameters with one name.", nameof(parameters));
        }

        /// <summary>
        /// Build the JSON schema of the arguments.
        /// </summary>
        /// <returns>Schema.</returns>
        public JsonObject Schema()
        {
            JsonObject properties = new JsonObject();
            foreach (McpParameter parameter in Parameters) properties[parameter.Name] = parameter.Schema();
            JsonObject ret = new JsonObject { ["type"] = "object", ["properties"] = properties };
            JsonNode?[] required = Parameters.Where(p => p.Required).Select(p => (JsonNode?)JsonValue.Create(p.Name)).ToArray();
            if (required.Length > 0) ret["required"] = new JsonArray(required);
            ret["additionalProperties"] = false;
            return ret;
        }

        /// <summary>
        /// Check the arguments and add defaults.
        /// </summary>
        /// <param name="json">Arguments as JSON, or null for none.</param>
        /// <returns>Arguments.</returns>
        /// <exception cref="ServerException"><c>validationFailed</c> with every wrong field.</exception>
        public JsonObject Check(string? json)
        {
            JsonObject given;
            try
            {
                given = String.IsNullOrWhiteSpace(json) ? new JsonObject() : JsonNode.Parse(json) as JsonObject ?? new JsonObject();
                // Reading a name finds one that is given twice.
                given.ContainsKey("");
            }
            catch (Exception e) when (e is JsonException || e is ArgumentException)
            {
                throw new ServerException(ErrorCodes.InvalidJson, "The arguments are not valid JSON.", null, null, e);
            }
            ServerException error = new ServerException(ErrorCodes.ValidationFailed, "Some arguments of " + Name + " are not valid.");
            JsonObject ret = new JsonObject();
            string known = Parameters.Count < 1 ? "This tool has no parameters." : "The parameters are " + String.Join(", ", Parameters.Select(p => p.Name)) + ".";
            foreach (string name in given.Select(i => i.Key).Where(n => Parameters.All(p => p.Name != n)).Take(20)) error.Field(name.Length > 64 ? name.Substring(0, 64) : name, "unknown", "There is no such parameter. " + known);
            foreach (McpParameter parameter in Parameters)
            {
                JsonNode? value = given[parameter.Name];
                if (value != null)
                {
                    JsonNode? good = parameter.Check(value, error);
                    if (good != null) ret[parameter.Name] = good;
                }
                else if (parameter.Required)
                {
                    error.Field(parameter.Name, "required", "`" + parameter.Name + "` is required.");
                }
                else if (parameter.Default != null)
                {
                    ret[parameter.Name] = JsonNode.Parse(parameter.Default);
                }
            }
            if (error.Fields.Count > 0) throw error;
            return ret;
        }
    }
}
