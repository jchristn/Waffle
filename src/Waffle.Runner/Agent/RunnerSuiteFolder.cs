namespace Waffle.Runner.Agent
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Text;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;
    using Waffle.Suites;

    /// <summary>
    /// The suite files of an accepted run that came in parts, in the folder of the run. The runner needs them again after a restart.
    /// </summary>
    internal static class RunnerSuiteFolder
    {
        internal static void Save(string runFolder, IReadOnlyList<byte[]> files)
        {
            RunnerGuard.Text(runFolder, 4096, nameof(runFolder));
            RunnerGuard.NoNulls(files, nameof(files));
            if (files.Count < 1) return;
            RunnerFiles.EnsureFolder(FolderOf(runFolder));
            for (int i = 0; i < files.Count; i++)
                using (FileStream stream = RunnerFiles.Create(PathOf(runFolder, i), FileMode.Create)) stream.Write(files[i]);
        }

        /// <summary>
        /// Read the files and check them again.
        /// </summary>
        /// <exception cref="RunnerProtocolException">A file is missing or changed.</exception>
        internal static List<SuiteDocument> Load(string runFolder, IReadOnlyList<RunnerSuiteRef> refs)
        {
            RunnerGuard.Text(runFolder, 4096, nameof(runFolder));
            RunnerGuard.NoNulls(refs, nameof(refs));
            List<SuiteDocument> ret = new List<SuiteDocument>();
            for (int i = 0; i < refs.Count; i++)
            {
                string path = PathOf(runFolder, i);
                byte[]? text = File.Exists(path) && new FileInfo(path).Length == refs[i].Bytes ? File.ReadAllBytes(path) : null;
                if (text == null || !RunnerSuiteParts.Matches(refs[i], text)) throw new RunnerProtocolException(RunnerErrorCodes.SuiteFilesIncomplete, "The suite file '" + refs[i].Name + "' of the run is missing or damaged on the runner.");
                ret.Add(new SuiteDocument { Path = refs[i].Name, Content = Encoding.UTF8.GetString(text) });
            }
            return ret;
        }

        private static string FolderOf(string runFolder)
        {
            return Path.Combine(runFolder, "suites");
        }

        // The names that the server gave are never paths here.
        private static string PathOf(string runFolder, int index)
        {
            return Path.Combine(FolderOf(runFolder), index.ToString(CultureInfo.InvariantCulture) + ".json");
        }
    }
}
