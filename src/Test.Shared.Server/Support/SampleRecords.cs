namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Text.Json;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Fills every property of a record with a value that differs from its default, so that a column that is missing,
    /// swapped or read with the wrong type shows up.
    /// </summary>
    public static class SampleRecords
    {
        /// <summary>
        /// Create a filled record.
        /// </summary>
        /// <typeparam name="T">Record type.</typeparam>
        /// <param name="references">Values for properties that refer to other records, by property name.</param>
        /// <param name="seed">Number that makes the values differ between records.</param>
        /// <returns>Record.</returns>
        public static T Create<T>(IReadOnlyDictionary<string, string> references, int seed) where T : class, new()
        {
            ArgumentNullException.ThrowIfNull(references);
            T ret = new T();
            int n = seed * 100;
            foreach (PropertyInfo property in typeof(T).GetProperties())
            {
                n++;
                // Fields that exist only in answers have no column.
                if (property.Name == "Id" || property.Name == "ContentWithheld" || (typeof(T) == typeof(Pack) && property.Name == nameof(Pack.BuiltIn)) || property.Name == "TrialsToRepeat" || property.Name == "Resume" || property.Name == "TokensPerSecond" || property.Name == "Progress" || property.Name == "KeyState" || property.Name == "ValueTrimmed" || !property.CanWrite) continue;
                property.SetValue(ret, references.TryGetValue(property.Name, out string? reference) ? reference : Value(property, n));
            }
            return ret;
        }

        /// <summary>
        /// Every property of a record as text, including those hidden from JSON.
        /// </summary>
        /// <param name="record">Record.</param>
        /// <returns>Property name to JSON.</returns>
        public static Dictionary<string, string> Describe(object record)
        {
            ArgumentNullException.ThrowIfNull(record);
            Dictionary<string, string> ret = new Dictionary<string, string>();
            foreach (PropertyInfo property in record.GetType().GetProperties())
            {
                object? value = property.GetValue(record);
                ret[property.Name] = value is JsonElement json ? json.GetRawText() : JsonSerializer.Serialize(value, ServerJson.Options);
            }
            return ret;
        }

        private static object? Value(PropertyInfo property, int n)
        {
            Type type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            if (type == typeof(string)) return property.Name + " \u00e9 \U0001F9C7 '\"%_ " + n;
            if (type == typeof(bool)) return true;
            if (type == typeof(int)) return property.Name == "TimeoutSeconds" || property.Name.StartsWith("Max", StringComparison.Ordinal) ? 17 : n;
            if (type == typeof(long)) return 5_000_000_000L + n;
            if (type == typeof(double)) return 1.0 / (n + 1);
            if (type == typeof(decimal)) return 12.345678m + n;
            if (type == typeof(DateTime)) return new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc).AddTicks(1234560).AddMinutes(n);
            if (type.IsEnum) return Enum.GetValues(type).GetValue(1);
            if (type == typeof(List<string>)) return new List<string> { "one " + n, "tw\"o" };
            if (type == typeof(List<RunMessage>)) return new List<RunMessage> { new RunMessage("code" + n, "te'xt \u00e9") { Parameters = new Dictionary<string, string> { { "a", "1" } } } };
            if (type == typeof(List<ChangedTest>)) return new List<ChangedTest> { new ChangedTest { Id = "te'st " + n, Enabled = true }, new ChangedTest { Id = "off" } };
            if (type == typeof(List<TaskMutant>)) return new List<TaskMutant> { new TaskMutant { Id = "m" + n, Applied = true, Killed = true, Reason = "rea'son" } };
            if (type == typeof(Dictionary<string, string>)) return new Dictionary<string, string> { { "key " + n, "va'lue" } };
            if (type == typeof(Dictionary<string, double>)) return new Dictionary<string, double> { { "metric", 0.1 + n } };
            if (type == typeof(JsonElement)) return JsonDocument.Parse("{\"a\":[1,{\"b\":null}],\"n\":" + n + "}").RootElement.Clone();
            throw new InvalidOperationException("No sample for " + property.Name + " of type " + type.Name + ".");
        }
    }
}
