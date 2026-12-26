namespace Waffle.Cli.Tui.Services
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Reporting;

    /// <summary>
    /// Summaries of every report in the results folder, newest first. Summaries keep only the figures screens list;
    /// full reports are read on demand and the most recent few are cached. Read and changed on the UI thread; loading
    /// runs in the background and posts the result.
    /// </summary>
    public class ReportIndex
    {
        private readonly Action<Action> _Post;
        private readonly Func<string> _Directory;
        private readonly Dictionary<string, EvaluationReport> _Cache = new Dictionary<string, EvaluationReport>(StringComparer.Ordinal);
        private readonly List<string> _CacheOrder = new List<string>();
        private List<ReportSummary> _Items = new List<ReportSummary>();
        private List<string> _Unreadable = new List<string>();
        private int _Generation = 0;
        private int _MaxReports = 1000;
        private int _CacheSize = 6;

        /// <summary>
        /// Most reports listed.
        /// Minimum 1, maximum 1000000. Default 1000.
        /// </summary>
        public int MaxReports
        {
            get { return _MaxReports; }
            set { _MaxReports = CliGuard.Range(value, 1, 1000000); }
        }

        /// <summary>
        /// Full reports kept in memory.
        /// Minimum 1, maximum 10000. Default 6.
        /// </summary>
        public int CacheSize
        {
            get { return _CacheSize; }
            set { _CacheSize = CliGuard.Range(value, 1, 10000); }
        }

        /// <summary>
        /// Raised on the UI thread after the list changes.
        /// </summary>
        public event Action? Changed;

        /// <summary>
        /// Summaries, newest first.
        /// </summary>
        public IReadOnlyList<ReportSummary> Items
        {
            get { return _Items; }
        }

        /// <summary>
        /// JSON files of the results folder that are no report or cannot be read, as full paths. Never null.
        /// </summary>
        public IReadOnlyList<string> Unreadable
        {
            get { return _Unreadable; }
        }

        /// <summary>
        /// A note about the files that cannot be read, naming the first.
        /// </summary>
        /// <returns>Text such as "2 files cannot be read as reports (broken.json, ...)", or null when there are none.</returns>
        public string? UnreadableNote()
        {
            if (_Unreadable.Count < 1) return null;
            return (_Unreadable.Count == 1 ? "1 file cannot be read as a report (" : _Unreadable.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " files cannot be read as reports (")
                + Commands.CliText.Printable(System.IO.Path.GetFileName(_Unreadable[0])) + (_Unreadable.Count == 1 ? ")" : ", ...)");
        }

        /// <summary>
        /// True once the first load has finished.
        /// </summary>
        public bool Loaded { get; private set; } = false;

        /// <summary>
        /// True while a load is running.
        /// </summary>
        public bool Loading { get; private set; } = false;

        /// <summary>
        /// The last load, for tests to await.
        /// </summary>
        public Task LastLoad { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// Create an index.
        /// </summary>
        /// <param name="post">Runs an action on the UI thread.</param>
        /// <param name="directory">Results folder.</param>
        public ReportIndex(Action<Action> post, Func<string> directory)
        {
            ArgumentNullException.ThrowIfNull(post);
            ArgumentNullException.ThrowIfNull(directory);
            _Post = post;
            _Directory = directory;
        }

        /// <summary>
        /// Reload the folder in the background. Call on the UI thread.
        /// </summary>
        /// <returns>The load.</returns>
        public Task RefreshAsync()
        {
            int generation = ++_Generation;
            string dir = _Directory();
            int max = MaxReports;
            Loading = true;
            LastLoad = Task.Run(async () =>
            {
                List<string> unreadable = new List<string>();
                List<ReportSummary> list = await ReportLibrary.LoadAsync(dir, max, CancellationToken.None, unreadable).ConfigureAwait(false);
                foreach (ReportSummary s in list) s.Report = null;
                _Post(() =>
                {
                    if (generation != _Generation) return;
                    _Items = list;
                    _Unreadable = unreadable;
                    Loaded = true;
                    Loading = false;
                    Raise();
                });
            });
            return LastLoad;
        }

        /// <summary>
        /// Replace the list directly, for tests and samples. Full reports given in the summaries are cached.
        /// </summary>
        /// <param name="summaries">Summaries.</param>
        public void SetItems(IEnumerable<ReportSummary> summaries)
        {
            ArgumentNullException.ThrowIfNull(summaries);
            _Generation++;
            List<ReportSummary> list = summaries.OrderByDescending(s => s.StartedUtc).ToList();
            foreach (ReportSummary s in list)
            {
                if (s.Report != null) Remember(s.Path, s.Report);
                s.Report = null;
            }
            _Items = list;
            _Unreadable = new List<string>();
            Loaded = true;
            Loading = false;
            Raise();
        }

        /// <summary>
        /// Add a report that was just written. Call on the UI thread.
        /// </summary>
        /// <param name="path">JSON path.</param>
        /// <param name="report">Report.</param>
        /// <returns>Its summary.</returns>
        public ReportSummary Add(string path, EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(path);
            ArgumentNullException.ThrowIfNull(report);
            ReportSummary s = ReportSummary.From(path, report);
            s.Report = null;
            Remember(path, report);
            List<ReportSummary> list = _Items.Where(i => !String.Equals(i.Path, path, StringComparison.Ordinal)).ToList();
            list.Add(s);
            _Items = list.OrderByDescending(i => i.StartedUtc).ToList();
            Raise();
            return s;
        }

        /// <summary>
        /// Delete a report's files (.json and .md) and remove it. Call on the UI thread.
        /// </summary>
        /// <param name="summary">Report.</param>
        /// <returns>Null on success, or the error.</returns>
        public string? Delete(ReportSummary summary)
        {
            ArgumentNullException.ThrowIfNull(summary);
            try
            {
                if (File.Exists(summary.Path)) File.Delete(summary.Path);
                string md = Path.ChangeExtension(summary.Path, ".md");
                if (File.Exists(md)) File.Delete(md);
            }
            catch (IOException ex)
            {
                return ex.Message;
            }
            catch (UnauthorizedAccessException ex)
            {
                return ex.Message;
            }
            _Cache.Remove(summary.Path);
            _CacheOrder.Remove(summary.Path);
            _Items = _Items.Where(i => !ReferenceEquals(i, summary)).ToList();
            Raise();
            return null;
        }

        /// <summary>
        /// The full report of a summary, from the cache or the file.
        /// </summary>
        /// <param name="summary">Summary.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The report, or null when it cannot be read.</returns>
        public async Task<EvaluationReport?> GetReportAsync(ReportSummary summary, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(summary);
            EvaluationReport? cached = TryGetCached(summary.Path);
            if (cached != null) return cached;
            EvaluationReport? report = await ReportLibrary.TryReadAsync(summary.Path, token).ConfigureAwait(false);
            if (report != null) _Post(() => Remember(summary.Path, report));
            return report;
        }

        /// <summary>
        /// A cached full report, or null.
        /// </summary>
        /// <param name="path">JSON path.</param>
        /// <returns>Report or null.</returns>
        public EvaluationReport? TryGetCached(string path)
        {
            CliGuard.NotNull(path, nameof(path));
            lock (_Cache)
            {
                EvaluationReport? r;
                return _Cache.TryGetValue(path, out r) ? r : null;
            }
        }

        /// <summary>
        /// Models with at least one report, sorted.
        /// </summary>
        /// <returns>Model names.</returns>
        public List<string> Models()
        {
            return _Items.Select(i => i.Model).Distinct(StringComparer.Ordinal).OrderBy(m => m, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>
        /// The newest report of each model, optionally only complete ones.
        /// </summary>
        /// <param name="completeOnly">Skip incomplete reports.</param>
        /// <returns>One summary per model, best overall first.</returns>
        public List<ReportSummary> LatestPerModel(bool completeOnly)
        {
            return _Items.Where(i => !completeOnly || i.Complete)
                .GroupBy(i => i.Model, StringComparer.Ordinal)
                .Select(g => g.OrderByDescending(i => i.StartedUtc).First())
                .OrderByDescending(i => i.Overall ?? -1)
                .ToList();
        }

        /// <summary>
        /// Reports of one model, oldest first.
        /// </summary>
        /// <param name="model">Model.</param>
        /// <returns>Summaries.</returns>
        public List<ReportSummary> ForModel(string model)
        {
            CliGuard.NotNull(model, nameof(model));
            return _Items.Where(i => String.Equals(i.Model, model, StringComparison.Ordinal)).OrderBy(i => i.StartedUtc).ToList();
        }

        private void Remember(string path, EvaluationReport report)
        {
            lock (_Cache)
            {
                _Cache[path] = report;
                _CacheOrder.Remove(path);
                _CacheOrder.Add(path);
                while (_CacheOrder.Count > Math.Max(1, CacheSize))
                {
                    _Cache.Remove(_CacheOrder[0]);
                    _CacheOrder.RemoveAt(0);
                }
            }
        }

        private void Raise()
        {
            Action? h = Changed;
            if (h != null) h();
        }
    }
}
