namespace Waffle.Server.Core.Security
{
    using System;
    using System.Globalization;
    using System.Security.Cryptography;

    /// <summary>
    /// Hashes passwords with PBKDF2 and SHA-256: <c>pbkdf2-sha256$iterations$salt$hash</c>.
    /// </summary>
    public static class PasswordHasher
    {
        private const string _Scheme = "pbkdf2-sha256";
        private const int _SaltBytes = 16;
        private const int _HashBytes = 32;

        /// <summary>
        /// Hash a password with a new salt.
        /// </summary>
        /// <param name="password">Password.</param>
        /// <param name="iterations">Iterations, 100,000 to 10,000,000.</param>
        /// <returns>Hash with its parameters.</returns>
        public static string Hash(string password, int iterations)
        {
            Require.NotNull(password, nameof(password));
            Require.Range(iterations, 100000, 10000000, nameof(iterations));
            byte[] salt = RandomNumberGenerator.GetBytes(_SaltBytes);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, _HashBytes);
            return _Scheme + "$" + iterations.ToString(CultureInfo.InvariantCulture) + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(hash);
        }

        /// <summary>
        /// Compare a password with a hash, in time that does not depend on the result.
        /// </summary>
        /// <param name="password">Password.</param>
        /// <param name="stored">Hash from <see cref="Hash"/>.</param>
        /// <returns>True when it matches. False for a hash that cannot be read.</returns>
        public static bool Verify(string password, string stored)
        {
            Require.NotNull(password, nameof(password));
            Require.NotNull(stored, nameof(stored));
            string[] parts = stored.Split('$');
            if (parts.Length != 4 || parts[0] != _Scheme || !Int32.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int iterations) || iterations < 1 || iterations > 10000000) return false;
            try
            {
                byte[] expected = Convert.FromBase64String(parts[3]);
                byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, Convert.FromBase64String(parts[2]), iterations, HashAlgorithmName.SHA256, _HashBytes);
                return CryptographicOperations.FixedTimeEquals(expected, actual);
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }
}
