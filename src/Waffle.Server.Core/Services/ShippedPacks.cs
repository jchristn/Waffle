namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Packs;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// The packs that ship with Waffle, read once from the folder beside the program. They are shown and copied, never changed
    /// and never run by the server. Thread safe.
    /// </summary>
    public sealed class ShippedPacks : IDisposable
    {
        /// <summary>
        /// Start of the record id of every shipped pack.
        /// </summary>
        public const string IdPrefix = "pck_builtin_";

        private readonly string _Folder;
        private readonly SemaphoreSlim _Loading = new SemaphoreSlim(1, 1);
        private List<PackContent>? _Packs = null;

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="folder">Folder with a folder for each pack. Null takes <c>packs</c> beside the program. It may be missing: then there are no shipped packs.</param>
        public ShippedPacks(string? folder = null)
        {
            _Folder = String.IsNullOrWhiteSpace(folder) ? Path.Combine(AppContext.BaseDirectory, "packs") : folder;
        }

        /// <summary>
        /// Records of the packs, by name.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records.</returns>
        public async Task<List<Pack>> ListAsync(CancellationToken token = default)
        {
            return (await LoadAsync(token).ConfigureAwait(false)).ConvertAll(p => p.Pack);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Loading.Dispose();
        }

        /// <summary>
        /// Find a pack with its files.
        /// </summary>
        /// <param name="id">Record id.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Pack, or null.</returns>
        internal async Task<PackContent?> FindAsync(string id, CancellationToken token)
        {
            Require.NotNull(id, nameof(id));
            if (!id.StartsWith(IdPrefix, StringComparison.Ordinal)) return null;
            return (await LoadAsync(token).ConfigureAwait(false)).FirstOrDefault(p => p.Pack.Id == id);
        }

        /// <summary>
        /// Records of the files of a pack.
        /// </summary>
        /// <param name="content">Shipped pack.</param>
        /// <returns>Files, by path.</returns>
        internal static List<PackFile> FilesOf(PackContent content)
        {
            Require.NotNull(content, nameof(content));
            return content.Files.Files.Select(f => new PackFile { Id = content.Ids[f.Key], PackId = content.Pack.Id, Path = f.Key, Hash = FileSet.HashOf(f.Value), SizeBytes = f.Value.LongLength, CreatedUtc = content.Pack.CreatedUtc }).ToList();
        }

        private async Task<List<PackContent>> LoadAsync(CancellationToken token)
        {
            if (_Packs != null) return _Packs;
            await _Loading.WaitAsync(token).ConfigureAwait(false);
            try
            {
                return _Packs ??= (await TaskPackLoader.LoadAllAsync(_Folder, token).ConfigureAwait(false)).ConvertAll(Describe);
            }
            finally
            {
                _Loading.Release();
            }
        }

        private static PackContent Describe(TaskPack pack)
        {
            string folder = Path.GetFileName(pack.Directory!);
            FileSet files = FileSet.Stored(pack.Files.Select(f => new KeyValuePair<string, byte[]>(f, pack.ReadFile(f))), Int64.MaxValue);
            DateTime time = Directory.GetLastWriteTimeUtc(pack.Directory!);
            Pack record = new Pack { Id = IdPrefix + folder, BuiltIn = true, Description = pack.Manifest.Description, CreatedUtc = time, UpdatedUtc = time };
            SuiteInspection found = PackInspector.Inspect(files);
            record.Name = found.Name ?? folder;
            CatalogService.Describe(record, files, found);
            // The same id each time, so that a link to a file stays right after a restart.
            Dictionary<string, string> ids = files.Files.Keys.ToDictionary(p => p, p => Ids.PackFile + FileSet.HashOf(Encoding.UTF8.GetBytes(record.Id + "\n" + p)).Substring(0, 26), StringComparer.Ordinal);
            return new PackContent(record, files, ids);
        }
    }
}
