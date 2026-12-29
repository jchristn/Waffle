namespace Waffle.Runner.Protocol
{
    using System;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A suite file whose text was sent ahead of the offer in suitePart messages.
    /// </summary>
    public class RunnerSuiteRef : IRunnerValidated
    {
        private string _Name = "";
        private string _Sha256 = "";
        private long _Bytes = 1;

        /// <summary>
        /// Name of the file, as in its parts.
        /// Limits: 1 to 256 characters.
        /// </summary>
        [JsonRequired]
        public string Name
        {
            get { return _Name; }
            set { _Name = RunnerGuard.Text(value, 256); }
        }

        /// <summary>
        /// SHA-256 of the UTF-8 text of the whole file.
        /// Limits: 64 lowercase hexadecimal digits.
        /// </summary>
        [JsonRequired]
        public string Sha256
        {
            get { return _Sha256; }
            set { _Sha256 = RunnerGuard.Sha256(value); }
        }

        /// <summary>
        /// Length of the UTF-8 text of the whole file in bytes.
        /// Limits: 1 to 67108864.
        /// Default 1.
        /// </summary>
        [JsonRequired]
        public long Bytes
        {
            get { return _Bytes; }
            set { _Bytes = RunnerGuard.Range(value, 1, RunnerProtocol.MaxSuiteBytesPerRun); }
        }

        /// <inheritdoc />
        public void Validate()
        {
            RunnerGuard.Required(Name, "name");
            RunnerGuard.Required(Sha256, "sha256");
        }

        /// <summary>
        /// Describe a file.
        /// </summary>
        /// <param name="name">Name. 1 to 256 characters.</param>
        /// <param name="content">Text of the file. Not null or empty.</param>
        /// <returns>Its name, hash and length.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">The name is out of range, or the text is empty or longer than the limit of a run.</exception>
        public static RunnerSuiteRef For(string name, string content)
        {
            RunnerGuard.Text(name, 256, nameof(name));
            ArgumentException.ThrowIfNullOrEmpty(content);
            byte[] bytes = Encoding.UTF8.GetBytes(content);
            return new RunnerSuiteRef { Name = name, Sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), Bytes = bytes.Length };
        }
    }
}
