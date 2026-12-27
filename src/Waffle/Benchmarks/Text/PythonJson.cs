namespace Waffle.Benchmarks.Text
{
    using System;

    /// <summary>
    /// Says whether json.loads of Python reads a text. Unlike a strict reader it takes NaN and Infinity, and lone surrogates. Thread safe (stateless).
    /// </summary>
    internal static class PythonJson
    {
        // Python gives up at its recursion limit, which is no ValueError. No reply comes near it.
        private const int _MaxDepth = 900;

        internal static bool IsValid(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            int at = Space(text, 0);
            return Value(text, ref at, 0) && Space(text, at) == text.Length;
        }

        private static bool Value(string s, ref int at, int depth)
        {
            if (at >= s.Length || depth > _MaxDepth) return false;
            char c = s[at];
            if (c == '"') return Text(s, ref at);
            if (c == '{') return Members(s, ref at, '}', true, depth);
            if (c == '[') return Members(s, ref at, ']', false, depth);
            foreach (string word in new string[] { "null", "true", "false", "NaN", "Infinity", "-Infinity" })
            {
                if (String.CompareOrdinal(s, at, word, 0, word.Length) != 0) continue;
                at += word.Length;
                return true;
            }
            return Number(s, ref at);
        }

        private static bool Members(string s, ref int at, char end, bool named, int depth)
        {
            at = Space(s, at + 1);
            if (at < s.Length && s[at] == end)
            {
                at++;
                return true;
            }
            while (true)
            {
                if (named)
                {
                    if (at >= s.Length || s[at] != '"' || !Text(s, ref at)) return false;
                    at = Space(s, at);
                    if (at >= s.Length || s[at] != ':') return false;
                    at = Space(s, at + 1);
                }
                if (!Value(s, ref at, depth + 1)) return false;
                at = Space(s, at);
                if (at >= s.Length) return false;
                char c = s[at++];
                if (c == end) return true;
                if (c != ',') return false;
                at = Space(s, at);
            }
        }

        private static bool Text(string s, ref int at)
        {
            for (at++; at < s.Length; at++)
            {
                char c = s[at];
                if (c == '"')
                {
                    at++;
                    return true;
                }
                if (c < ' ') return false;
                if (c != '\\') continue;
                if (++at >= s.Length) return false;
                if (s[at] == 'u')
                {
                    if (at + 4 >= s.Length) return false;
                    for (int i = 1; i <= 4; i++) if (!Char.IsAsciiHexDigit(s[at + i])) return false;
                    at += 4;
                }
                else if (!"\"\\/bfnrt".Contains(s[at], StringComparison.Ordinal)) return false;
            }
            return false;
        }

        private static bool Number(string s, ref int at)
        {
            int i = at;
            if (i < s.Length && s[i] == '-') i++;
            if (i >= s.Length || !Char.IsAsciiDigit(s[i])) return false;
            if (s[i] == '0') i++;
            else i = Digits(s, i);
            // A part that is not complete ends the number before it, and what is left then makes the text invalid.
            if (i + 1 < s.Length && s[i] == '.' && Char.IsAsciiDigit(s[i + 1])) i = Digits(s, i + 1);
            if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
            {
                int e = i + 1;
                if (e < s.Length && (s[e] == '+' || s[e] == '-')) e++;
                if (e < s.Length && Char.IsAsciiDigit(s[e])) i = Digits(s, e);
            }
            at = i;
            return true;
        }

        private static int Digits(string s, int at)
        {
            while (at < s.Length && Char.IsAsciiDigit(s[at])) at++;
            return at;
        }

        private static int Space(string s, int at)
        {
            while (at < s.Length && (s[at] == ' ' || s[at] == '\t' || s[at] == '\n' || s[at] == '\r')) at++;
            return at;
        }
    }
}
