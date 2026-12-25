namespace Waffle.Cli.Tui.Catalog
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Catalog;
    using Waffle.Suites;

    /// <summary>
    /// The dimensions and templates of the loaded suites, for the catalog screens. Loaded once per TUI context.
    /// </summary>
    public class CatalogData
    {
        private static readonly ConditionalWeakTable<TuiContext, Task<CatalogData>> _Cache = new ConditionalWeakTable<TuiContext, Task<CatalogData>>();
        private static readonly object _Lock = new object();

        /// <summary>
        /// The loaded suites.
        /// </summary>
        public LoadedSuites Suites { get; }

        /// <summary>
        /// Every template, in catalog order (dimension order, then id).
        /// </summary>
        public List<CatalogTemplate> Templates { get; }

        /// <summary>
        /// Errors found while loading the suite folders (the built-in suites have none). A folder with errors still
        /// shows the templates that parsed, so they can be fixed in the editor; a run fails until they are fixed.
        /// </summary>
        public List<string> Errors { get; } = new List<string>();

        /// <summary>
        /// The suite folders that were loaded, as full paths.
        /// </summary>
        public List<string> Folders { get; } = new List<string>();

        /// <summary>
        /// Build from a workspace load: the built-in suites, the suite folders, and their errors.
        /// </summary>
        /// <param name="load">Load. Not null.</param>
        /// <exception cref="ArgumentNullException">Load is null.</exception>
        public CatalogData(Waffle.Cli.Tui.Editor.WorkspaceLoad load) : this(load != null ? load.Suites : throw new ArgumentNullException(nameof(load)))
        {
            Errors.AddRange(load.Errors);
            Folders.AddRange(load.Folders);
        }

        /// <summary>
        /// Build from loaded suites.
        /// </summary>
        /// <param name="suites">Suites. Not null.</param>
        /// <exception cref="ArgumentNullException">Suites is null.</exception>
        public CatalogData(LoadedSuites suites)
        {
            ArgumentNullException.ThrowIfNull(suites);
            Suites = suites;
            List<CatalogTemplate> list = new List<CatalogTemplate>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (LoadedSuite s in suites.Suites)
            {
                foreach (CaseTemplate t in s.Suite.Templates)
                {
                    if (!seen.Add(s.Source + "|" + t.Id)) continue;
                    list.Add(new CatalogTemplate { Template = t, Suite = s.Suite, Source = s.Source, Path = s.Path });
                }
            }
            Templates = list.OrderBy(t => Order(t.Dimension)).ThenBy(t => t.Id, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// Load the suites for a context once; later calls return the same task.
        /// </summary>
        /// <param name="context">Context. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The catalog.</returns>
        /// <exception cref="ArgumentNullException">Context is null.</exception>
        public static Task<CatalogData> LoadAsync(TuiContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            lock (_Lock)
            {
                Task<CatalogData>? task;
                if (_Cache.TryGetValue(context, out task) && !task.IsFaulted && !task.IsCanceled) return task;
                task = Task.Run(async () =>
                {
                    Waffle.Cli.Tui.Editor.WorkspaceLoad load = await Waffle.Cli.Tui.Editor.SuiteWorkspace.LoadAsync(context.Evaluator, context.SuiteFolders, null, token).ConfigureAwait(false);
                    return new CatalogData(load);
                }, token);
                _Cache.AddOrUpdate(context, task);
                return task;
            }
        }

        /// <summary>
        /// Forget the loaded catalog of a context, so the next <see cref="LoadAsync"/> reads the suites again (after a
        /// template is saved or the suite folders change).
        /// </summary>
        /// <param name="context">Context. Not null.</param>
        /// <exception cref="ArgumentNullException">Context is null.</exception>
        public static void Invalidate(TuiContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            lock (_Lock)
            {
                _Cache.Remove(context);
            }
        }

        /// <summary>
        /// True when this catalog is the one a context's next <see cref="LoadAsync"/> returns.
        /// </summary>
        /// <param name="context">Context. Not null.</param>
        /// <returns>True when current.</returns>
        /// <exception cref="ArgumentNullException">Context is null.</exception>
        public bool IsCurrent(TuiContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            lock (_Lock)
            {
                Task<CatalogData>? task;
                return _Cache.TryGetValue(context, out task) && task.Status == TaskStatus.RanToCompletion && ReferenceEquals(task.Result, this);
            }
        }

        /// <summary>
        /// Find a template by id and suite source.
        /// </summary>
        /// <param name="id">Template id.</param>
        /// <param name="source">Suite source.</param>
        /// <returns>The template, or null.</returns>
        public CatalogTemplate? Find(string id, string source)
        {
            CliGuard.NotNull(id, nameof(id));
            CliGuard.NotNull(source, nameof(source));
            return Templates.FirstOrDefault(t => String.Equals(t.Id, id, StringComparison.Ordinal) && String.Equals(t.Source, source, StringComparison.Ordinal));
        }

        /// <summary>
        /// The dimensions to show: the catalog's dimensions, then any other dimension a loaded suite names.
        /// </summary>
        /// <returns>Dimension ids.</returns>
        public List<string> DimensionIds()
        {
            List<string> ids = DimensionCatalog.Dimensions.Select(d => d.Id).ToList();
            foreach (CatalogTemplate t in Templates)
                if (!ids.Contains(t.Dimension)) ids.Add(t.Dimension);
            return ids;
        }

        /// <summary>
        /// The templates of one dimension.
        /// </summary>
        /// <param name="dimension">Dimension id.</param>
        /// <returns>Templates.</returns>
        public List<CatalogTemplate> TemplatesOf(string dimension)
        {
            CliGuard.NotNull(dimension, nameof(dimension));
            return Templates.Where(t => String.Equals(t.Dimension, dimension, StringComparison.Ordinal)).ToList();
        }

        /// <summary>
        /// The sub-dimensions of one dimension, in first-seen order.
        /// </summary>
        /// <param name="dimension">Dimension id.</param>
        /// <returns>Sub-dimension ids.</returns>
        public List<string> SubDimensionsOf(string dimension)
        {
            CliGuard.NotNull(dimension, nameof(dimension));
            return TemplatesOf(dimension).Select(t => t.Template.SubDimension).Where(s => !String.IsNullOrEmpty(s)).Distinct().ToList();
        }

        /// <summary>
        /// The access a dimension's templates need, combined.
        /// </summary>
        /// <param name="dimension">Dimension id.</param>
        /// <returns>Comma-separated needs.</returns>
        public string NeedsOf(string dimension)
        {
            CliGuard.NotNull(dimension, nameof(dimension));
            List<string> order = new List<string> { "text", "multiTurn", "simulatedTools", "tools", "judge" };
            List<string> needs = TemplatesOf(dimension).SelectMany(t => t.Template.Requires.Count > 0 ? t.Template.Requires : new List<string> { "text" }).Distinct()
                .OrderBy(n => order.IndexOf(n) < 0 ? order.Count : order.IndexOf(n)).ThenBy(n => n, StringComparer.Ordinal).ToList();
            return needs.Count > 0 ? String.Join(",", needs) : "-";
        }

        /// <summary>
        /// True when any template of the dimension needs a judge.
        /// </summary>
        /// <param name="dimension">Dimension id.</param>
        /// <returns>True when judged.</returns>
        public bool UsesJudge(string dimension)
        {
            CliGuard.NotNull(dimension, nameof(dimension));
            return TemplatesOf(dimension).Any(t => t.UsesJudge);
        }

        /// <summary>
        /// Find a template by id.
        /// </summary>
        /// <param name="id">Template id.</param>
        /// <returns>The template, or null.</returns>
        public CatalogTemplate? Find(string id)
        {
            CliGuard.NotNull(id, nameof(id));
            return Templates.FirstOrDefault(t => String.Equals(t.Id, id, StringComparison.Ordinal));
        }

        private static int Order(string dimension)
        {
            int index = DimensionCatalog.IndexOf(dimension);
            return index < 0 ? Int32.MaxValue : index;
        }
    }
}
