namespace Waffle.Server.Mcp
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// One parameter of a tool. Its JSON schema and its check come from the same limits, so they cannot differ.
    /// </summary>
    internal sealed class McpParameter
    {
        /// <summary>
        /// Name.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Type.
        /// </summary>
        public McpParameterTypeEnum Type { get; }

        /// <summary>
        /// Description.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// Whether a call must give it.
        /// </summary>
        public bool Required { get; private init; } = false;

        /// <summary>
        /// Smallest number, or null for a type that is not a number.
        /// </summary>
        public decimal? Minimum { get; private init; } = null;

        /// <summary>
        /// Largest number, or null for a type that is not a number.
        /// </summary>
        public decimal? Maximum { get; private init; } = null;

        /// <summary>
        /// Most characters of a text, or of each text in a list or map.
        /// </summary>
        public int? MaxLength { get; private init; } = null;

        /// <summary>
        /// Most entries of a list or map.
        /// </summary>
        public int? MaxItems { get; private init; } = null;

        /// <summary>
        /// The only values allowed, or null for any.
        /// </summary>
        public IReadOnlyList<string>? Values { get; private init; } = null;

        /// <summary>
        /// Value used when a call leaves it out, as JSON. Null means none.
        /// </summary>
        public string? Default { get; private init; } = null;

        private McpParameter(string name, McpParameterTypeEnum type, string description)
        {
            Name = Require.NotBlank(name, nameof(name));
            Type = Require.Defined(type, nameof(type));
            Description = Require.NotBlank(description, nameof(description));
        }

        /// <summary>
        /// A record id.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="description">Description.</param>
        /// <param name="required">Whether it must be given.</param>
        /// <returns>Parameter.</returns>
        public static McpParameter Id(string name, string description, bool required = true)
        {
            Require.NotNull(name, nameof(name));
            Require.NotNull(description, nameof(description));
            return Text(name, description, 64, required);
        }

        /// <summary>
        /// The confirmation that a tool needs before it deletes or stops something.
        /// </summary>
        /// <param name="expected">What the caller has to send, in words.</param>
        /// <returns>Parameter.</returns>
        public static McpParameter Confirm(string expected)
        {
            Require.NotBlank(expected, nameof(expected));
            return Text("confirm", "Confirmation: " + expected + ". Ask the user before you send it. With any other text nothing happens, and the error says what would happen.", 128, true);
        }

        /// <summary>
        /// Text.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="description">Description.</param>
        /// <param name="maxLength">Most characters, at least 1.</param>
        /// <param name="required">Whether it must be given.</param>
        /// <returns>Parameter.</returns>
        public static McpParameter Text(string name, string description, int maxLength, bool required = false)
        {
            Require.NotNull(name, nameof(name));
            Require.NotNull(description, nameof(description));
            return new McpParameter(name, McpParameterTypeEnum.Text, description) { MaxLength = Require.Range(maxLength, 1, Int32.MaxValue, nameof(maxLength)), Required = required };
        }

        /// <summary>
        /// One of a few texts.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="description">Description.</param>
        /// <param name="values">Allowed values, at least one.</param>
        /// <param name="standard">Default, or null.</param>
        /// <param name="required">Whether it must be given.</param>
        /// <returns>Parameter.</returns>
        public static McpParameter Choice(string name, string description, IReadOnlyList<string> values, string? standard = null, bool required = false)
        {
            Require.NotNull(name, nameof(name));
            Require.NotNull(description, nameof(description));
            Require.NotNull(values, nameof(values));
            if (values.Count < 1) throw new ArgumentException("Give at least one value.", nameof(values));
            if (standard != null && !values.Contains(standard, StringComparer.Ordinal)) throw new ArgumentException("The default is not one of the values.", nameof(standard));
            return new McpParameter(name, McpParameterTypeEnum.Text, description) { Values = values, Required = required, Default = standard == null ? null : JsonSerializer.Serialize(standard) };
        }

        /// <summary>
        /// A whole number.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="description">Description.</param>
        /// <param name="minimum">Smallest value.</param>
        /// <param name="maximum">Largest value, at least the smallest.</param>
        /// <param name="standard">Default inside the range, or null.</param>
        /// <returns>Parameter.</returns>
        public static McpParameter Whole(string name, string description, long minimum, long maximum, long? standard = null)
        {
            Require.NotNull(name, nameof(name));
            Require.NotNull(description, nameof(description));
            Require.Range(maximum, minimum, Int64.MaxValue, nameof(maximum));
            Require.Range(standard, minimum, maximum, nameof(standard));
            return new McpParameter(name, McpParameterTypeEnum.Whole, description) { Minimum = minimum, Maximum = maximum, Default = standard?.ToString(CultureInfo.InvariantCulture) };
        }

        /// <summary>
        /// A number.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="description">Description.</param>
        /// <param name="minimum">Smallest value.</param>
        /// <param name="maximum">Largest value, at least the smallest.</param>
        /// <param name="standard">Default inside the range, or null.</param>
        /// <returns>Parameter.</returns>
        public static McpParameter Number(string name, string description, decimal minimum, decimal maximum, decimal? standard = null)
        {
            Require.NotNull(name, nameof(name));
            Require.NotNull(description, nameof(description));
            Require.Range(maximum, minimum, Decimal.MaxValue, nameof(maximum));
            Require.Range(standard, minimum, maximum, nameof(standard));
            return new McpParameter(name, McpParameterTypeEnum.Number, description) { Minimum = minimum, Maximum = maximum, Default = standard?.ToString(CultureInfo.InvariantCulture) };
        }

        /// <summary>
        /// True or false.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="description">Description.</param>
        /// <param name="standard">Default, or null.</param>
        /// <returns>Parameter.</returns>
        public static McpParameter Flag(string name, string description, bool? standard = null)
        {
            Require.NotNull(name, nameof(name));
            Require.NotNull(description, nameof(description));
            return new McpParameter(name, McpParameterTypeEnum.Flag, description) { Default = standard == null ? null : standard.Value ? "true" : "false" };
        }

        /// <summary>
        /// A time.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="description">Description.</param>
        /// <returns>Parameter.</returns>
        public static McpParameter Time(string name, string description)
        {
            Require.NotNull(name, nameof(name));
            Require.NotNull(description, nameof(description));
            return new McpParameter(name, McpParameterTypeEnum.Time, description);
        }

        /// <summary>
        /// A list of texts.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="description">Description.</param>
        /// <param name="maxItems">Most entries, at least 1.</param>
        /// <param name="maxLength">Most characters of one entry, at least 1.</param>
        /// <param name="required">Whether it must be given.</param>
        /// <returns>Parameter.</returns>
        public static McpParameter Texts(string name, string description, int maxItems, int maxLength, bool required = false)
        {
            Require.NotNull(name, nameof(name));
            Require.NotNull(description, nameof(description));
            return new McpParameter(name, McpParameterTypeEnum.Texts, description) { MaxItems = Require.Range(maxItems, 1, Int32.MaxValue, nameof(maxItems)), MaxLength = Require.Range(maxLength, 1, Int32.MaxValue, nameof(maxLength)), Required = required };
        }

        /// <summary>
        /// Names with text values.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="description">Description.</param>
        /// <param name="maxItems">Most entries, at least 1.</param>
        /// <param name="maxLength">Most characters of one value, at least 1.</param>
        /// <returns>Parameter.</returns>
        public static McpParameter Map(string name, string description, int maxItems, int maxLength)
        {
            Require.NotNull(name, nameof(name));
            Require.NotNull(description, nameof(description));
            return new McpParameter(name, McpParameterTypeEnum.Map, description) { MaxItems = Require.Range(maxItems, 1, Int32.MaxValue, nameof(maxItems)), MaxLength = Require.Range(maxLength, 1, Int32.MaxValue, nameof(maxLength)) };
        }

        /// <summary>
        /// A JSON object.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="description">Description.</param>
        /// <param name="required">Whether a call needs it.</param>
        /// <returns>Parameter.</returns>
        public static McpParameter Json(string name, string description, bool required = false)
        {
            Require.NotNull(name, nameof(name));
            Require.NotNull(description, nameof(description));
            return new McpParameter(name, McpParameterTypeEnum.Json, description) { Required = required };
        }

        /// <summary>
        /// Build the JSON schema.
        /// </summary>
        /// <returns>Schema.</returns>
        public JsonObject Schema()
        {
            JsonObject ret = new JsonObject
            {
                ["type"] = Type switch
                {
                    McpParameterTypeEnum.Whole => "integer",
                    McpParameterTypeEnum.Number => "number",
                    McpParameterTypeEnum.Flag => "boolean",
                    McpParameterTypeEnum.Texts => "array",
                    McpParameterTypeEnum.Map => "object",
                    McpParameterTypeEnum.Json => "object",
                    _ => "string"
                },
                ["description"] = Description
            };
            if (Type == McpParameterTypeEnum.Time) ret["format"] = "date-time";
            if (Minimum != null) ret["minimum"] = Minimum.Value;
            if (Maximum != null) ret["maximum"] = Maximum.Value;
            if (Values != null) ret["enum"] = new JsonArray(Values.Select(v => (JsonNode?)JsonValue.Create(v)).ToArray());
            if (Type == McpParameterTypeEnum.Text && MaxLength != null)
            {
                if (Required) ret["minLength"] = 1;
                ret["maxLength"] = MaxLength.Value;
            }
            if (Type == McpParameterTypeEnum.Texts)
            {
                ret["items"] = new JsonObject { ["type"] = "string", ["minLength"] = 1, ["maxLength"] = MaxLength!.Value };
                ret["maxItems"] = MaxItems!.Value;
            }
            if (Type == McpParameterTypeEnum.Map)
            {
                ret["additionalProperties"] = new JsonObject { ["type"] = "string", ["maxLength"] = MaxLength!.Value };
                ret["maxProperties"] = MaxItems!.Value;
            }
            if (Default != null) ret["default"] = JsonNode.Parse(Default);
            return ret;
        }

        /// <summary>
        /// Check a value and bring it into the form the services read.
        /// </summary>
        /// <param name="value">Value from the call.</param>
        /// <param name="error">Receives what is wrong.</param>
        /// <returns>Value, or null when it is wrong.</returns>
        public JsonNode? Check(JsonNode value, ServerException error)
        {
            Require.NotNull(value, nameof(value));
            Require.NotNull(error, nameof(error));
            JsonValueKind kind = value.GetValueKind();
            switch (Type)
            {
                case McpParameterTypeEnum.Text:
                    if (kind != JsonValueKind.String) return Wrong(error, "must be text");
                    string text = value.GetValue<string>();
                    if (Values != null) return Values.Contains(text, StringComparer.Ordinal) ? JsonValue.Create(text) : Fail(error, "invalid", "must be one of " + String.Join(", ", Values));
                    if (Required && String.IsNullOrWhiteSpace(text)) return Fail(error, "required", "must not be empty");
                    return text.Length > MaxLength ? Fail(error, "tooLong", "must have at most " + MaxLength + " characters") : JsonValue.Create(text);
                case McpParameterTypeEnum.Whole:
                case McpParameterTypeEnum.Number:
                    if (kind != JsonValueKind.Number) return Wrong(error, Type == McpParameterTypeEnum.Whole ? "must be a whole number" : "must be a number");
                    string range = "must be from " + Plain(Minimum!.Value) + " to " + Plain(Maximum!.Value);
                    // A number too large for a decimal is out of every range here.
                    if (!Decimal.TryParse(value.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal number)) return Fail(error, "outOfRange", range);
                    if (Type == McpParameterTypeEnum.Whole && number != Math.Truncate(number)) return Wrong(error, "must be a whole number");
                    if (number < Minimum || number > Maximum) return Fail(error, "outOfRange", range);
                    return Type == McpParameterTypeEnum.Whole ? JsonValue.Create((long)number) : JsonValue.Create(number);
                case McpParameterTypeEnum.Flag:
                    return kind == JsonValueKind.True || kind == JsonValueKind.False ? JsonValue.Create(kind == JsonValueKind.True) : Wrong(error, "must be true or false");
                case McpParameterTypeEnum.Time:
                    if (kind == JsonValueKind.String && DateTime.TryParse(value.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTime time)) return JsonValue.Create(time);
                    return Wrong(error, "must be a time such as 2026-01-31T12:00:00Z");
                case McpParameterTypeEnum.Texts:
                    if (value is not JsonArray list) return Wrong(error, "must be a list of texts");
                    if (list.Count > MaxItems) return Fail(error, "tooMany", "must have at most " + MaxItems + " entries");
                    if (list.Any(i => i == null || i.GetValueKind() != JsonValueKind.String || String.IsNullOrWhiteSpace(i.GetValue<string>()))) return Wrong(error, "must hold texts that are not empty");
                    return list.Any(i => i!.GetValue<string>().Length > MaxLength) ? Fail(error, "tooLong", "must hold texts of at most " + MaxLength + " characters") : list.DeepClone();
                case McpParameterTypeEnum.Map:
                    if (value is not JsonObject map) return Wrong(error, "must be an object with text values");
                    if (map.Count > MaxItems) return Fail(error, "tooMany", "must have at most " + MaxItems + " entries");
                    if (map.Any(i => i.Value == null || i.Value.GetValueKind() != JsonValueKind.String)) return Wrong(error, "must hold text values");
                    return map.Any(i => i.Value!.GetValue<string>().Length > MaxLength) ? Fail(error, "tooLong", "must hold values of at most " + MaxLength + " characters") : map.DeepClone();
                default:
                    return kind == JsonValueKind.Object ? value.DeepClone() : Wrong(error, "must be a JSON object");
            }
        }

        private static string Plain(decimal value)
        {
            return value.ToString("0.############################", CultureInfo.InvariantCulture);
        }

        private JsonNode? Wrong(ServerException error, string rule)
        {
            return Fail(error, "invalid", rule);
        }

        private JsonNode? Fail(ServerException error, string code, string rule)
        {
            error.Field(Name, code, "`" + Name + "` " + rule + ".");
            return null;
        }
    }
}
