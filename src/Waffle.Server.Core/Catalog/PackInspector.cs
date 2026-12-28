namespace Waffle.Server.Core.Catalog
{
    using System;
    using System.Globalization;
    using System.Linq;
    using Waffle.Packs;
    using Waffle.Runner.Policy;

    /// <summary>
    /// Checks the structure of a pack without running anything in it. A runner proves that its tasks work.
    /// </summary>
    public static class PackInspector
    {
        /// <summary>
        /// Name of the pack document.
        /// </summary>
        public const string DocumentName = TaskPack.ManifestFileName;

        /// <summary>
        /// Check a pack with the reader that <c>waffle</c> and runners use.
        /// </summary>
        /// <param name="files">Files.</param>
        /// <returns>What was found.</returns>
        public static SuiteInspection Inspect(FileSet files)
        {
            return Inspect(TaskPackLoader.FromFiles(Require.NotNull(files, nameof(files)).Files));
        }

        /// <summary>
        /// Describe a pack that was read.
        /// </summary>
        /// <param name="pack">Pack.</param>
        /// <returns>What was found.</returns>
        internal static SuiteInspection Inspect(TaskPack pack)
        {
            Require.NotNull(pack, nameof(pack));
            TaskPackManifest manifest = pack.Manifest;
            SuiteInspection ret = new SuiteInspection { ItemCount = manifest.Tasks.Count, Name = Text(manifest.Name) ?? Text(manifest.Id), Language = Text(manifest.Domain), Hash = RunnerPackFiles.Sha256(pack) };
            // Without an id nothing of the document was read, and the version is only a default.
            if (ret.Name != null) ret.Version = manifest.Version.ToString(CultureInfo.InvariantCulture);
            ret.Errors.AddRange(pack.Problems.Select(p => p.ToString()));
            return ret;
        }

        private static string? Text(string? value)
        {
            return String.IsNullOrWhiteSpace(value) ? null : value.Length > 256 ? value.Substring(0, 256) : value;
        }
    }
}
