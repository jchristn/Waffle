namespace Waffle.Configuration
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Writes a run profile inside another JSON document in the run profile file format. Thread safe.
    /// </summary>
    public sealed class RunProfileConverter : JsonConverter<RunProfile>
    {
        /// <inheritdoc />
        public override RunProfile? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            ArgumentNullException.ThrowIfNull(typeToConvert);
            ArgumentNullException.ThrowIfNull(options);
            using (JsonDocument doc = JsonDocument.ParseValue(ref reader))
            {
                List<string> problems = new List<string>();
                RunProfile? profile = RunProfileJson.TryParse(doc.RootElement.GetRawText(), problems);
                if (problems.Count > 0) throw new JsonException("The run profile is invalid: " + String.Join("; ", problems));
                return profile;
            }
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, RunProfile value, JsonSerializerOptions options)
        {
            ArgumentNullException.ThrowIfNull(writer);
            ArgumentNullException.ThrowIfNull(value);
            ArgumentNullException.ThrowIfNull(options);
            using (JsonDocument doc = JsonDocument.Parse(RunProfileJson.Serialize(value, false))) doc.RootElement.WriteTo(writer);
        }
    }
}
