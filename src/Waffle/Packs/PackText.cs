namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Text;

    /// <summary>
    /// Finds and replaces text in bytes, so an encoding mark, line endings and invalid sequences elsewhere in the file stay
    /// exactly as they are. Thread safe (stateless).
    /// </summary>
    internal static class PackText
    {
        internal static bool HasMark(byte[] bytes)
        {
            ArgumentNullException.ThrowIfNull(bytes);
            return bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        }

        /// <summary>
        /// The bytes of the text as they appear in the content: as given, or with CRLF line endings when the file has those.
        /// Null when the text is not there.
        /// </summary>
        internal static byte[]? Find(byte[] content, string text)
        {
            ArgumentNullException.ThrowIfNull(content);
            ArgumentNullException.ThrowIfNull(text);
            if (text.Length < 1) return null;
            foreach (string candidate in new string[] { text, Crlf(text), text.Replace("\r\n", "\n") })
            {
                byte[] bytes = Encoding.UTF8.GetBytes(candidate);
                if (content.AsSpan().IndexOf(bytes) >= 0) return bytes;
            }
            return null;
        }

        /// <summary>
        /// Replace the first occurrence, giving the replacement the line endings of the text it replaces. Null when the text
        /// is not there.
        /// </summary>
        internal static byte[]? ReplaceFirst(byte[] content, string find, string replace)
        {
            ArgumentNullException.ThrowIfNull(replace);
            byte[]? found = Find(content, find);
            if (found == null) return null;
            int at = content.AsSpan().IndexOf(found);
            string to = replace;
            if (content.AsSpan().IndexOf("\r\n"u8) >= 0) to = Crlf(replace);
            byte[] put = Encoding.UTF8.GetBytes(to);
            byte[] ret = new byte[content.Length - found.Length + put.Length];
            content.AsSpan(0, at).CopyTo(ret);
            put.CopyTo(ret.AsSpan(at));
            content.AsSpan(at + found.Length).CopyTo(ret.AsSpan(at + put.Length));
            return ret;
        }

        internal static byte[] ToLf(byte[] bytes)
        {
            ArgumentNullException.ThrowIfNull(bytes);
            byte[] ret = new byte[bytes.Length];
            int n = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                if (bytes[i] == (byte)'\r' && i + 1 < bytes.Length && bytes[i + 1] == (byte)'\n') continue;
                ret[n++] = bytes[i];
            }
            return ret.AsSpan(0, n).ToArray();
        }

        /// <summary>
        /// Put a CR before every LF of text that has only LF line endings.
        /// </summary>
        internal static byte[] ToCrlf(byte[] lf)
        {
            ArgumentNullException.ThrowIfNull(lf);
            List<byte> ret = new List<byte>(lf.Length + lf.Length / 16);
            foreach (byte b in lf)
            {
                if (b == (byte)'\n') ret.Add((byte)'\r');
                ret.Add(b);
            }
            return ret.ToArray();
        }

        internal static byte[] WithMark(byte[] bytes)
        {
            ArgumentNullException.ThrowIfNull(bytes);
            byte[] ret = new byte[bytes.Length + 3];
            ret[0] = 0xEF;
            ret[1] = 0xBB;
            ret[2] = 0xBF;
            bytes.CopyTo(ret, 3);
            return ret;
        }

        internal static string Decode(byte[] bytes)
        {
            ArgumentNullException.ThrowIfNull(bytes);
            return HasMark(bytes) ? Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3) : Encoding.UTF8.GetString(bytes);
        }

        private static string Crlf(string text)
        {
            return text.Replace("\r\n", "\n").Replace("\n", "\r\n");
        }
    }
}
