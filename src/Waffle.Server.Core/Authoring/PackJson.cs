namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.Json.Serialization;
    using System.Text.Json.Serialization.Metadata;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// Tasks and values of a pack as JSON of the pack format and back. The names are the same, except that the form of an
    /// answer is text here.
    /// </summary>
    internal static class PackJson
    {
        private const string _Form = "outputSchema";
        private const string _FormText = "outputSchemaJson";
        private static readonly JsonDocumentOptions _Loose = new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };
        private static readonly JsonSerializerOptions _Options = Options();

        /// <summary>
        /// Read a task or the values of a pack.
        /// </summary>
        /// <typeparam name="T">Kind of record.</typeparam>
        /// <param name="json">Stored value.</param>
        /// <param name="error">Why it cannot be read, or null.</param>
        /// <returns>Record. With an error an empty one.</returns>
        internal static T Read<T>(JsonElement json, out string? error) where T : class, new()
        {
            error = null;
            try
            {
                if (json.ValueKind != JsonValueKind.Object) throw new JsonException("It is no object.");
                JsonObject copy = TestText.Plain(json);
                if (copy["grader"] is JsonObject grader)
                {
                    // The name of the text in a request is no field of the format.
                    grader.Remove(_FormText);
                    if (grader[_Form] is JsonNode form)
                    {
                        grader.Remove(_Form);
                        grader[_FormText] = TestText.Print(form);
                    }
                }
                return copy.Deserialize<T>(_Options) ?? throw new JsonException("It is null.");
            }
            catch (JsonException e)
            {
                error = e.Path == null ? e.Message : "The value at " + e.Path + " has another type than the format allows.";
            }
            catch (Exception e) when (e is FieldException || e is ArgumentException || e is InvalidOperationException)
            {
                error = e.Message;
            }
            return new T();
        }

        /// <summary>
        /// Write a record in the pack format.
        /// </summary>
        /// <typeparam name="T">Kind of record.</typeparam>
        /// <param name="record">Record.</param>
        /// <param name="old">Value that it replaces, or null.</param>
        /// <param name="removeUnknown">Whether fields that the record does not know are dropped. Otherwise they stay where they are.</param>
        /// <returns>JSON. Equal to the old value when nothing changed.</returns>
        /// <exception cref="JsonException">The form of the answer is no JSON.</exception>
        internal static JsonObject Write<T>(T record, JsonElement? old, bool removeUnknown) where T : class, new()
        {
            Require.NotNull(record, nameof(record));
            JsonObject now = Plain(record);
            if (old == null || old.Value.ValueKind != JsonValueKind.Object || removeUnknown) return now;
            JsonObject before = TestText.Plain(old.Value);
            T known = Read<T>(old.Value, out string? error);
            return error != null ? now : Merge(before, Plain(known), now);
        }

        private static JsonObject Plain<T>(T record) where T : class
        {
            JsonObject ret = (JsonObject)JsonSerializer.SerializeToNode(record, _Options)!;
            if (ret["grader"] is JsonObject grader && grader[_FormText] is JsonValue text)
            {
                grader.Remove(_FormText);
                grader[_Form] = JsonNode.Parse(text.GetValue<string>(), null, _Loose) ?? throw new JsonException("The form of the answer is null.");
            }
            return ret;
        }

        // What the old value has and the record cannot hold was never shown to anybody, so it stays.
        private static JsonObject Merge(JsonObject old, JsonObject known, JsonObject now)
        {
            JsonObject ret = new JsonObject();
            foreach (KeyValuePair<string, JsonNode?> field in old)
            {
                if (now[field.Key] is JsonNode value) ret[field.Key] = Merge(field.Value, known[field.Key], value);
                else if (!known.ContainsKey(field.Key)) ret[field.Key] = field.Value?.DeepClone();
            }
            foreach (KeyValuePair<string, JsonNode?> field in now) if (!ret.ContainsKey(field.Key)) ret[field.Key] = field.Value?.DeepClone();
            return ret;
        }

        private static JsonNode Merge(JsonNode? old, JsonNode? known, JsonNode now)
        {
            if (old is JsonObject o && known is JsonObject k && now is JsonObject n) return Merge(o, k, n);
            if (!(old is JsonArray oldList) || !(known is JsonArray knownList) || !(now is JsonArray nowList) || oldList.Count != knownList.Count) return now.DeepClone();
            JsonArray ret = new JsonArray();
            for (int i = 0; i < nowList.Count; i++)
            {
                int match = Match(knownList, nowList, i);
                ret.Add(nowList[i] == null ? null : match < 0 ? nowList[i]!.DeepClone() : Merge(oldList[match], knownList[match], nowList[i]!));
            }
            return ret;
        }

        // The old entry that an entry comes from: the one with the same id or name, or the one in the same place of a list of the same length.
        private static int Match(JsonArray known, JsonArray now, int index)
        {
            if (!(now[index] is JsonObject entry)) return -1;
            foreach (string name in new string[] { "id", "name" })
            {
                if (!(entry[name] is JsonValue id)) continue;
                for (int i = 0; i < known.Count; i++) if (known[i] is JsonObject other && JsonNode.DeepEquals(other[name], id)) return i;
                return -1;
            }
            return known.Count == now.Count ? index : -1;
        }

        private static JsonSerializerOptions Options()
        {
            JsonSerializerOptions ret = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
                ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true
            };
            ret.MakeReadOnly();
            return ret;
        }
    }
}
