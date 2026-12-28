namespace Waffle.Server.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Serialization.Metadata;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// Reads a request body. Text that is no JSON object is <c>invalidJson</c>. A field that does not exist, or whose value has
    /// the wrong type, is <c>validationFailed</c> with its name as the caller wrote it, and every such field is reported at
    /// once. Thread safe (stateless).
    /// </summary>
    public static class RequestReader
    {
        private const int _MaxProblems = 100;
        private const string _Tenant = "tenantId";

        /// <summary>
        /// Read a body.
        /// </summary>
        /// <typeparam name="T">Request.</typeparam>
        /// <param name="body">UTF-8 text.</param>
        /// <param name="record">The record that a client may send back with its changes. Fields that only the record has are left out. Null accepts none.</param>
        /// <returns>Request.</returns>
        /// <exception cref="ServerException"><c>invalidJson</c> or <c>validationFailed</c>.</exception>
        public static T Read<T>(ReadOnlyMemory<byte> body, Type? record = null) where T : class
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = ServerJson.Options.MaxDepth });
                return Read<T>(document.RootElement, record);
            }
            catch (JsonException e)
            {
                throw new ServerException(ErrorCodes.InvalidJson, "The body is not valid JSON" + (e.LineNumber == null ? "." : ": line " + (e.LineNumber + 1) + ", byte " + (e.BytePositionInLine + 1) + "."), null, null, e);
            }
        }

        /// <summary>
        /// Read a request from JSON that is already parsed.
        /// </summary>
        /// <typeparam name="T">Request.</typeparam>
        /// <param name="body">JSON.</param>
        /// <param name="record">The record that a client may send back with its changes. Fields that only the record has are left out. Null accepts none.</param>
        /// <returns>Request.</returns>
        /// <exception cref="ServerException"><c>invalidJson</c> or <c>validationFailed</c>.</exception>
        public static T Read<T>(JsonElement body, Type? record = null) where T : class
        {
            if (body.ValueKind != JsonValueKind.Object) throw new ServerException(ErrorCodes.InvalidJson, "The body must be a JSON object.");
            JsonTypeInfo type = ServerJson.Options.GetTypeInfo(typeof(T));
            HashSet<string> ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { _Tenant };
            if (record != null) ignored.UnionWith(ServerJson.Options.GetTypeInfo(record).Properties.Select(p => p.Name));
            ServerException error = new ServerException(ErrorCodes.ValidationFailed, "Some fields are not valid.");
            Check(body, type, "", ignored, error);
            if (error.Fields.Count > 0) throw Summarize(error);
            JsonElement known = body;
            if (body.EnumerateObject().Any(p => Find(type, p.Name) == null)) known = JsonSerializer.SerializeToElement(body.EnumerateObject().Where(p => Find(type, p.Name) != null).GroupBy(p => p.Name).ToDictionary(g => g.Key, g => g.Last().Value));
            try
            {
                return known.Deserialize<T>(ServerJson.Options)!;
            }
            catch (JsonException e)
            {
                string field = String.IsNullOrEmpty(e.Path) || e.Path == "$" ? "body" : e.Path.StartsWith("$.", StringComparison.Ordinal) ? e.Path.Substring(2) : e.Path;
                throw ServerException.Invalid(field, "invalid", "`" + field + "` has a value that cannot be read.");
            }
            catch (FieldException)
            {
                // The setter knows its own name only. Inside a list or another record the caller needs the whole path.
                Refused(known, type, "", error);
                if (error.Fields.Count < 1 || error.Fields.All(f => !f.Field.Contains('.', StringComparison.Ordinal))) throw;
                throw Summarize(error);
            }
        }

        // Finds the innermost records whose setters refuse a value.
        private static void Refused(JsonElement value, JsonTypeInfo type, string path, ServerException error)
        {
            if (error.Fields.Count >= _MaxProblems || type.Kind == JsonTypeInfoKind.None) return;
            FieldException? refused = null;
            try
            {
                value.Deserialize(type);
            }
            catch (FieldException e)
            {
                refused = e;
            }
            if (refused == null) return;
            int before = error.Fields.Count;
            if (type.Kind == JsonTypeInfoKind.Object && value.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty property in value.EnumerateObject())
                {
                    JsonPropertyInfo? known = Find(type, property.Name);
                    if (known != null) Refused(property.Value, ServerJson.Options.GetTypeInfo(known.PropertyType), path.Length < 1 ? known.Name : path + "." + known.Name, error);
                }
            }
            else if (type.Kind == JsonTypeInfoKind.Enumerable && value.ValueKind == JsonValueKind.Array)
            {
                int at = 0;
                foreach (JsonElement item in value.EnumerateArray()) Refused(item, ServerJson.Options.GetTypeInfo(type.ElementType!), path + "[" + at++ + "]", error);
            }
            else if (type.Kind == JsonTypeInfoKind.Dictionary && value.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty property in value.EnumerateObject()) Refused(property.Value, ServerJson.Options.GetTypeInfo(type.ElementType!), path + "." + property.Name, error);
            }
            if (error.Fields.Count > before || type.Kind != JsonTypeInfoKind.Object) return;
            string name = JsonNamingPolicy.CamelCase.ConvertName(refused.Field);
            Add(error, path.Length < 1 ? name : path + "." + name, refused.Code, refused.Message);
        }

        private static void Check(JsonElement value, JsonTypeInfo type, string path, HashSet<string>? ignored, ServerException error)
        {
            if (error.Fields.Count >= _MaxProblems || value.ValueKind == JsonValueKind.Null && !type.Type.IsValueType) return;
            switch (type.Kind)
            {
                case JsonTypeInfoKind.Object:
                    if (!Expect(value, JsonValueKind.Object, path, "an object", error)) return;
                    foreach (JsonProperty property in value.EnumerateObject())
                    {
                        string name = path.Length < 1 ? property.Name : path + "." + property.Name;
                        JsonPropertyInfo? known = Find(type, property.Name);
                        if (known != null) Check(property.Value, ServerJson.Options.GetTypeInfo(known.PropertyType), name, null, error);
                        else if (ignored?.Contains(property.Name) != true) Add(error, name, "unknown", "There is no field `" + name + "` here." + Hint(type, property.Name));
                    }
                    return;
                case JsonTypeInfoKind.Enumerable:
                    if (!Expect(value, JsonValueKind.Array, path, "a list", error)) return;
                    int at = 0;
                    foreach (JsonElement item in value.EnumerateArray()) Check(item, ServerJson.Options.GetTypeInfo(type.ElementType!), path + "[" + at++ + "]", null, error);
                    return;
                case JsonTypeInfoKind.Dictionary:
                    if (!Expect(value, JsonValueKind.Object, path, "an object", error)) return;
                    foreach (JsonProperty property in value.EnumerateObject()) Check(property.Value, ServerJson.Options.GetTypeInfo(type.ElementType!), path + "." + property.Name, null, error);
                    return;
                default:
                    try
                    {
                        value.Deserialize(type);
                    }
                    catch (Exception e) when (e is JsonException || e is FormatException || e is InvalidOperationException)
                    {
                        Add(error, path, "invalid", "`" + path + "` must be " + Describe(Nullable.GetUnderlyingType(type.Type) ?? type.Type) + ".");
                    }
                    return;
            }
        }

        private static bool Expect(JsonElement value, JsonValueKind kind, string path, string what, ServerException error)
        {
            if (value.ValueKind == kind) return true;
            Add(error, path, "invalid", "`" + path + "` must be " + what + ".");
            return false;
        }

        private static void Add(ServerException error, string field, string code, string message)
        {
            if (error.Fields.Count < _MaxProblems) error.Field(field, code, message);
        }

        private static JsonPropertyInfo? Find(JsonTypeInfo type, string name)
        {
            // Without a setter the serializer would pass over the value.
            return type.Properties.FirstOrDefault(p => p.Set != null && String.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        private static string Hint(JsonTypeInfo type, string name)
        {
            string? near = NearestName.Find(name, type.Properties.Where(p => p.Set != null).Select(p => p.Name).ToList());
            return near == null ? "" : " Did you mean `" + near + "`?";
        }

        private static string Describe(Type type)
        {
            if (type.IsEnum) return "one of " + String.Join(", ", Enum.GetValuesAsUnderlyingType(type).Cast<object>().Select(v => ServerJson.EnumText((Enum)Enum.ToObject(type, v))).Distinct());
            if (type == typeof(string)) return "text";
            if (type == typeof(bool)) return "true or false";
            if (type == typeof(int) || type == typeof(long)) return "a whole number";
            if (type == typeof(double) || type == typeof(decimal)) return "a number";
            if (type == typeof(DateTime)) return "a time such as 2026-01-31T12:00:00Z";
            return "a value of another type";
        }

        private static ServerException Summarize(ServerException error)
        {
            ServerException ret = new ServerException(error.Code, String.Join(" ", error.Fields.Take(3).Select(f => f.Message)));
            ret.Fields.AddRange(error.Fields);
            return ret;
        }
    }
}
