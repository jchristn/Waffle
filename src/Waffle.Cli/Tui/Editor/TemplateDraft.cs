namespace Waffle.Cli.Tui.Editor
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using Waffle.Cli.Tui.Catalog;
    using Waffle.Suites;

    /// <summary>
    /// Where the template being edited lives: a suite file in a suite folder, which may not exist yet, and the id the
    /// template had when it was last read or saved (null for a template that is not in the file yet).
    /// </summary>
    public class TemplateDraft
    {
        private string _Folder = "";
        private string _RelativePath = "";
        private string _Dimension = "";
        private string _NewSuiteId = "";

        /// <summary>
        /// Suite folder, full path.
        /// Not null.
        /// </summary>
        public string Folder
        {
            get { return _Folder; }
            set { _Folder = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Suite file path within the folder, with forward slashes.
        /// Not null.
        /// </summary>
        public string RelativePath
        {
            get { return _RelativePath; }
            set { _RelativePath = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// The suite's dimension.
        /// Not null.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Suite id used when the suite file is created.
        /// Not null.
        /// </summary>
        public string NewSuiteId
        {
            get { return _NewSuiteId; }
            set { _NewSuiteId = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// The template's id in the file, or null when the template is not in the file yet.
        /// </summary>
        public string? SavedId { get; set; } = null;

        /// <summary>
        /// Where a new template of a dimension goes: the first suite of that dimension in the suite folders, in folder
        /// order, or a new file <c>&lt;dimension&gt;/custom.json</c> in the first folder.
        /// </summary>
        /// <param name="data">The loaded catalog. Not null.</param>
        /// <param name="folders">Suite folders, full paths; at least one. Not null.</param>
        /// <param name="dimension">Dimension id. Not null or empty.</param>
        /// <returns>The draft, with no saved id.</returns>
        /// <exception cref="ArgumentNullException">An argument is null or empty.</exception>
        /// <exception cref="ArgumentException">There is no folder.</exception>
        public static TemplateDraft ForDimension(CatalogData data, IReadOnlyList<string> folders, string dimension)
        {
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(folders);
            if (String.IsNullOrWhiteSpace(dimension)) throw new ArgumentNullException(nameof(dimension));
            if (folders.Count == 0) throw new ArgumentException("Add a suite folder first.", nameof(folders));
            foreach (string folder in folders)
            {
                LoadedSuite? existing = data.Suites.Suites.FirstOrDefault(s => String.Equals(s.Source, folder, StringComparison.Ordinal)
                    && String.Equals(s.Suite.Dimension, dimension, StringComparison.Ordinal));
                if (existing != null)
                    return new TemplateDraft { Folder = folder, RelativePath = existing.Path, Dimension = dimension, NewSuiteId = existing.Suite.Id };
            }
            string first = folders[0];
            string relative = dimension + "/custom.json";
            for (int n = 2; File.Exists(SuiteWorkspace.FullPath(first, relative)) || data.Suites.Suites.Any(s => String.Equals(s.Source, first, StringComparison.Ordinal) && String.Equals(s.Path, relative, StringComparison.Ordinal)); n++)
                relative = dimension + "/custom-" + n.ToString(CultureInfo.InvariantCulture) + ".json";
            string suiteId = TemplateSkeletons.FreeId("custom-" + dimension, data.Suites.Suites.Select(s => s.Suite.Id));
            return new TemplateDraft { Folder = first, RelativePath = relative, Dimension = dimension, NewSuiteId = suiteId };
        }

        /// <summary>
        /// The suite file's full path.
        /// </summary>
        public string FullPath
        {
            get { return SuiteWorkspace.FullPath(Folder, RelativePath); }
        }

        /// <summary>
        /// True when the suite file exists on disk.
        /// </summary>
        public bool FileExists
        {
            get { return File.Exists(FullPath); }
        }

        /// <summary>
        /// The suite file's current text, or null when it does not exist.
        /// </summary>
        /// <returns>Text or null.</returns>
        /// <exception cref="IOException">The file cannot be read.</exception>
        public string? ReadFile()
        {
            string path = FullPath;
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }

        /// <summary>
        /// The suite file's text with the template in it: the saved template replaced, or the template added, or a new
        /// suite file holding only the template.
        /// </summary>
        /// <param name="fileContent">The file's current text, or null when it does not exist.</param>
        /// <param name="templateText">Template text. Not null.</param>
        /// <returns>File text.</returns>
        /// <exception cref="ArgumentNullException">Template text is null.</exception>
        public string Compose(string? fileContent, string templateText)
        {
            ArgumentNullException.ThrowIfNull(templateText);
            if (fileContent == null) return TemplateSkeletons.SuiteFile(NewSuiteId, Dimension, templateText);
            SuiteFileText file = SuiteFileText.Parse(fileContent);
            TemplateSpan? span = file.Find(SavedId);
            if (span != null) return file.Replace(span, templateText);
            if (file.HasTemplatesArray) return file.Append(templateText);
            return fileContent;
        }
    }
}
