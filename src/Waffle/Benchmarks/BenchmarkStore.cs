namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Hosting;

    /// <summary>
    /// Folder with the downloaded files of benchmarks. Every file is checked by its SHA-256 when it is downloaded and each time it is read. Thread
    /// safe.
    /// </summary>
    public sealed class BenchmarkStore
    {
        private const long _MaxFileBytes = 512L * 1024 * 1024;
        private readonly string _Folder;
        private readonly IHttpTransport _Transport;

        /// <summary>
        /// Instantiate the store. Nothing is created before the first download.
        /// </summary>
        /// <param name="folder">Folder. Not empty.</param>
        /// <param name="transport">How files are fetched, or null for the shared one.</param>
        /// <exception cref="ArgumentException">The folder is empty.</exception>
        public BenchmarkStore(string folder, IHttpTransport? transport = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(folder);
            _Folder = Path.GetFullPath(folder);
            _Transport = transport ?? SharedHttpTransport.Instance;
        }

        /// <summary>
        /// Where a file is kept.
        /// </summary>
        /// <param name="benchmark">Benchmark. Not null.</param>
        /// <param name="file">One of its files. Not null.</param>
        /// <returns>Full path. It depends on the content, so that revisions do not mix.</returns>
        public string PathOf(BenchmarkDefinition benchmark, BenchmarkFile file)
        {
            ArgumentNullException.ThrowIfNull(benchmark);
            ArgumentNullException.ThrowIfNull(file);
            return Path.Combine(_Folder, Path.GetFileName(benchmark.Id), file.Sha256.Length < 12 ? "local" : file.Sha256.Substring(0, 12), Path.GetFileName(file.Name));
        }

        /// <summary>
        /// Files of a benchmark that can be downloaded and are not here yet, or are damaged.
        /// </summary>
        /// <param name="benchmark">Benchmark. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Files.</returns>
        public async Task<List<BenchmarkFile>> MissingAsync(BenchmarkDefinition benchmark, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(benchmark);
            List<BenchmarkFile> ret = new List<BenchmarkFile>();
            foreach (BenchmarkFile file in benchmark.Files.Where(f => f.Url != null))
            {
                string path = PathOf(benchmark, file);
                if (!File.Exists(path) || !Matches(await File.ReadAllBytesAsync(path, token).ConfigureAwait(false), file)) ret.Add(file);
            }
            return ret;
        }

        /// <summary>
        /// Download the missing files of a benchmark from their official source.
        /// </summary>
        /// <param name="benchmark">Benchmark. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The files that were downloaded.</returns>
        /// <exception cref="WaffleException">A file could not be fetched, or its content is not the pinned one.</exception>
        public async Task<List<BenchmarkFile>> DownloadAsync(BenchmarkDefinition benchmark, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(benchmark);
            if (benchmark.Files.All(f => f.Url == null)) throw new WaffleException(benchmark.Id + " cannot be downloaded by Waffle: accept its terms at " + benchmark.Homepage + " and give the file to the run.");
            List<BenchmarkFile> missing = await MissingAsync(benchmark, token).ConfigureAwait(false);
            foreach (BenchmarkFile file in missing) await FetchAsync(benchmark, file, token).ConfigureAwait(false);
            return missing;
        }

        /// <summary>
        /// Read a file and check it.
        /// </summary>
        /// <param name="benchmark">Benchmark. Not null.</param>
        /// <param name="file">One of its files. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Content.</returns>
        /// <exception cref="WaffleException">The file is not here, or was changed.</exception>
        public async Task<byte[]> ReadAsync(BenchmarkDefinition benchmark, BenchmarkFile file, CancellationToken token)
        {
            string path = PathOf(benchmark, file);
            if (!File.Exists(path)) throw new WaffleException("The file " + file.Name + " of " + benchmark.Id + " is not in " + _Folder + ". Download it with 'waffle benchmark download " + benchmark.Id + "'.");
            byte[] ret = await File.ReadAllBytesAsync(path, token).ConfigureAwait(false);
            if (!Matches(ret, file)) throw new WaffleException("The file " + path + " is damaged. Download it again with 'waffle benchmark download " + benchmark.Id + "'.");
            return ret;
        }

        private async Task FetchAsync(BenchmarkDefinition benchmark, BenchmarkFile file, CancellationToken token)
        {
            Uri url = new Uri(file.Url!);
            string path = PathOf(benchmark, file);
            string part = path + "." + Guid.NewGuid().ToString("N") + ".part";
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            try
            {
                byte[] content;
                using (HttpClient http = new HttpClient(_Transport.GetHandler(url), false) { Timeout = TimeSpan.FromMinutes(10), MaxResponseContentBufferSize = _MaxFileBytes })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("waffle");
                    content = await http.GetByteArrayAsync(url, token).ConfigureAwait(false);
                }
                if (!Matches(content, file)) throw new WaffleException("The file " + file.Name + " from " + url + " is not the expected one: its SHA-256 is " + Hash(content) + " instead of " + file.Sha256 + ". It was not kept.");
                await File.WriteAllBytesAsync(part, content, token).ConfigureAwait(false);
                File.Move(part, path, true);
            }
            catch (HttpRequestException ex)
            {
                throw new WaffleException("The file " + file.Name + " could not be downloaded from " + url + ": " + ex.Message, ex);
            }
            catch (OperationCanceledException ex) when (!token.IsCancellationRequested)
            {
                throw new WaffleException("The download of " + file.Name + " from " + url + " took too long.", ex);
            }
            finally
            {
                File.Delete(part);
            }
        }

        internal static string Hash(byte[] content)
        {
            ArgumentNullException.ThrowIfNull(content);
            return Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
        }

        private static bool Matches(byte[] content, BenchmarkFile file)
        {
            return String.Equals(Hash(content), file.Sha256, StringComparison.OrdinalIgnoreCase);
        }
    }
}
