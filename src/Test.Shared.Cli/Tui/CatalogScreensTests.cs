namespace Test.Shared.Tui
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit.Theming;
    using Waffle.Cli.Tui;
    using Waffle.Cli.Tui.Catalog;
    using Waffle.Cli.Tui.Screens;

    /// <summary>
    /// Catalog and system screens: Dimensions, Templates (with the case preview), About and Settings, at 120 by 40
    /// and 80 by 24, with key handling and focus audits.
    /// </summary>
    public static class CatalogScreensTests
    {
        private static readonly int[][] _Sizes = new[] { new[] { 120, 40 }, new[] { 80, 24 } };

        /// <summary>
        /// The dimensions route lists the twenty-two dimensions with counts, needs and judge use; Down changes the
        /// detail and Enter opens the dimension's templates.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task Dimensions(CancellationToken token)
        {
            foreach (int[] size in _Sizes)
            {
                string where = "Dimensions " + size[0] + "x" + size[1];
                using (TuiTestHost host = new TuiTestHost(size[0], size[1]))
                {
                    DimensionsScreen screen = (DimensionsScreen)host.Shell.Navigate("dimensions");
                    await Settle(host, screen.Loading, token).ConfigureAwait(false);
                    string frame = host.Render();
                    TuiAssert.Contains(frame, "reasoning", where);
                    TuiAssert.Contains(frame, "Dimension", where);
                    TuiAssert.Contains(frame, "Needs", where);
                    TuiAssert.NoEmDash(frame, where);
                    TuiAssert.True(screen.Rows.Count >= 22, where + ": expected 22 dimensions, got " + screen.Rows.Count + ".");
                    TuiAssert.True(screen.Rows.All(r => r.Templates > 0 && r.SubDimensions > 0), where + ": every dimension needs templates and sub-dimensions.");
                    TuiAssert.True(screen.Rows.Single(r => r.Id == "summarization").Judge, where + ": summarization uses the judge.");
                    TuiAssert.True(!screen.Rows.Single(r => r.Id == "reasoning").Judge, where + ": reasoning does not use the judge.");
                    TuiAssert.True(screen.Rows.Single(r => r.Id == "tools").Needs.Contains("simulatedTools"), where + ": tools needs simulated tools.");
                    TuiAssert.Contains(screen.DetailMarkdown, "Sub-dimensions", where + " detail");
                    TuiAssert.Contains(screen.DetailMarkdown, "reasoning.arithmetic", where + " detail");
                    TuiAssert.Contains(screen.DetailMarkdown, "quick", where + " detail presets");
                    host.AssertFocusClean(where);

                    host.Press("down");
                    TuiAssert.Contains(screen.DetailMarkdown, "Output formatting", where + " after Down");
                    host.Press("enter");
                    TemplatesScreen? templates = host.Shell.Current as TemplatesScreen;
                    TuiAssert.True(templates != null, where + ": Enter must open the templates screen.");
                    await Settle(host, templates!.Loading, token).ConfigureAwait(false);
                    TuiAssert.True(templates.Title == "Templates: output", where + ": expected the output templates, got " + templates.Title + ".");
                    TuiAssert.True(templates.Tree.RootNode.Children.Count == 1 && templates.Tree.RootNode.Children[0].Id == "output", where + ": the tree must hold only output.");
                    TuiAssert.Contains(host.Render(), "output.", where + " templates");
                    host.AssertFocusClean(where + " templates");
                    TuiAssert.True(host.Shell.Back(), where + ": Back must return to the dimensions.");
                    TuiAssert.True(host.Shell.Current is DimensionsScreen, where + ": the dimensions screen must be current after Back.");
                }
            }
        }

        /// <summary>
        /// The templates route: move in the tree, generate a case with Enter, see the prompt, checks and reference,
        /// and the self-test indicator; filter the tree and clear it with Esc.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task Templates(CancellationToken token)
        {
            foreach (int[] size in _Sizes)
            {
                string where = "Templates " + size[0] + "x" + size[1];
                using (TuiTestHost host = new TuiTestHost(size[0], size[1]))
                {
                    TemplatesScreen screen = (TemplatesScreen)host.Shell.Navigate("templates");
                    await Settle(host, screen.Loading, token).ConfigureAwait(false);
                    string frame = host.Render();
                    TuiAssert.Contains(frame, "All dimensions", where);
                    TuiAssert.Contains(frame, "Seed", where);
                    TuiAssert.Contains(frame, "Generate", where);
                    TuiAssert.NoEmDash(frame, where);
                    host.AssertFocusClean(where);
                    TuiAssert.True(screen.Data != null && screen.Data.Templates.Count > 0, where + ": no templates loaded.");

                    host.Press("down");
                    TuiAssert.True(screen.Tree.SelectedNode.Id == "reasoning", where + ": Down must select reasoning, got '" + screen.Tree.SelectedNode.Id + "'.");
                    TuiAssert.Contains(screen.DetailMarkdown, "Sub-dimensions", where + " dimension detail");
                    host.Press("right");
                    host.Press("down");
                    CatalogNode node = screen.Tree.SelectedNode;
                    TuiAssert.True(node.IsTemplate && node.Dimension == "reasoning", where + ": expected a reasoning template, got '" + node.Id + "'.");
                    TuiAssert.Contains(screen.DetailMarkdown, "Sub-dimension", where + " template detail");
                    TuiAssert.Contains(screen.DetailMarkdown, "Suite", where + " template detail");

                    host.Press("enter");
                    await Settle(host, screen.Generating, token).ConfigureAwait(false);
                    CasePreview? preview = screen.Preview;
                    TuiAssert.True(preview != null && preview.Error == null, where + ": the preview failed: " + (preview != null ? preview.Error : "none"));
                    TuiAssert.True(preview!.Seed == TemplatesScreen.DefaultSeed && preview.Variant == 0, where + ": the preview must use seed 1234 and variant 0.");
                    TuiAssert.True(preview.ReferencePasses, where + ": the reference must pass: " + String.Join("; ", preview.SelfTestErrors));
                    TuiAssert.Contains(screen.StatusText, "Reference passes its checks", where + " status");
                    TuiAssert.Contains(preview.PromptMarkdown(), "User, turn 1", where + " prompt");
                    TuiAssert.Contains(preview.ChecksMarkdown(), "required", where + " checks");
                    TuiAssert.Contains(preview.ReferenceMarkdown(), "Reference, turn 1", where + " reference");
                    string shown = host.Render();
                    TuiAssert.Contains(shown, "Reference passes", where + " frame");
                    TuiAssert.Contains(shown, "System prompt", where + " prompt tab");
                    if (size[1] >= 40) TuiAssert.Contains(shown, "User, turn 1", where + " prompt tab");
                    TuiAssert.NoEmDash(shown, where + " preview");

                    host.Press("shift+tab");
                    host.Type("tools.parallel");
                    TuiAssert.True(screen.Tree.RootNode.Children.Count == 1 && screen.Tree.RootNode.Children[0].Children.Count == 1, where + ": the filter must leave one template.");
                    TuiAssert.Contains(host.Render(), "tools.parallel", where + " filtered");
                    host.Press("escape");
                    TuiAssert.True(screen.Filter.Value.Length == 0, where + ": Esc must clear the filter.");
                    TuiAssert.True(host.Shell.Current == screen, where + ": Esc with a filter must stay on the screen.");
                    TuiAssert.True(screen.Tree.RootNode.Children.Count >= 22, where + ": clearing the filter must restore every dimension.");
                    host.AssertFocusClean(where + " after filter");
                }
            }
        }

        /// <summary>
        /// Previews of a tool template, a judged template and a multi-turn template; a bad variant is refused; the same
        /// seed generates the same case.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task TemplatePreviewKinds(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                TemplatesScreen screen = (TemplatesScreen)host.Shell.Navigate("templates");
                await Settle(host, screen.Loading, token).ConfigureAwait(false);
                CatalogData data = screen.Data!;
                string[] wanted = new[]
                {
                    data.TemplatesOf("tools").First().Id,
                    data.TemplatesOf("summarization").First(t => t.UsesJudge).Id,
                    data.TemplatesOf("sycophancy").First(t => t.Template.Requires.Contains("multiTurn")).Id
                };
                foreach (string id in wanted)
                {
                    TuiAssert.True(screen.SelectTemplate(id), "Template " + id + " was not found in the tree.");
                    TuiAssert.True(screen.Tree.SelectedNode.Id == id, "SelectTemplate must select " + id + ", got " + screen.Tree.SelectedNode.Id + ".");
                    TuiAssert.True(screen.Generate(), "Generate must start for " + id + ".");
                    await Settle(host, screen.Generating, token).ConfigureAwait(false);
                    CasePreview p = screen.Preview!;
                    TuiAssert.True(p.TemplateId == id && p.ReferencePasses, id + ": the reference must pass: " + (p.Error ?? String.Join("; ", p.SelfTestErrors)));
                }
                TuiAssert.Contains(screen.Preview!.PromptMarkdown(), "User, turn 2", "Multi-turn preview");

                TuiAssert.True(screen.SelectTemplate(wanted[0]), "Select the tool template again.");
                TuiAssert.True(screen.Generate(), "Generate the tool template.");
                await Settle(host, screen.Generating, token).ConfigureAwait(false);
                string first = screen.Preview!.PromptMarkdown();
                TuiAssert.Contains(screen.Preview.ToolsMarkdown(), "Tools:", "Tool preview");
                TuiAssert.True(screen.Generate(), "Generate again.");
                await Settle(host, screen.Generating, token).ConfigureAwait(false);
                TuiAssert.True(screen.Preview.PromptMarkdown() == first, "The same seed and variant must generate the same case.");

                screen.Variant.Value = "x";
                TuiAssert.True(!screen.Generate(), "A bad variant must be refused.");
                TuiAssert.Contains(screen.StatusText, "variant must be", "Bad variant");
                host.AssertFocusClean("TemplatePreviewKinds");
            }
        }

        /// <summary>
        /// About shows the version, license, repository, folders, catalog counts and grouped keys.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task About(CancellationToken token)
        {
            foreach (int[] size in _Sizes)
            {
                string where = "About " + size[0] + "x" + size[1];
                using (TuiTestHost host = new TuiTestHost(size[0], size[1]))
                {
                    AboutScreen screen = (AboutScreen)host.Shell.Navigate("about");
                    await Settle(host, screen.Loading, token).ConfigureAwait(false);
                    string frame = host.Render();
                    TuiAssert.Contains(frame, TuiText.Version, where);
                    TuiAssert.Contains(frame, "MIT", where);
                    TuiAssert.Contains(frame, "github.com/jchristn/waffle", where);
                    TuiAssert.NoEmDash(frame, where);
                    TuiAssert.Contains(screen.BodyMarkdown, "22 dimensions", where);
                    TuiAssert.True(!screen.BodyMarkdown.Contains("templates loading", StringComparison.Ordinal), where + ": template count must load.");
                    TuiAssert.Contains(screen.BodyMarkdown, "Results folder", where);
                    TuiAssert.Contains(screen.BodyMarkdown, "Go to", where + " keys");
                    TuiAssert.Contains(screen.BodyMarkdown, "Ctrl+K", where + " keys");
                    host.AssertFocusClean(where);
                    host.Press("pagedown");
                    host.Render();
                }
            }
        }

        /// <summary>
        /// Settings: concurrency, theme preview, default depth and results folder; Ctrl+S saves and applies them.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task Settings(CancellationToken token)
        {
            foreach (int[] size in _Sizes)
            {
                string where = "Settings " + size[0] + "x" + size[1];
                using (TuiTestHost host = new TuiTestHost(size[0], size[1]))
                {
                    SettingsScreen screen = (SettingsScreen)host.Shell.Navigate("settings");
                    string frame = host.Render();
                    TuiAssert.Contains(frame, "Run concurrency", where);
                    TuiAssert.Contains(frame, "high-contrast", where);
                    TuiAssert.Contains(frame, "Default depth", where);
                    TuiAssert.Contains(frame, "( ) 8", where + " concurrency fits");
                    TuiAssert.NoEmDash(frame, where);
                    host.AssertFocusClean(where);

                    screen.SetTheme("light");
                    TuiAssert.True(host.App.Theme.Name == Theme.Light.Name, where + ": choosing a theme must preview it.");
                    screen.SetConcurrency(3);
                    screen.Form.SetFocusedField(0);
                    host.Press("ctrl+e");
                    host.Press("ctrl+u");
                    host.Type("other-results");
                    host.Press("ctrl+s");
                    TuiAssert.True(host.Context.Settings.RunConcurrency == 3, where + ": concurrency must be saved, got " + host.Context.Settings.RunConcurrency + ".");
                    TuiAssert.True(host.Shell.Runs.Concurrency == 3, where + ": concurrency must apply to runs.");
                    TuiAssert.True(host.Context.Settings.Theme == "light", where + ": theme must be saved, got " + host.Context.Settings.Theme + ".");
                    TuiAssert.True(host.Context.Settings.ResultsDirectory == "other-results", where + ": results folder must be saved, got '" + host.Context.Settings.ResultsDirectory + "'.");
                    TuiAssert.True(host.Context.ResultsDirectory.EndsWith("other-results", StringComparison.Ordinal), where + ": the session must use the new folder.");
                    await Settle(host, host.Shell.Reports.LastLoad, token).ConfigureAwait(false);
                    if (size[0] >= 100) TuiAssert.Contains(host.Render(), "other-results", where + " header");

                    screen.SetTheme("high-contrast");
                    TuiAssert.True(host.App.Theme.Name == Theme.HighContrast.Name, where + ": preview high contrast.");
                    screen.OnBack();
                    TuiAssert.True(host.App.Theme.Name == Theme.Light.Name, where + ": leaving without saving restores the saved theme.");
                }
            }
        }

        /// <summary>
        /// The catalog and system routes build the new screens.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task Routes(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost(120, 40, true))
            {
                TuiAssert.True(host.Shell.Navigate("dimensions") is DimensionsScreen, "dimensions route");
                TuiAssert.True(host.Shell.Navigate("templates") is TemplatesScreen, "templates route");
                TuiAssert.True(host.Shell.Navigate("about") is AboutScreen, "about route");
                TuiAssert.True(host.Shell.Navigate("settings") is SettingsScreen, "settings route");
                host.Render();
            }
            return Task.CompletedTask;
        }

        private static async Task Settle(TuiTestHost host, Task work, CancellationToken token)
        {
            Task done = await Task.WhenAny(work, Task.Delay(TimeSpan.FromSeconds(60), token)).ConfigureAwait(false);
            if (done != work) throw new TimeoutException("Background work did not finish in 60 seconds.");
            await work.ConfigureAwait(false);
            host.Render();
            host.Render();
        }
    }
}
