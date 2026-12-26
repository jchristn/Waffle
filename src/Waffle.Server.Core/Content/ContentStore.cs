namespace Waffle.Server.Core.Content
{
    using System;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Compressed files on disk, named by the SHA-256 of their content: <c>tenant/ab/hash.gz</c>. The same content is stored
    /// once for each tenant, so a tenant never learns that another has it. Thread safe.
    /// </summary>
    public sealed class ContentStore
    {
        private readonly string _Root;
        private readonly SemaphoreSlim[] _Locks = Enumerable.Range(0, 64).Select(i => new SemaphoreSlim(1, 1)).ToArray();

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="root">Folder. It is created when it does not exist.</param>
        public ContentStore(string root)
        {
            _Root = Path.GetFullPath(Require.NotBlank(root, nameof(root)));
            PrivateFiles.CreateFolder(_Root);
        }

        /// <summary>
        /// Store text as UTF-8.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="text">Text.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What was stored.</returns>
        public Task<ContentItem> WriteAsync(string tenantId, string text, CancellationToken token = default)
        {
            Require.NotNull(tenantId, nameof(tenantId));
            Require.NotNull(text, nameof(text));
            return WriteAsync(tenantId, Encoding.UTF8.GetBytes(text), token);
        }

        /// <summary>
        /// Store bytes. Content that is already there is only marked as recently used.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="content">Bytes.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What was stored.</returns>
        public async Task<ContentItem> WriteAsync(string tenantId, byte[] content, CancellationToken token = default)
        {
            Require.NotNull(tenantId, nameof(tenantId));
            Require.NotNull(content, nameof(content));
            string hash = Convert.ToHexStringLower(SHA256.HashData(content));
            string path = FileOf(tenantId, hash);
            SemaphoreSlim gate = Gate(hash);
            await gate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (File.Exists(path))
                {
                    File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
                }
                else
                {
                    PrivateFiles.CreateFolder(Path.GetDirectoryName(path)!);
                    string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        using (FileStream file = PrivateFiles.CreateFile(temporary))
                        using (GZipStream zip = new GZipStream(file, CompressionLevel.Fastest))
                        {
                            await zip.WriteAsync(content, token).ConfigureAwait(false);
                        }
                        File.Move(temporary, path, true);
                    }
                    finally
                    {
                        File.Delete(temporary);
                    }
                }
                return new ContentItem(hash, content.LongLength, new FileInfo(path).Length);
            }
            finally
            {
                gate.Release();
            }
        }

        /// <summary>
        /// Open content for reading.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="hash">SHA-256.</param>
        /// <returns>Stream of the original bytes, or null when the content is gone. The caller disposes it.</returns>
        public Stream? Open(string tenantId, string hash)
        {
            Require.NotNull(tenantId, nameof(tenantId));
            Require.NotNull(hash, nameof(hash));
            try
            {
                return new GZipStream(new FileStream(FileOf(tenantId, hash), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete), CompressionMode.Decompress);
            }
            catch (Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException)
            {
                return null;
            }
        }

        /// <summary>
        /// Read content as text.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="hash">SHA-256.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Text, or null when the content is gone.</returns>
        public async Task<string?> ReadTextAsync(string tenantId, string hash, CancellationToken token = default)
        {
            Require.NotNull(tenantId, nameof(tenantId));
            Require.NotNull(hash, nameof(hash));
            Stream? stream = Open(tenantId, hash);
            if (stream == null) return null;
            using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
            return await reader.ReadToEndAsync(token).ConfigureAwait(false);
        }

        /// <summary>
        /// Delete content, unless it was stored again after a time.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="hash">SHA-256.</param>
        /// <param name="unusedSinceUtc">Time.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when it was used since and is still there.</returns>
        public async Task<bool> DeleteAsync(string tenantId, string hash, DateTime unusedSinceUtc, CancellationToken token = default)
        {
            Require.NotNull(tenantId, nameof(tenantId));
            Require.NotNull(hash, nameof(hash));
            string path = FileOf(tenantId, hash);
            SemaphoreSlim gate = Gate(hash);
            await gate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (!File.Exists(path)) return true;
                if (File.GetLastWriteTimeUtc(path) > unusedSinceUtc) return false;
                File.Delete(path);
                return true;
            }
            finally
            {
                gate.Release();
            }
        }

        /// <summary>
        /// Delete everything of a tenant. A job that is still writing can add a file while the folder is deleted, so this
        /// tries for up to two seconds.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="IOException">The folder could not be deleted.</exception>
        public async Task DeleteTenantAsync(string tenantId, CancellationToken token = default)
        {
            Require.NotNull(tenantId, nameof(tenantId));
            string folder = Path.Combine(_Root, Name(tenantId));
            for (int attempt = 1; Directory.Exists(folder); attempt++)
            {
                try
                {
                    Directory.Delete(folder, true);
                    return;
                }
                catch (IOException) when (attempt < 20)
                {
                    await Task.Delay(100, token).ConfigureAwait(false);
                }
            }
        }

        private static string Name(string value)
        {
            // Ids and hashes hold only these characters. Anything else could leave the folder.
            if (String.IsNullOrEmpty(value) || !value.All(c => Char.IsAsciiLetterOrDigit(c) || c == '_' || c == '-')) throw new ArgumentException("The value cannot be part of a file name.", nameof(value));
            return value;
        }

        private string FileOf(string tenantId, string hash)
        {
            if (Name(hash).Length != 64) throw new ArgumentException("The hash must have 64 characters.", nameof(hash));
            return Path.Combine(_Root, Name(tenantId), hash.Substring(0, 2), hash + ".gz");
        }

        private SemaphoreSlim Gate(string hash)
        {
            return _Locks[Convert.ToInt32(hash.Substring(0, 2), 16) % _Locks.Length];
        }
    }
}
