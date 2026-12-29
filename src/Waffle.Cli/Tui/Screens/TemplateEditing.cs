namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit.Modals;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Cli.Commands;
    using Waffle.Cli.Tui.Catalog;
    using Waffle.Cli.Tui.Editor;
    using Waffle.Serialization;
    using Waffle.Suites;

    /// <summary>
    /// Opens the template editor: edit a template of a suite folder, start a new one, copy any template (built-in ones
    /// can only be copied), or delete one. The first time, asks for a suite folder and adds it to the settings.
    /// </summary>
    public static class TemplateEditing
    {
        /// <summary>
        /// The folder suggested when no suite folder is set, relative to the current directory.
        /// </summary>
        public const string SuggestedFolder = "my-suites";

        /// <summary>
        /// Edit a template. A built-in template opens as a copy in the suite folder.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="data">Catalog. Not null.</param>
        /// <param name="template">Template. Not null.</param>
        /// <returns>Completes when the editor is open (or the user canceled).</returns>
        public static Task EditAsync(WaffleTuiShell shell, CatalogData data, CatalogTemplate template)
        {
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(template);
            if (!template.IsEditable)
            {
                Tell(shell, "Built-in templates are read-only. Editing a copy in your suite folder.", NotificationSeverity.Info);
                return CopyAsync(shell, data, template);
            }
            string? content;
            try
            {
                content = File.ReadAllText(SuiteWorkspace.FullPath(template.Source, template.Path));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Tell(shell, "The suite file could not be read: " + e.Message, NotificationSeverity.Error);
                return Task.CompletedTask;
            }
            SuiteFileText file = SuiteFileText.Parse(content);
            TemplateSpan? span = file.Find(template.Id);
            if (span == null)
            {
                Tell(shell, "The template " + template.Id + " was not found in " + template.Path + "; it may have changed on disk. Reload with F5 on the Templates screen.", NotificationSeverity.Warning);
                return Task.CompletedTask;
            }
            TemplateDraft draft = new TemplateDraft { Folder = template.Source, RelativePath = template.Path, Dimension = template.Suite.Dimension, NewSuiteId = template.Suite.Id, SavedId = template.Id };
            shell.Show(new TemplateEditorScreen(shell, draft, file.TemplateText(span), false));
            return Task.CompletedTask;
        }

        /// <summary>
        /// Start a new template of a dimension, from a skeleton that passes its own checks.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="dimension">Dimension id. Not null or empty.</param>
        /// <returns>Completes when the editor is open (or the user canceled).</returns>
        public static async Task NewAsync(WaffleTuiShell shell, string dimension)
        {
            ArgumentNullException.ThrowIfNull(shell);
            if (String.IsNullOrWhiteSpace(dimension)) throw new ArgumentNullException(nameof(dimension));
            CatalogData? data = await EnsureFolderAsync(shell).ConfigureAwait(false);
            if (data == null) return;
            string id = TemplateSkeletons.FreeId(dimension + ".custom.example", data.Templates.Select(t => t.Id));
            TemplateDraft draft = TemplateDraft.ForDimension(data, shell.Context.SuiteFolders, dimension);
            string text = TemplateSkeletons.Template(dimension, id);
            shell.Post(() => shell.Show(new TemplateEditorScreen(shell, draft, text, true)));
        }

        /// <summary>
        /// Copy a template into the suite folder under a new id, and open the copy. A literal template, or a generated
        /// one whose generator builds any id, is copied as it is; a generated template whose generator builds only its
        /// own templates is copied as its first case (seed 1234, variant 0) written out as a literal template.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="data">Catalog. Not null.</param>
        /// <param name="template">Template. Not null.</param>
        /// <returns>Completes when the editor is open (or the user canceled).</returns>
        public static async Task CopyAsync(WaffleTuiShell shell, CatalogData data, CatalogTemplate template)
        {
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(template);
            string? content = await SuiteWorkspace.SourceTextAsync(template.Source, template.Path, CancellationToken.None).ConfigureAwait(false);
            TemplateSpan? span = content != null ? SuiteFileText.Parse(content).Find(template.Id) : null;
            if (content == null || span == null)
            {
                Tell(shell, "The template " + template.Id + " could not be read from " + template.Path + ".", NotificationSeverity.Error);
                return;
            }
            string source = SuiteFileText.Parse(content).TemplateText(span);
            string probeId = TemplateSkeletons.FreeId(template.Id + "-copy", data.Templates.Select(t => t.Id));
            if (!String.IsNullOrEmpty(template.Template.Generator) && !GeneratorAcceptsId(shell.Context.Evaluator, data, template, probeId))
            {
                Tell(shell, "The " + template.Template.Generator + " generator builds only its own templates, so the copy is one of its cases written out as a literal template.", NotificationSeverity.Info);
                await CopyAsLiteralAsync(shell, data, template, TemplatesScreen.DefaultSeed, 0).ConfigureAwait(false);
                return;
            }
            CatalogData? current = await EnsureFolderAsync(shell).ConfigureAwait(false);
            if (current == null) return;
            string id = TemplateSkeletons.FreeId(template.Id + "-copy", current.Templates.Select(t => t.Id));
            string dimension = template.Suite.Dimension;
            TemplateDraft draft = TemplateDraft.ForDimension(current, shell.Context.SuiteFolders, dimension);
            string text = SuiteFileText.WithId(source, id);
            shell.Post(() => shell.Show(new TemplateEditorScreen(shell, draft, text, true)));
        }

        /// <summary>
        /// Generate one case of a template and open it as a new literal template in the suite folder: the prompt,
        /// turns, tools, checks and reference with every value fixed.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="data">Catalog. Not null.</param>
        /// <param name="template">Template. Not null.</param>
        /// <param name="seed">Seed. Any value is valid.</param>
        /// <param name="variant">Variant, 0 or more.</param>
        /// <returns>Completes when the editor is open (or the case cannot be written as a literal template).</returns>
        public static async Task CopyAsLiteralAsync(WaffleTuiShell shell, CatalogData data, CatalogTemplate template, int seed, int variant)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(variant);
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(template);
            CaseInstance? c;
            int count;
            try
            {
                List<CaseInstance> cases = Generate(shell.Context.Evaluator, data.Suites, template, template.Id, seed, variant);
                List<CaseInstance> chosen = cases.Where(x => x.Variant == variant).ToList();
                count = chosen.Count;
                c = chosen.FirstOrDefault();
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                // Generators are code from any registered source; report the failure instead of losing it.
                Tell(shell, "The case could not be generated: " + e.Message, NotificationSeverity.Error);
                return;
            }
            if (c == null)
            {
                Tell(shell, "The template generated no case for variant " + variant + ".", NotificationSeverity.Warning);
                return;
            }
            string? problem = LiteralCase.Problem(c);
            if (problem != null)
            {
                Tell(shell, "This case cannot be written as a literal template: " + problem + ". Copy a template whose generator accepts a new id, or start a new one with n.", NotificationSeverity.Warning);
                return;
            }
            CatalogData? current = await EnsureFolderAsync(shell).ConfigureAwait(false);
            if (current == null) return;
            string id = TemplateSkeletons.FreeId(template.Id + "-literal", current.Templates.Select(t => t.Id));
            string description = "Case " + c.CaseId + " (seed " + seed + ") of " + template.Id + ", written out as a literal template."
                + (count > 1 ? " The variant has " + count + " cases; this is the first." : "");
            string text = LiteralCase.ToTemplateText(c, id, description);
            TemplateDraft draft = TemplateDraft.ForDimension(current, shell.Context.SuiteFolders, template.Suite.Dimension);
            shell.Post(() => shell.Show(new TemplateEditorScreen(shell, draft, text, true)));
        }

        /// <summary>
        /// True when a generated template's generator builds cases for the template under another id (some generators
        /// build only the templates they know by id).
        /// </summary>
        /// <param name="evaluator">Evaluator. Not null.</param>
        /// <param name="data">Catalog. Not null.</param>
        /// <param name="template">Template. Not null.</param>
        /// <param name="id">The other id.</param>
        /// <returns>True when generation works under the other id.</returns>
        public static bool GeneratorAcceptsId(WaffleEvaluator evaluator, CatalogData data, CatalogTemplate template, string id)
        {
            CliGuard.NotNull(id, nameof(id));
            ArgumentNullException.ThrowIfNull(evaluator);
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(template);
            try
            {
                string json = System.Text.Json.JsonSerializer.Serialize(template.Template, WaffleJsonContext.Default.CaseTemplate);
                CaseTemplate? clone = System.Text.Json.JsonSerializer.Deserialize(json, WaffleJsonContext.Default.CaseTemplate);
                if (clone == null) return false;
                clone.Id = id;
                LoadedSuite? original = data.Suites.Suites.FirstOrDefault(s => s.Source == template.Source && s.Path == template.Path);
                LoadedSuites probe = new LoadedSuites { Phrases = data.Suites.Phrases, Corpora = data.Suites.Corpora };
                probe.Suites.Add(new LoadedSuite
                {
                    Suite = new SuiteFile { SchemaVersion = 1, Id = "probe", Version = 1, Dimension = template.Suite.Dimension, Templates = new List<CaseTemplate> { clone } },
                    Path = template.Path,
                    Source = template.Source,
                    Fixtures = original != null ? original.Fixtures : new Dictionary<string, string>()
                });
                return Generate(evaluator, probe, template, id, TemplatesScreen.DefaultSeed, 0).Count > 0;
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                // A generator that rejects the id throws; any failure means the copy would not generate.
                return false;
            }
        }

        private static List<CaseInstance> Generate(WaffleEvaluator evaluator, LoadedSuites suites, CatalogTemplate template, string id, int seed, int variant)
        {
            Selection selection = new Selection { Requested = id };
            selection.Dimensions.Add(template.Suite.Dimension);
            selection.Templates.Add(id);
            if (!String.IsNullOrEmpty(template.Template.SubDimension)) selection.SubDimensions.Add(template.Template.SubDimension);
            return evaluator.GenerateCases(suites, selection, variant + 1 + CasePreview.OwnCases(template.Template), seed, new EvaluationRequest().MaxContextTokens);
        }

        /// <summary>
        /// Delete a template of a suite folder, after asking. The suite file is deleted when it was its only template;
        /// otherwise the suite version is raised.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="template">Template. Not null.</param>
        /// <param name="deleted">Runs on the UI thread after the delete.</param>
        /// <returns>Completes after the delete (or when the user kept the template).</returns>
        public static async Task DeleteAsync(WaffleTuiShell shell, CatalogTemplate template, Action deleted)
        {
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(template);
            ArgumentNullException.ThrowIfNull(deleted);
            if (!template.IsEditable)
            {
                Tell(shell, "Built-in templates cannot be deleted. Leave one out of a run with -" + template.Id + " in the dimensions.", NotificationSeverity.Info);
                return;
            }
            string full = SuiteWorkspace.FullPath(template.Source, template.Path);
            string content;
            try
            {
                content = File.ReadAllText(full);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Tell(shell, "The suite file could not be read: " + e.Message, NotificationSeverity.Error);
                return;
            }
            SuiteFileText file = SuiteFileText.Parse(content);
            TemplateSpan? span = file.Find(template.Id);
            if (span == null)
            {
                Tell(shell, "The template " + template.Id + " was not found in " + template.Path + ".", NotificationSeverity.Warning);
                return;
            }
            bool last = file.Templates.Count == 1;
            string question = last
                ? "Delete " + template.Id + "? It is the only template in " + template.Path + ", so the file is deleted."
                : "Delete " + template.Id + " from " + template.Path + "? The suite version is raised.";
            bool ok = await shell.ConfirmAsync(question, "Delete", "Keep").ConfigureAwait(false);
            if (!ok) return;
            try
            {
                if (last)
                {
                    File.Delete(full);
                }
                else
                {
                    SuiteFileText removed = SuiteFileText.Parse(file.Remove(span));
                    string updated = removed.Version.HasValue ? removed.WithVersion(removed.Version.Value + 1) : removed.Content;
                    SafeFile.WriteText(full, updated);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Tell(shell, "Not deleted: " + e.Message, NotificationSeverity.Error);
                return;
            }
            CatalogData.Invalidate(shell.Context);
            shell.Post(() =>
            {
                shell.Notify("Deleted " + template.Id + ".", NotificationSeverity.Success);
                deleted();
            });
        }

        /// <summary>
        /// Make sure there is a suite folder: when none is set, ask for one (suggesting my-suites in the current
        /// directory), create it, add it to the settings and reload the catalog.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <returns>The catalog with the folder loaded, or null when the user canceled.</returns>
        public static async Task<CatalogData?> EnsureFolderAsync(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            TuiContext context = shell.Context;
            if (context.SuiteFolders.Count == 0)
            {
                string suggested = context.Options.Env.ResolvePath(SuggestedFolder);
                string? answer = await shell.PromptAsync("Folder for your suites (created when missing; also listed in Settings)", suggested).ConfigureAwait(false);
                if (String.IsNullOrWhiteSpace(answer)) return null;
                string folder = context.Options.Env.ResolvePath(answer.Trim());
                try
                {
                    Directory.CreateDirectory(folder);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
                {
                    Tell(shell, "The folder could not be created: " + e.Message, NotificationSeverity.Error);
                    return null;
                }
                TaskCompletionSource<bool> saved = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                shell.Post(() =>
                {
                    context.Settings.SuiteDirectories = new List<string> { folder };
                    context.SaveSettings();
                    CatalogData.Invalidate(context);
                    saved.TrySetResult(true);
                });
                await saved.Task.ConfigureAwait(false);
            }
            return await CatalogData.LoadAsync(context, CancellationToken.None).ConfigureAwait(false);
        }

        private static void Tell(WaffleTuiShell shell, string message, NotificationSeverity severity)
        {
            shell.Post(() => shell.Notify(message, severity));
        }
    }
}
