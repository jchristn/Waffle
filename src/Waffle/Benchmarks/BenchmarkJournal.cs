namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;

    /// <summary>
    /// File with one line for each item, so that an interrupted benchmark can continue. The first line says which run it belongs to. Thread safe.
    /// </summary>
    internal sealed class BenchmarkJournal : IDisposable
    {
        private const string _Kind = "waffle-benchmark";
        private static readonly BenchmarkJsonContext _Compact = new BenchmarkJsonContext(new JsonSerializerOptions(BenchmarkJsonContext.Default.Options) { WriteIndented = false });
        private readonly StreamWriter _Writer;
        private readonly SemaphoreSlim _Lock = new SemaphoreSlim(1, 1);

        private BenchmarkJournal(FileStream stream)
        {
            _Writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
        }

        /// <summary>
        /// Open a journal, new or to be continued.
        /// </summary>
        /// <param name="path">File.</param>
        /// <param name="key">What identifies the run: its benchmark, model and settings.</param>
        /// <param name="done">Receives the items that have a reply, by identifier.</param>
        /// <param name="failed">Receives the identifiers of all items that failed at some time.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Journal.</returns>
        /// <exception cref="WaffleException">The file belongs to another run, or another process uses it.</exception>
        internal static async Task<BenchmarkJournal> OpenAsync(string path, string key, Dictionary<string, BenchmarkItemResult> done, HashSet<string> failed, CancellationToken token)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            ArgumentNullException.ThrowIfNull(key);
            ArgumentNullException.ThrowIfNull(done);
            ArgumentNullException.ThrowIfNull(failed);
            string? folder = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!String.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            FileStream stream;
            try
            {
                stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
            }
            catch (IOException ex)
            {
                throw new WaffleException("The journal " + path + " cannot be opened: " + ex.Message, ex);
            }
            try
            {
                string text;
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8, false, 4096, true)) text = await reader.ReadToEndAsync(token).ConfigureAwait(false);
                string[] lines = text.Split('\n');
                if (text.Trim().Length > 0 && !BelongsTo(lines[0], key)) throw new WaffleException("The journal " + path + " belongs to a run with another benchmark, model or settings. Give another file, or delete it.");
                for (int i = 1; i < lines.Length; i++)
                {
                    // A crash can leave half of the last line. Its item is then asked again.
                    BenchmarkItemResult? item = Item(lines[i]);
                    if (item == null) continue;
                    if (item.Error == null) done[item.Id] = item;
                    else failed.Add(item.Id);
                }
                BenchmarkJournal ret = new BenchmarkJournal(stream);
                if (text.Trim().Length < 1) await ret._Writer.WriteLineAsync(new JsonObject { ["kind"] = _Kind, ["key"] = key }.ToJsonString().AsMemory(), token).ConfigureAwait(false);
                else if (!text.EndsWith('\n')) await ret._Writer.WriteLineAsync().ConfigureAwait(false);
                return ret;
            }
            catch
            {
                await stream.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }

        internal async Task AddAsync(BenchmarkItemResult item)
        {
            ArgumentNullException.ThrowIfNull(item);
            string line = JsonSerializer.Serialize(item, _Compact.BenchmarkItemResult);
            await _Lock.WaitAsync().ConfigureAwait(false);
            try
            {
                await _Writer.WriteLineAsync(line).ConfigureAwait(false);
            }
            finally
            {
                _Lock.Release();
            }
        }

        public void Dispose()
        {
            _Writer.Dispose();
            _Lock.Dispose();
        }

        private static bool BelongsTo(string line, string key)
        {
            try
            {
                using (JsonDocument doc = JsonText.Parse(line))
                {
                    JsonElement kind;
                    JsonElement found;
                    return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("kind", out kind) && kind.ValueEquals(_Kind) && doc.RootElement.TryGetProperty("key", out found) && found.ValueEquals(key);
                }
            }
            catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException)
            {
                return false;
            }
        }

        private static BenchmarkItemResult? Item(string line)
        {
            if (line.Trim().Length < 1) return null;
            try
            {
                return JsonSerializer.Deserialize(line, BenchmarkJsonContext.Default.BenchmarkItemResult);
            }
            catch (Exception ex) when (ex is JsonException || ex is ArgumentException)
            {
                return null;
            }
        }
    }
}
