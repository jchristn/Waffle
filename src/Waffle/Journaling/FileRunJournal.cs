namespace Waffle.Journaling
{
    using System;
    using System.Collections.Generic;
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
    /// owner can read a file created here, because it holds results and possibly transcripts. Thread safe. Dispose closes the
    /// file and keeps it.
    /// </summary>
    public sealed class FileRunJournal : IRunJournal, IDisposable
    {
        private readonly SemaphoreSlim _Lock = new SemaphoreSlim(1, 1);
        private FileStream? _Stream = null;
        private Dictionary<string, string> _HostData = new Dictionary<string, string>(StringComparer.Ordinal);
        private bool _Disposed = false;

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
        /// Instantiate the journal. The file is opened when the first entry is written.
        /// </summary>
        /// <param name="path">File path. Its folder is created when missing. Not empty.</param>
        /// <exception cref="ArgumentException">path is empty.</exception>
        public FileRunJournal(string path)
        {
            Path = System.IO.Path.GetFullPath(Guard.NotBlank(path, nameof(path)));
        }

        /// <inheritdoc />
        public async Task AppendAsync(RunJournalEntry entry, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(entry);
            await _Lock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                ObjectDisposedException.ThrowIf(_Disposed, this);
                _Stream ??= Open();
                if (entry.Kind == RunJournalEntryKindEnum.Plan)
                {
                    if (_Stream.Length > 0)
                        throw new WaffleConfigurationException("The journal " + Path + " already holds a run. Resume that run, or choose another file.");
                    if (entry.Plan != null)
                        foreach (KeyValuePair<string, string> data in HostData) entry.Plan.HostData[data.Key] = data.Value;
                }
                byte[] line = new UTF8Encoding(false).GetBytes(RunJournalJson.Serialize(entry) + "\n");
                long before = _Stream.Position;
                try
                {
                    await _Stream.WriteAsync(line, CancellationToken.None).ConfigureAwait(false);
                    await _Stream.FlushAsync(CancellationToken.None).ConfigureAwait(false);
                }
                catch (IOException)
                {
                    // Leave no half line behind that a later entry would be appended to.
                    TryTruncate(_Stream, before);
                    throw;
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
                if (!File.Exists(Path)) throw new WaffleConfigurationException("The journal " + Path + " does not exist.");
                byte[] bytes;
                using (FileStream stream = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (MemoryStream all = new MemoryStream())
                {
                    await stream.CopyToAsync(all, token).ConfigureAwait(false);
                    bytes = all.ToArray();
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
            _Stream?.Dispose();
            _Lock.Dispose();
        }

        private FileStream Open()
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            FileStreamOptions options = new FileStreamOptions { Mode = FileMode.OpenOrCreate, Access = FileAccess.ReadWrite, Share = FileShare.Read };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            FileStream stream = new FileStream(Path, options);
            try
            {
                byte[] bytes = new byte[stream.Length];
                stream.ReadExactly(bytes);
                int end = Scan(bytes, null);
                if (end < bytes.Length) stream.SetLength(end);
                stream.Seek(0, SeekOrigin.End);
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

        // Returns the length of the part that holds whole entries.
        private int Scan(byte[] bytes, List<RunJournalEntry>? entries)
        {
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
                        entries?.Add(entry);
                    }
                    catch (Exception ex) when (ex is JsonException || ex is ArgumentException || ex is WaffleException)
                    {
                        if (end == bytes.Length - 1 && number > 1) return start;
                        throw new WaffleConfigurationException("Line " + number.ToString(CultureInfo.InvariantCulture) + " of the journal " + Path + " is damaged: " + ex.Message, ex);
                    }
                }
                start = end + 1;
            }
            return start;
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
