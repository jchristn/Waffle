namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;

    /// <summary>
    /// Names the journals of a run in its work folder. A journal that cannot be used stays where it is, and the next number
    /// is used instead. Not thread safe.
    /// </summary>
    internal sealed class RunnerJournalFiles
    {
        private const string _Trials = "journal-";
        private const string _Packs = "packs-";
        private const string _Suffix = ".jsonl";
        private readonly string _Folder;
        private int _TrialsNumber = 1;
        private int _PacksNumber = 1;

        /// <summary>
        /// Names the start of the run that the current trial records belong to. A record of another start is another record.
        /// </summary>
        internal string TrialsStart
        {
            get { return _TrialsNumber.ToString(CultureInfo.InvariantCulture); }
        }

        /// <summary>
        /// Names the start that the current task pack records belong to. It changes with the one of the trials too, because the
        /// server then abandons all earlier records.
        /// </summary>
        internal string PacksStart
        {
            get { return TrialsStart + "." + _PacksNumber.ToString(CultureInfo.InvariantCulture); }
        }

        /// <summary>
        /// Journal of the evaluation.
        /// </summary>
        internal string TrialsPath
        {
            get { return PathOf(_Trials, _TrialsNumber); }
        }

        /// <summary>
        /// Journal of the task packs.
        /// </summary>
        internal string PacksPath
        {
            get { return PathOf(_Packs, _PacksNumber); }
        }

        internal RunnerJournalFiles(string folder)
        {
            _Folder = RunnerGuard.Text(folder, 4096, nameof(folder));
            _TrialsNumber = Highest(_Trials);
            _PacksNumber = Highest(_Packs);
        }

        /// <summary>
        /// Use a new journal for the evaluation from now on.
        /// </summary>
        internal void StartTrialsOver()
        {
            _TrialsNumber++;
            Touch(TrialsPath);
        }

        /// <summary>
        /// Use a new journal for the task packs from now on.
        /// </summary>
        internal void StartPacksOver()
        {
            _PacksNumber++;
            Touch(PacksPath);
        }

        /// <summary>
        /// Whether a file has at least one whole line. A file without one was cut off before anything ran.
        /// </summary>
        /// <param name="path">File. Not empty.</param>
        /// <returns>True when it has.</returns>
        internal static bool HasLine(string path)
        {
            RunnerGuard.Text(path, 4096, nameof(path));
            if (!File.Exists(path)) return false;
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                byte[] buffer = new byte[65536];
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0) if (Array.IndexOf(buffer, (byte)'\n', 0, read) >= 0) return true;
            }
            return false;
        }

        /// <summary>
        /// Whether a folder has a journal with at least one whole line.
        /// </summary>
        /// <param name="folder">Folder. Not empty. It may be missing.</param>
        /// <returns>True when it has.</returns>
        internal static bool Exist(string folder)
        {
            foreach (string file in In(folder)) if (HasLine(file)) return true;
            return false;
        }

        /// <summary>
        /// Copy every journal of a folder to another one.
        /// </summary>
        /// <param name="from">Folder with journals. Not empty.</param>
        /// <param name="to">Folder that exists. Not empty.</param>
        /// <exception cref="IOException">One could not be copied.</exception>
        internal static void Copy(string from, string to)
        {
            RunnerGuard.Text(to, 4096, nameof(to));
            foreach (string file in In(from))
            {
                using (FileStream source = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (FileStream target = RunnerFiles.Create(Path.Combine(to, Path.GetFileName(file)), FileMode.Create))
                {
                    source.CopyTo(target);
                    target.Flush(true);
                }
            }
        }

        private static List<string> In(string folder)
        {
            RunnerGuard.Text(folder, 4096, nameof(folder));
            List<string> ret = new List<string>();
            if (!Directory.Exists(folder)) return ret;
            ret.AddRange(Directory.EnumerateFiles(folder, _Trials + "*" + _Suffix));
            ret.AddRange(Directory.EnumerateFiles(folder, _Packs + "*" + _Suffix));
            return ret;
        }

        // Written at once, so that a crash before the first entry does not bring the old file back.
        private static void Touch(string path)
        {
            using (FileStream stream = RunnerFiles.Create(path, FileMode.Create)) stream.Flush(true);
        }

        private int Highest(string prefix)
        {
            int ret = 1;
            if (!Directory.Exists(_Folder)) return ret;
            foreach (string file in Directory.EnumerateFiles(_Folder, prefix + "*" + _Suffix))
            {
                string name = Path.GetFileName(file);
                int number;
                if (Int32.TryParse(name.AsSpan(prefix.Length, name.Length - prefix.Length - _Suffix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out number) && number < 1000000)
                    ret = Math.Max(ret, number);
            }
            return ret;
        }

        private string PathOf(string prefix, int number)
        {
            return Path.Combine(_Folder, prefix + number.ToString(CultureInfo.InvariantCulture) + _Suffix);
        }
    }
}
