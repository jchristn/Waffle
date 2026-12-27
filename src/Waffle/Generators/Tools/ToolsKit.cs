namespace Waffle.Generators.Tools
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using Waffle.Hashing;

    /// <summary>
    /// Vocabulary, dates and JSON for the tools templates. Thread safe (stateless).
    /// </summary>
    internal static class ToolsKit
    {
        internal static readonly IReadOnlyList<string> Surnames = new List<string> { "Lindqvist", "Okafor", "Moreau", "Tanaka", "Petrov", "Alvarez", "Haddad", "Nowak", "Brandt", "Iyer", "Costa", "Keller" };

        internal static readonly IReadOnlyList<string> Organizations = new List<string>
        {
            "Alder Bakery", "Brook Cycles", "Cedar Print", "Dune Optics", "Elm Interiors", "Falcon Tools", "Grove Dairy", "Heron Travel", "Ivory Music", "Jade Textiles", "Kestrel Audio", "Lotus Clinic"
        };

        private static readonly IReadOnlyList<string> _Months = new List<string> { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };

        internal static DateTime Date(SeededRandom random, int firstMonth, int lastMonth)
        {
            ArgumentNullException.ThrowIfNull(random);
            firstMonth = Math.Clamp(firstMonth, 1, 12);
            lastMonth = Math.Clamp(lastMonth, firstMonth, 12);
            return new DateTime(2027, random.Range(firstMonth, lastMonth), random.Range(1, 28), 0, 0, 0, DateTimeKind.Utc);
        }

        internal static string Iso(DateTime date)
        {
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        // 5 March 2027. Spelled out here so that no culture data is involved.
        internal static string Words(DateTime date)
        {
            return date.Day.ToString(CultureInfo.InvariantCulture) + " " + _Months[date.Month - 1] + " " + date.Year.ToString(CultureInfo.InvariantCulture);
        }

        internal static string Json(JsonObject value)
        {
            ArgumentNullException.ThrowIfNull(value);
            using (MemoryStream ms = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(ms, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping })) value.WriteTo(w);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }
    }
}
