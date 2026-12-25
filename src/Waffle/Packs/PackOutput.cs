namespace Waffle.Packs
{
    using System;

    /// <summary>
    /// Shortens text for results without splitting a character. Thread safe (stateless).
    /// </summary>
    internal static class PackOutput
    {
        internal static string Tail(string? text, int max)
        {
            if (text == null || text.Length <= max) return text ?? "";
            int start = text.Length - max;
            if (Char.IsLowSurrogate(text[start])) start++;
            return text.Substring(start);
        }

        internal static string Head(string? text, int max)
        {
            if (text == null || text.Length <= max) return text ?? "";
            int end = Char.IsHighSurrogate(text[max - 1]) ? max - 1 : max;
            return text.Substring(0, end) + "...";
        }
    }
}
