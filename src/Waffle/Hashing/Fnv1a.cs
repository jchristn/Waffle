namespace Waffle.Hashing
{
    using System;
    using System.Text;

    /// <summary>
    /// FNV-1a hashing for string-derived values. Used instead of string.GetHashCode, which differs between processes.
    /// Thread safe (stateless).
    /// </summary>
    public static class Fnv1a
    {
        private const ulong _Offset64 = 14695981039346656037UL;
        private const ulong _Prime64 = 1099511628211UL;

        /// <summary>
        /// 64-bit FNV-1a hash of the UTF-8 bytes of a string.
        /// </summary>
        /// <param name="value">Value. Null hashes as empty.</param>
        /// <returns>Hash.</returns>
        public static ulong Hash64(string? value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(value ?? "");
            return Hash64(bytes);
        }

        /// <summary>
        /// 64-bit FNV-1a hash of bytes.
        /// </summary>
        /// <param name="bytes">Bytes. Not null.</param>
        /// <returns>Hash.</returns>
        /// <exception cref="ArgumentNullException">Bytes is null.</exception>
        public static ulong Hash64(byte[] bytes)
        {
            ArgumentNullException.ThrowIfNull(bytes);
            ulong hash = _Offset64;
            for (int i = 0; i < bytes.Length; i++)
            {
                hash ^= bytes[i];
                hash *= _Prime64;
            }
            return hash;
        }

        /// <summary>
        /// Combine a seed with any number of string parts into a 64-bit hash. Parts are separated so that ("ab","c")
        /// and ("a","bc") differ.
        /// </summary>
        /// <param name="seed">Seed. Any value is valid.</param>
        /// <param name="parts">Parts.</param>
        /// <returns>Hash.</returns>
        public static ulong Combine(long seed, params string?[] parts)
        {
            ArgumentNullException.ThrowIfNull(parts);
            StringBuilder sb = new StringBuilder();
            sb.Append(seed.ToString(System.Globalization.CultureInfo.InvariantCulture));
            foreach (string? part in parts)
            {
                sb.Append('\u001f');
                sb.Append(part);
            }
            return Hash64(sb.ToString());
        }

        /// <summary>
        /// 64-bit hash as 16 lowercase hex characters.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Hex string.</returns>
        public static string Hex64(string? value)
        {
            return Hash64(value).ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
