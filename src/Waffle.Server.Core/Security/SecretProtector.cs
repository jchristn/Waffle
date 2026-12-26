namespace Waffle.Server.Core.Security
{
    using System;
    using System.Collections.Generic;
    using System.Security.Cryptography;
    using System.Text;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Encrypts stored secrets with AES-256-GCM: <c>v1:keyId:nonce:cipher:tag</c>. The tenant and record id are
    /// authenticated, so a value copied to another record cannot be read there. Thread safe.
    /// </summary>
    public sealed class SecretProtector
    {
        /// <summary>
        /// Key used when none is set. It is public, so the server refuses to listen beyond this computer with it.
        /// </summary>
        public const string DevelopmentKey = "waffle-development-key-do-not-use-in-production";

        private const int _NonceBytes = 12;
        private const int _TagBytes = 16;
        private readonly string _DevelopmentId;
        private readonly Dictionary<string, byte[]> _Keys = new Dictionary<string, byte[]>();

        /// <summary>
        /// Id of the key that encrypts new values.
        /// </summary>
        public string KeyId { get; }

        /// <summary>
        /// Whether the public development key is in use.
        /// </summary>
        public bool UsesDevelopmentKey { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="masterKey">Master key of 32 characters or more. Null or empty uses <see cref="DevelopmentKey"/>.</param>
        /// <param name="previousKey">Former master key, or null.</param>
        public SecretProtector(string? masterKey, string? previousKey = null)
        {
            string key = String.IsNullOrEmpty(masterKey) ? DevelopmentKey : masterKey;
            if (key.Length < 32) throw new ArgumentException("The master key must have at least 32 characters.", nameof(masterKey));
            UsesDevelopmentKey = key == DevelopmentKey;
            KeyId = AddKey(key);
            // Secrets stored before a key was set stay readable.
            _DevelopmentId = AddKey(DevelopmentKey);
            if (!String.IsNullOrEmpty(previousKey)) AddKey(previousKey);
        }

        /// <summary>
        /// Encrypt a value.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <param name="tenantId">Tenant of the record.</param>
        /// <param name="recordId">Record.</param>
        /// <returns>Envelope.</returns>
        public string Protect(string value, string tenantId, string recordId)
        {
            Require.NotNull(tenantId, nameof(tenantId));
            Require.NotNull(recordId, nameof(recordId));
            Require.NotNull(value, nameof(value));
            byte[] plain = Encoding.UTF8.GetBytes(value);
            byte[] nonce = RandomNumberGenerator.GetBytes(_NonceBytes);
            byte[] cipher = new byte[plain.Length];
            byte[] tag = new byte[_TagBytes];
            using AesGcm aes = new AesGcm(_Keys[KeyId], _TagBytes);
            aes.Encrypt(nonce, plain, cipher, tag, Context(tenantId, recordId));
            CryptographicOperations.ZeroMemory(plain);
            return "v1:" + KeyId + ":" + Convert.ToBase64String(nonce) + ":" + Convert.ToBase64String(cipher) + ":" + Convert.ToBase64String(tag);
        }

        /// <summary>
        /// Decrypt a value.
        /// </summary>
        /// <param name="envelope">Envelope from <see cref="Protect"/>.</param>
        /// <param name="tenantId">Tenant of the record.</param>
        /// <param name="recordId">Record.</param>
        /// <returns>Value.</returns>
        /// <exception cref="CryptographicException">The key is not known, or the value was changed or moved.</exception>
        public string Unprotect(string envelope, string tenantId, string recordId)
        {
            Require.NotNull(tenantId, nameof(tenantId));
            Require.NotNull(recordId, nameof(recordId));
            Require.NotNull(envelope, nameof(envelope));
            string[] parts = envelope.Split(':');
            if (parts.Length != 5 || parts[0] != "v1") throw new CryptographicException("The stored secret has an unknown format.");
            if (!_Keys.TryGetValue(parts[1], out byte[]? key)) throw new CryptographicException("The stored secret was encrypted with a master key this server does not have.");
            try
            {
                byte[] cipher = Convert.FromBase64String(parts[3]);
                byte[] plain = new byte[cipher.Length];
                using AesGcm aes = new AesGcm(key, _TagBytes);
                aes.Decrypt(Convert.FromBase64String(parts[2]), cipher, Convert.FromBase64String(parts[4]), plain, Context(tenantId, recordId));
                return Encoding.UTF8.GetString(plain);
            }
            catch (Exception e) when (e is FormatException || e is ArgumentException)
            {
                throw new CryptographicException("The stored secret has an unknown format.", e);
            }
        }

        private static byte[] Context(string tenantId, string recordId)
        {
            return Encoding.UTF8.GetBytes(Require.NotBlank(tenantId, nameof(tenantId)) + "|" + Require.NotBlank(recordId, nameof(recordId)));
        }

        /// <summary>
        /// Tell which key encrypted a secret.
        /// </summary>
        /// <param name="keyId">Key id stored with the secret. Null counts as a key the server does not have.</param>
        /// <returns>State.</returns>
        public SecretKeyStateEnum StateOf(string? keyId)
        {
            if (keyId == null || !_Keys.ContainsKey(keyId)) return SecretKeyStateEnum.Missing;
            if (keyId == KeyId) return SecretKeyStateEnum.Current;
            return keyId == _DevelopmentId ? SecretKeyStateEnum.Development : SecretKeyStateEnum.Previous;
        }

        private string AddKey(string text)
        {
            byte[] master = Encoding.UTF8.GetBytes(text);
            byte[] key = HKDF.DeriveKey(HashAlgorithmName.SHA256, master, 32, null, Encoding.UTF8.GetBytes("waffle secrets v1"));
            string id = Convert.ToHexStringLower(HKDF.DeriveKey(HashAlgorithmName.SHA256, master, 4, null, Encoding.UTF8.GetBytes("waffle key id v1")));
            _Keys[id] = key;
            return id;
        }
    }
}
