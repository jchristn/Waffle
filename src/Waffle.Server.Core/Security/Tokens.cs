namespace Waffle.Server.Core.Security
{
    using System;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>
    /// Random tokens and their hashes. The database holds only hashes.
    /// </summary>
    public static class Tokens
    {
        /// <summary>
        /// Prefix of a session token.
        /// </summary>
        public const string SessionPrefix = "wfs_";

        /// <summary>
        /// Prefix of an access key.
        /// </summary>
        public const string AccessPrefix = "access_";

        /// <summary>
        /// Prefix of a secret key.
        /// </summary>
        public const string SecretPrefix = "secret_";

        /// <summary>
        /// Prefix of a runner enrollment token.
        /// </summary>
        public const string EnrollmentPrefix = "wfe_";

        /// <summary>
        /// A random token.
        /// </summary>
        /// <param name="prefix">Prefix.</param>
        /// <param name="bytes">Random bytes, 16 to 64.</param>
        /// <returns>Token of letters and digits.</returns>
        public static string New(string prefix, int bytes = 32)
        {
            Require.NotNull(prefix, nameof(prefix));
            return prefix + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(Require.Range(bytes, 16, 64, nameof(bytes))));
        }

        /// <summary>
        /// SHA-256 of a token or other text.
        /// </summary>
        /// <param name="value">Text.</param>
        /// <returns>64 lower case hexadecimal digits.</returns>
        public static string Hash(string value)
        {
            Require.NotNull(value, nameof(value));
            return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
        }

        /// <summary>
        /// Compare hashes in constant time.
        /// </summary>
        /// <param name="a">Hash.</param>
        /// <param name="b">Hash.</param>
        /// <returns>True when equal.</returns>
        public static bool Same(string a, string b)
        {
            Require.NotNull(a, nameof(a));
            Require.NotNull(b, nameof(b));
            return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
        }
    }
}
