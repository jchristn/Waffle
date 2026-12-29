namespace Waffle.Server.Core.Runs
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using Waffle.Runner.Protocol;
    using Waffle.Suites;

    /// <summary>
    /// What a runner must be able to take to get the suite files of a run.
    /// </summary>
    public sealed class SuiteNeeds
    {
        private const int _MaxInlineFiles = 64;
        private const int _MaxInlineChars = 1024 * 1024;

        /// <summary>
        /// Nothing special.
        /// </summary>
        public static SuiteNeeds None { get; } = new SuiteNeeds(false, false, false);

        /// <summary>
        /// The files use cases that are written out, or change tests that ship with Waffle.
        /// </summary>
        public bool Changes { get; }

        /// <summary>
        /// The files do not fit into an offer.
        /// </summary>
        public bool Parts { get; }

        /// <summary>
        /// No runner takes so much.
        /// </summary>
        public bool TooLarge { get; }

        private SuiteNeeds(bool changes, bool parts, bool tooLarge)
        {
            Changes = changes;
            Parts = parts;
            TooLarge = tooLarge;
        }

        /// <summary>
        /// Look at the files of a run.
        /// </summary>
        /// <param name="files">Contents.</param>
        /// <returns>Needs.</returns>
        public static SuiteNeeds Of(IEnumerable<string> files)
        {
            List<string> all = Require.NotNull(files, nameof(files)).ToList();
            if (all.Count < 1) return None;
            bool large = all.Count > _MaxInlineFiles || all.Any(f => f.Length > _MaxInlineChars) || all.Sum(f => (long)f.Length) > RunnerProtocol.MaxMessageBytes;
            // Only what surely fails is held back from a runner that takes no parts.
            if (!large && all.Sum(f => (long)f.Length) > RunnerProtocol.MaxMessageBytes / 6) large = all.Sum(f => (long)JsonEncodedText.Encode(f).EncodedUtf8Bytes.Length) > RunnerProtocol.MaxMessageBytes;
            return new SuiteNeeds(all.Any(SuiteFeatures.NeedsSuiteChanges), large, all.Count > RunnerProtocol.MaxSuiteFilesPerRun || all.Sum(f => (long)Encoding.UTF8.GetByteCount(f)) > RunnerProtocol.MaxSuiteBytesPerRun);
        }
    }
}
