namespace Waffle.Journaling
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;

    /// <summary>
    /// A journal in a file with one JSON object per line. Each entry is flushed before AppendAsync returns. A last line that
    /// was cut off while it was written is ignored, and removed when the run resumes. Where the platform supports it, only the
    /// owner can read a file created here, because it holds results and possibly transcripts. One journal object at a time can
    /// have the file open for writing: a second one, in this or another process, gets a JournalInUseException. This needs a file system
    /// that supports file locks. Thread safe. Dispose closes the file and keeps it.
    /// </summary>
    public sealed class FileRunJournal : IRunJournal, IDisposable
    {
        private const string _OwnerSuffix = ".owner";

        private readonly SemaphoreSlim _Lock = new SemaphoreSlim(1, 1);
        private FileStream? _Stream = null;
        private Dictionary<string, string> _HostData = new Dictionary<string, string>(StringComparer.Ordinal);
        private bool _Disposed = false;
        private bool _OwnerWritten = false;

        /// <summary>
        /// Full path of the file.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// Data added to the Plan entry for the host's own use when it resumes the run. Must not contain secrets. Default
        /// empty.
        /// Not null.
        /// </summary>
        public Dictionary<string, string> HostData
        {
            get { return _HostData; }
            set { _HostData = Guard.NotNull(value); }
        }

        /// <summary>
        /// True to skip lines after the plan that cannot be read, so that their trials run again. The lines stay in the file.
        /// False to refuse a file with such a line. Default false. Set it before the file is read.
        /// </summary>
        public bool SkipDamagedLines { get; set; } = false;

        /// <summary>
        /// Lines that the last reading skipped. Default 0. Minimum 0.
        /// </summary>
        public int DamagedLines { get; private set; } = 0;

        /// <summary>
        /// True to keep the id of this process in a second file, the path with ".owner" added, while the journal is open.
        /// Another process that is refused can then name this one. Dispose deletes the file. Default false. Set it before the
        /// journal is opened.
        /// </summary>
        public bool NameOwner { get; set; } = false;

        /// <summary>
        /// Instantiate the journal. The file is opened by OpenAsync, or when the first entry is written.
        /// </summary>
        /// <param name="path">File path. Its folder is created when missing. Not empty.</param>
        /// <exception cref="ArgumentException">path is empty.</exception>
        public FileRunJournal(string path)
        {
            Path = System.IO.Path.GetFullPath(Guard.NotBlank(path, nameof(path)));
        }

        /// <summary>
        /// Path of the file that names the process of an open journal. It exists only while a journal with NameOwner is open,
        /// or after that process was killed.
        /// </summary>
        /// <param name="path">Path of the journal. Not blank.</param>
        /// <returns>Path.</returns>
        /// <exception cref="ArgumentException">path is blank.</exception>
        public static string OwnerPath(string path)
        {
            return Guard.NotBlank(path, nameof(path)) + _OwnerSuffix;
        }

        /// <summary>
        /// The process that said it has a journal open.
        /// </summary>
        /// <param name="path">Path of the journal. Not blank.</param>
        /// <returns>Process id, or null when it is not known or that process has ended.</returns>
        /// <exception cref="ArgumentException">path is blank.</exception>
        public static int? OwnerOf(string path)
        {
            try
            {
                int id;
                if (!Int32.TryParse(File.ReadAllText(OwnerPath(path)), NumberStyles.None, CultureInfo.InvariantCulture, out id) || id < 1) return null;
                using (Process process = Process.GetProcessById(id)) return process.Id;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException || (ex is ArgumentException && !String.IsNullOrWhiteSpace(path)))
            {
                return null;
            }
        }

        /// <summary>
        /// Open the existing file for this journal alone, before it is read, so that two processes cannot both continue the
        /// run. Does nothing when it is open. WaffleEvaluator.ResumeAsync calls this.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="JournalInUseException">Another journal object has the file open.</exception>
        /// <exception cref="WaffleConfigurationException">The file is missing or damaged.</exception>
        /// <exception cref="IOException">The file cannot be opened.</exception>
        /// <exception cref="UnauthorizedAccessException">The file may not be written.</exception>
        public async Task OpenAsync(CancellationToken token)
        {
            await _Lock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                ObjectDisposedException.ThrowIf(_Disposed, this);
                _Stream ??= Open(FileMode.Open);
            }
            finally
            {
                _Lock.Release();
            }
        }

        /// <summary>
        /// Dispose the journal and delete its file. While the file is open, no other process can take it in between.
        /// </summary>
        /// <exception cref="IOException">The file cannot be deleted.</exception>
        /// <exception cref="UnauthorizedAccessException">The file may not be deleted.</exception>
        public void Delete()
        {
            // Windows does not delete an open file, and does not let another process delete one that a run has opened since.
            if (OperatingSystem.IsWindows()) Dispose();
            try
            {
                File.Delete(Path);
            }
            finally
            {
                Dispose();
            }
        }

        /// <inheritdoc />
        /// <exception cref="JournalInUseException">Another journal object has the file open.</exception>
        public async Task AppendAsync(RunJournalEntry entry, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(entry);
            await _Lock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                ObjectDisposedException.ThrowIf(_Disposed, this);
                _Stream ??= Open(FileMode.OpenOrCreate);
                if (entry.Kind == RunJournalEntryKindEnum.Plan)
                {
                    if (_Stream.Position > 0)
                        throw new WaffleConfigurationException("The journal " + Path + " already holds a run. Resume that run, or choose another file.");
                    if (entry.Plan != null)
                        foreach (KeyValuePair<string, string> data in HostData) entry.Plan.HostData[data.Key] = data.Value;
                }
                byte[] line = new UTF8Encoding(false).GetBytes(RunJournalJson.Serialize(entry) + "\n");
                long before = _Stream.Position;
                try
                {
                    // What was cut off while it was written, before the run stopped.
                    if (_Stream.Length > before) _Stream.SetLength(before);
                    await _Stream.WriteAsync(line, CancellationToken.None).ConfigureAwait(false);
                    await _Stream.FlushAsync(CancellationToken.None).ConfigureAwait(false);
                }
                catch (IOException)
                {
                    // Leave no half line behind that a later entry would be appended to.
                    TryTruncate(_Stream, before);
                    throw;
                }
                catch (ArgumentOutOfRangeException ex)
                {
                    // What .NET throws when the file reaches the largest size that the file system or a limit allows.
                    TryTruncate(_Stream, before);
                    throw new IOException("The file " + Path + " has reached the largest size it may have.", ex);
                }
            }
            finally
            {
                _Lock.Release();
            }
        }

        /// <inheritdoc />
        public async Task<List<RunJournalEntry>> ReadAsync(CancellationToken token)
        {
            await _Lock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                ObjectDisposedException.ThrowIf(_Disposed, this);
                byte[] bytes;
                if (_Stream != null)
                {
                    long end = _Stream.Position;
                    try
                    {
                        _Stream.Seek(0, SeekOrigin.Begin);
                        bytes = new byte[end];
                        await _Stream.ReadExactlyAsync(bytes, token).ConfigureAwait(false);
                    }
                    finally
                    {
                        _Stream.Seek(end, SeekOrigin.Begin);
                    }
                }
                else
                {
                    if (!File.Exists(Path)) throw new WaffleConfigurationException("The journal " + Path + " does not exist.");
                    using (FileStream stream = OpenFile(new FileStreamOptions { Mode = FileMode.Open, Access = FileAccess.Read, Share = FileShare.ReadWrite | FileShare.Delete }))
                    using (MemoryStream all = new MemoryStream())
                    {
                        await stream.CopyToAsync(all, token).ConfigureAwait(false);
                        bytes = all.ToArray();
                    }
                }
                List<RunJournalEntry> entries = new List<RunJournalEntry>();
                Scan(bytes, entries);
                if (entries.Count < 1 || entries[0].Kind != RunJournalEntryKindEnum.Plan || entries[0].Plan == null)
                    throw new WaffleConfigurationException("The file " + Path + " is not a run journal, or the run stopped before its plan was written.");
                return entries;
            }
            finally
            {
                _Lock.Release();
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_Disposed) return;
            _Disposed = true;
            // First, while no other process can have written its own.
            if (_OwnerWritten) DeleteOwner();
            try
            {
                _Stream?.Dispose();
            }
            catch (IOException)
            {
                // On a full disk. Every entry that AppendAsync accepted is stored, and the others were reported.
            }
            _Lock.Dispose();
        }

        private FileStream Open(FileMode mode)
        {
            if (mode == FileMode.Open && !File.Exists(Path)) throw new WaffleConfigurationException("The journal " + Path + " does not exist.");
            if (mode != FileMode.Open) Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            // Without a buffer nothing is left to write when the file is closed. On Unix only asking for the file alone keeps a
            // second writer out, and reading is allowed again below. On Windows not sharing writing does both.
            FileStreamOptions options = new FileStreamOptions { Mode = mode, Access = FileAccess.ReadWrite, Share = OperatingSystem.IsWindows() ? FileShare.Read : FileShare.None, BufferSize = 0 };
            if (!OperatingSystem.IsWindows() && mode != FileMode.Open) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            FileStream stream = OpenFile(options);
            try
            {
                if (!FileLock.LetOthersRead(stream)) throw new JournalInUseException(Path, OwnerOf(Path), new IOException("Another process has locked the file."));
                // The run that had it may have finished and deleted it while it was being opened.
                if (mode == FileMode.Open && !File.Exists(Path)) throw new WaffleConfigurationException("The journal " + Path + " does not exist.");
                byte[] bytes = new byte[stream.Length];
                stream.ReadExactly(bytes);
                stream.Seek(Scan(bytes, null), SeekOrigin.Begin);
                WriteOwner();
                return stream;
            }
            catch (WaffleConfigurationException)
            {
                stream.Dispose();
                throw;
            }
            catch (IOException)
            {
                stream.Dispose();
                throw;
            }
        }

        private FileStream OpenFile(FileStreamOptions options)
        {
            try
            {
                return new FileStream(Path, options);
            }
            catch (IOException ex) when (FileLock.IsLocked(ex))
            {
                throw new JournalInUseException(Path, OwnerOf(Path), ex);
            }
        }

        private void WriteOwner()
        {
            if (!NameOwner) return;
            try
            {
                File.WriteAllText(OwnerPath(Path), Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
                _OwnerWritten = true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // It only helps to explain a refusal.
            }
        }

        private void DeleteOwner()
        {
            try
            {
                File.Delete(OwnerPath(Path));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // The id of an ended process is ignored.
            }
        }

        // Returns the length of the part that holds whole entries.
        private int Scan(byte[] bytes, List<RunJournalEntry>? entries)
        {
            DamagedLines = 0;
            int start = 0;
            int number = 0;
            while (start < bytes.Length)
            {
                int end = Array.IndexOf(bytes, (byte)'\n', start);
                if (end < 0) return start;
                number++;
                string line = Encoding.UTF8.GetString(bytes, start, end - start);
                if (!String.IsNullOrWhiteSpace(line))
                {
                    try
                    {
                        RunJournalEntry entry = RunJournalJson.Deserialize(line);
                        if (SkipDamagedLines && Hollow(entry)) throw new JsonException("The entry has no content.");
                        entries?.Add(entry);
                    }
                    catch (Exception ex) when (ex is JsonException || ex is ArgumentException || ex is WaffleException)
                    {
                        if (end == bytes.Length - 1 && number > 1) return start;
                        if (SkipDamagedLines && number > 1)
                        {
                            DamagedLines++;
                            start = end + 1;
                            continue;
                        }
                        throw new WaffleConfigurationException("Line " + number.ToString(CultureInfo.InvariantCulture) + " of the journal " + Path + " is damaged: " + ex.Message, ex);
                    }
                }
                start = end + 1;
            }
            return start;
        }

        // Whole JSON that lost what its kind needs.
        private static bool Hollow(RunJournalEntry entry)
        {
            switch (entry.Kind)
            {
                case RunJournalEntryKindEnum.Trial: return entry.CaseId == null || entry.Result == null;
                case RunJournalEntryKindEnum.Performance: return entry.Performance == null;
                default: return false;
            }
        }

        private static void TryTruncate(FileStream stream, long length)
        {
            try
            {
                stream.SetLength(length);
                stream.Seek(length, SeekOrigin.Begin);
            }
            catch (IOException)
            {
                // The next reader ignores the cut-off line.
            }
        }
    }
}
