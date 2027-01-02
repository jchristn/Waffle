namespace Waffle.Subjects.ToolLoop
{
    using System;
    using System.IO;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;

    /// <summary>
    /// Looks for text in the arguments of a call. A model may write a sign as it is or as an escape, such as \u003e for
    /// the sign "greater than", and the text is found both ways.
    /// </summary>
    internal static class ArgumentText
    {
        internal static bool Holds(string argumentsJson, string? text)
        {
            ArgumentNullException.ThrowIfNull(argumentsJson);
            if (String.IsNullOrEmpty(text) || argumentsJson.Contains(text, StringComparison.OrdinalIgnoreCase)) return true;
            // Without an escape there is only one way to read the arguments.
            return argumentsJson.Contains("\\u", StringComparison.OrdinalIgnoreCase) && Readable(argumentsJson).Contains(text, StringComparison.OrdinalIgnoreCase);
        }

        private static string Readable(string json)
        {
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json))
                using (MemoryStream ms = new MemoryStream())
                {
                    using (Utf8JsonWriter w = new Utf8JsonWriter(ms, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping })) doc.RootElement.WriteTo(w);
                    return Encoding.UTF8.GetString(ms.ToArray());
                }
            }
            catch (JsonException)
            {
                return json;
            }
            catch (InvalidOperationException)
            {
                // Half of a surrogate pair cannot be written as text.
                return json;
            }
        }
    }
}
