namespace Test.Shared.Tui
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit.Input;
    using Waffle;
    using Waffle.Cli.Tui.Catalog;
    using Waffle.Cli.Tui.Editor;
    using Waffle.Cli.Tui.Screens;
    using Waffle.Cli.Tui.Widgets;
    using Waffle.Suites;

    /// <summary>
    /// The template editor: the suite file splicer, the code editor widget, and the editor screen (new, edit, copy,
    /// delete, problems, save with a version raise, unsaved-change guards, the first-time folder prompt).
    /// </summary>
    public static class TemplateEditorTests
    {
        private const string _File = "// header comment\n"
            + "{\n"
            + "  \"schemaVersion\": 1,\n"
            + "  \"id\": \"t\",\n"
            + "  \"version\": 3, // keep me\n"
            + "  \"dimension\": \"reasoning\",\n"
            + "  \"templates\": [\n"
            + "    {\n"
            + "      \"id\": \"reasoning.a\",\n"
            + "      \"x\": { \"id\": \"nested\", \"s\": \"a } \\\" ] string\" }\n"
            + "    },\n"
            + "    /* middle */\n"
            + "    {\n"
            + "      \"id\": \"reasoning.b\"\n"
            + "    }\n"
            + "  ]\n"
            + "}\n";

        /// <summary>
        /// The splicer finds templates, ids and the version, and replaces, adds and removes one template while comments
        /// and the other templates stay as they were.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task SuiteFileSplicing(CancellationToken token)
        {
            SuiteFileText file = SuiteFileText.Parse(_File);
            TuiAssert.True(file.Templates.Count == 2, "expected 2 templates, got " + file.Templates.Count + ".");
            TuiAssert.True(file.Templates[0].Id == "reasoning.a" && file.Templates[1].Id == "reasoning.b", "ids: " + String.Join(",", file.Templates.Select(t => t.Id)));
            TuiAssert.True(file.Version == 3, "version must be 3.");
            string a = file.TemplateText(file.Templates[0]);
            TuiAssert.True(a.StartsWith("{\n  \"id\": \"reasoning.a\"", StringComparison.Ordinal) && a.EndsWith("\n}", StringComparison.Ordinal), "dedented text: " + a);

            string replaced = file.Replace(file.Templates[0], "{\n  \"id\": \"reasoning.a2\",\n  \"k\": 1\n}");
            TuiAssert.Contains(replaced, "    {\n      \"id\": \"reasoning.a2\",\n      \"k\": 1\n    },", "replace keeps indentation");
            TuiAssert.Contains(replaced, "// header comment", "replace keeps comments");
            TuiAssert.Contains(replaced, "/* middle */", "replace keeps comments");
            TuiAssert.Contains(replaced, "\"version\": 3, // keep me", "replace keeps the version line");
            AssertJson(replaced, new[] { "reasoning.a2", "reasoning.b" }, "replace");

            string appended = file.Append("{\n  \"id\": \"reasoning.c\"\n}");
            AssertJson(appended, new[] { "reasoning.a", "reasoning.b", "reasoning.c" }, "append");
            TuiAssert.Contains(appended, "    },\n    {\n      \"id\": \"reasoning.c\"\n    }\n  ]", "append formatting");

            string removedFirst = file.Remove(file.Templates[0]);
            AssertJson(removedFirst, new[] { "reasoning.b" }, "remove first");
            TuiAssert.True(!removedFirst.Contains("nested", StringComparison.Ordinal), "remove first must take its nested object.");
            string removedLast = file.Remove(file.Templates[1]);
            AssertJson(removedLast, new[] { "reasoning.a" }, "remove last");

            TuiAssert.Contains(file.WithVersion(4), "\"version\": 4, // keep me", "version raise");
            TuiAssert.True(SuiteFileText.IdOf(a) == "reasoning.a", "IdOf");
            string renamed = SuiteFileText.WithId(a, "reasoning.z");
            TuiAssert.True(SuiteFileText.IdOf(renamed) == "reasoning.z" && renamed.Contains("\"nested\"", StringComparison.Ordinal), "WithId changes only the top id: " + renamed);

            SuiteFileText empty = SuiteFileText.Parse("{ \"id\": \"e\", \"version\": 1, \"templates\": [ ] }");
            AssertJson(empty.Append("{\n  \"id\": \"reasoning.only\"\n}"), new[] { "reasoning.only" }, "append to an empty array");
            SuiteFileText broken = SuiteFileText.Parse("not json");
            TuiAssert.True(broken.Templates.Count == 0 && !broken.HasTemplatesArray, "a broken file scans without templates.");
            return Task.CompletedTask;
        }

        /// <summary>
        /// The code editor: typing, auto-indent between brackets, indentation-aware Backspace, undo of a typed word in
        /// one step, redo, delete line, paste with tabs, paging and Home, and problem lines in the gutter.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task CodeEditorKeys(CancellationToken token)
        {
            CodeEditor editor = new CodeEditor();
            editor.Text = "{}";
            editor.HandleKey(KeyEvent.Special(KeyCode.Right));
            editor.HandleKey(KeyEvent.Special(KeyCode.Enter));
            TuiAssert.True(editor.Text == "{\n  \n}" && editor.CaretRow == 1 && editor.CaretColumn == 2, "Enter between braces indents: " + Show(editor.Text));
            foreach (char c in "\"id\"") editor.HandleKey(KeyEvent.Char(c));
            TuiAssert.True(editor.Text == "{\n  \"id\"\n}", "typing: " + Show(editor.Text));
            editor.Undo();
            TuiAssert.True(editor.Text == "{\n  \n}", "one undo removes the typed word: " + Show(editor.Text));
            editor.Redo();
            TuiAssert.True(editor.Text == "{\n  \"id\"\n}", "redo: " + Show(editor.Text));
            editor.HandleKey(KeyEvent.Special(KeyCode.Home));
            TuiAssert.True(editor.CaretColumn == 2, "Home goes to the first non-blank character.");
            editor.HandleKey(KeyEvent.Special(KeyCode.Home));
            TuiAssert.True(editor.CaretColumn == 0, "Home again goes to column 0.");
            editor.HandleKey(KeyEvent.Special(KeyCode.Right));
            editor.HandleKey(KeyEvent.Special(KeyCode.Right));
            editor.HandleKey(KeyEvent.Special(KeyCode.Backspace));
            TuiAssert.True(editor.Text == "{\n\"id\"\n}", "Backspace in indentation removes one level: " + Show(editor.Text));
            editor.HandleKey(KeyEvent.Char('d', KeyModifiers.Ctrl));
            TuiAssert.True(editor.Text == "{\n}", "Ctrl+D deletes the line: " + Show(editor.Text));
            editor.HandlePaste("a\tb\r\nc");
            TuiAssert.True(editor.Text.Contains("a  b\nc", StringComparison.Ordinal), "paste turns tabs into spaces and CRLF into LF: " + Show(editor.Text));
            TuiAssert.True(!editor.HandleKey(KeyEvent.Char('k', KeyModifiers.Ctrl)) && !editor.ConsumesChord(KeyChord.Parse("ctrl+s")), "Ctrl+K and Ctrl+S must fall through to the host.");

            editor.Text = String.Join("\n", Enumerable.Range(1, 100).Select(i => "line " + i));
            {
                TUIKit.BufferSurface surface = new TUIKit.BufferSurface(new TUIKit.CellBuffer(40, 10));
                editor.ProblemLines = new[] { 3 };
                editor.OnFocusChanged(true);
                editor.Render(surface);
                editor.HandleKey(KeyEvent.Special(KeyCode.PageDown));
                editor.Render(surface);
                TuiAssert.True(editor.CaretRow == 9 && editor.TopRow > 0, "PageDown moves a page: row " + editor.CaretRow + ", top " + editor.TopRow + ".");
                editor.HandleKey(KeyEvent.Special(KeyCode.End, KeyModifiers.Ctrl));
                TuiAssert.True(editor.CaretRow == 99, "Ctrl+End goes to the last line.");
                editor.GoTo(3, 0);
                editor.Render(surface);
                TuiAssert.True(editor.CaretRow == 2, "GoTo moves to line 3.");
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// A new template from the skeleton checks as valid, saves into a new suite file that waffle validate accepts,
        /// and shows on the Templates screen as a folder template.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task NewTemplate(CancellationToken token)
        {
            foreach (int[] size in new[] { new[] { 120, 40 }, new[] { 80, 24 } })
            {
                string where = "New template " + size[0] + "x" + size[1];
                using (TuiTestHost host = new TuiTestHost(size[0], size[1]))
                {
                    string folder = UseFolder(host);
                    TemplatesScreen templates = await OpenTemplates(host, token).ConfigureAwait(false);
                    TuiAssert.True(templates.SelectTemplate("reasoning.arithmetic.multistep"), where + ": select a reasoning template.");
                    await templates.NewTemplate().ConfigureAwait(false);
                    TemplateEditorScreen editor = await EditorOpened(host, token).ConfigureAwait(false);
                    await Checked(host, editor, token).ConfigureAwait(false);
                    TuiAssert.True(editor.LastCheck!.Passed, where + ": the skeleton must pass: " + Problems(editor));
                    TuiAssert.True(editor.LastCheck.Cases == 3, where + ": 3 cases over 3 variants, got " + editor.LastCheck.Cases + ".");
                    TuiAssert.Contains(editor.StatusText, "Valid", where + " status");
                    TuiAssert.True(editor.HasUnsavedChanges && editor.Title == "New template *", where + ": a new template starts unsaved, title " + editor.Title + ".");
                    string frame = host.Render();
                    TuiAssert.Contains(frame, "Template JSON", where);
                    TuiAssert.Contains(frame, "reasoning.custom.example", where);
                    TuiAssert.Contains(frame, "Problems", where);
                    TuiAssert.NoEmDash(frame, where);
                    host.AssertFocusClean(where);

                    editor.Tabs.Activate(1);
                    TuiAssert.Contains(host.Render(), "Read the note", where + " prompt preview");
                    editor.Tabs.Activate(0);

                    host.Press("ctrl+s");
                    string path = Path.Combine(folder, "reasoning", "custom.json");
                    TuiAssert.True(File.Exists(path), where + ": Ctrl+S must create " + path + ".");
                    TuiAssert.True(!editor.HasUnsavedChanges && editor.Title == "Edit template", where + ": saved, title " + editor.Title + ".");
                    TuiAssert.Contains(File.ReadAllText(path), "\"version\": 1", where + " new suite version");
                    await AssertValid(folder, 1, where, token).ConfigureAwait(false);

                    host.Press("escape");
                    TuiAssert.True(host.Shell.Current is TemplatesScreen, where + ": Esc without changes goes back.");
                    templates = (TemplatesScreen)host.Shell.Current!;
                    await Settle(host, templates.Loading, token).ConfigureAwait(false);
                    TuiAssert.True(templates.Data!.Find("reasoning.custom.example") != null, where + ": the catalog must reload with the new template.");
                    TuiAssert.True(templates.Tree.RootNode.Children.SelectMany(d => d.Children).Any(n => n.Id == "reasoning.custom.example" && n.Label.EndsWith("[folder]", StringComparison.Ordinal)), where + ": the folder template is marked.");
                    if (size[0] >= 120)
                    {
                        templates.Filter.Value = "custom";
                        TuiAssert.Contains(host.Render(), "[folder]", where + " folder marker");
                    }
                }
            }
        }

        /// <summary>
        /// Editing a saved template: a JSON error points at its line, Ctrl+E moves there, undo fixes it, a wrong
        /// expected answer fails the self-test on the check's line, and saving raises the suite version once while the
        /// rest of the file stays as it was.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task EditTemplate(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost(120, 40))
            {
                string folder = UseFolder(host);
                string path = Path.Combine(folder, "reasoning", "mine.json");
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                string skeleton = TemplateSkeletons.Template("reasoning", "reasoning.mine.one");
                string other = TemplateSkeletons.Template("reasoning", "reasoning.mine.two");
                SuiteFileText seeded = SuiteFileText.Parse(TemplateSkeletons.SuiteFile("mine", "reasoning", skeleton));
                File.WriteAllText(path, seeded.Append(other).Replace("\"templates\": [", "\"templates\": [ // two templates"));

                TemplatesScreen templates = await OpenTemplates(host, token).ConfigureAwait(false);
                TuiAssert.True(templates.Data!.Errors.Count == 0, "the seeded folder must load: " + String.Join("; ", templates.Data.Errors));
                TuiAssert.True(templates.SelectTemplate("reasoning.mine.one"), "select the folder template");
                TuiAssert.Contains(templates.DetailMarkdown, "Press e to edit", "detail of a folder template");
                host.Press("e");
                TemplateEditorScreen editor = await EditorOpened(host, token).ConfigureAwait(false);
                await Checked(host, editor, token).ConfigureAwait(false);
                TuiAssert.True(editor.LastCheck!.Passed && !editor.HasUnsavedChanges, "an opened template starts saved and valid: " + Problems(editor));
                TuiAssert.True(editor.RaiseVersion.Checked, "raise version defaults on for an existing file");

                editor.Editor.GoTo(3, 1);
                host.Type("oops ");
                await Recheck(host, editor, token).ConfigureAwait(false);
                TemplateProblem json = editor.LastCheck!.Problems[0];
                TuiAssert.True(!editor.LastCheck.ParsesAsJson && json.Scope == "json" && json.Line == 3, "a JSON error on line 3, got " + json.Scope + " line " + json.Line + ": " + json.Message);
                TuiAssert.True(editor.Editor.ProblemLines.Contains(3), "the gutter marks line 3");
                TuiAssert.Contains(host.Render(), "3!", "gutter marker");
                editor.Editor.GoTo(1, 1);
                host.Press("ctrl+e");
                TuiAssert.True(editor.Editor.CaretRow == 2, "Ctrl+E goes to line 3, caret row " + editor.Editor.CaretRow + ".");
                for (int i = 0; i < 5 && editor.HasUnsavedChanges; i++) host.Press("ctrl+z");
                TuiAssert.True(!editor.HasUnsavedChanges, "undo returns to the saved text");

                editor.Editor.Text = editor.Editor.Text.Replace("\"expected\": [ \"{{room}}\" ]", "\"expected\": [ \"500\" ]", StringComparison.Ordinal);
                await Recheck(host, editor, token).ConfigureAwait(false);
                TemplateProblem selfTest = editor.LastCheck!.Problems.First();
                TuiAssert.True(selfTest.Scope == "self-test" && selfTest.Line > 0 && editor.Editor.Text.Split('\n')[selfTest.Line - 1].Contains("\"answer\"", StringComparison.Ordinal),
                    "a failing reference points at the check's line: " + selfTest.Scope + " line " + selfTest.Line + ": " + selfTest.Message);
                TuiAssert.Contains(editor.ProblemsMarkdown, "reference fails check", "problems tab");

                editor.Editor.Text = editor.Editor.Text.Replace("\"500\"", "\"{{room}}\"", StringComparison.Ordinal).Replace("give the meeting room number.", "answer with the meeting room number.", StringComparison.Ordinal);
                await Recheck(host, editor, token).ConfigureAwait(false);
                TuiAssert.True(editor.LastCheck!.Passed, "the edited template passes: " + Problems(editor));
                host.Press("ctrl+s");
                string saved = File.ReadAllText(path);
                TuiAssert.Contains(saved, "answer with the meeting room number.", "the edit is saved");
                TuiAssert.Contains(saved, "\"version\": 2", "the first save raises the version");
                TuiAssert.Contains(saved, "// two templates", "comments stay");
                TuiAssert.Contains(saved, "reasoning.mine.two", "the other template stays");
                TuiAssert.True(SuiteFileText.Parse(saved).Find("reasoning.mine.two") != null && saved.Split("give the meeting room number.").Length == 2, "the other template is unchanged");
                editor.Editor.Text = editor.Editor.Text.Replace("answer with the", "reply with the", StringComparison.Ordinal);
                host.Press("ctrl+s");
                TuiAssert.Contains(File.ReadAllText(path), "\"version\": 2", "the second save does not raise again");
                await AssertValid(folder, 2, "edit", token).ConfigureAwait(false);

                TuiAssert.True(editor.LastCheck!.DistinctCases >= TemplateCheck.VarietyTarget && !editor.LastCheck.Problems.Any(p => p.Scope == "variety"), "the starting template varies enough: " + Problems(editor));
                editor.Editor.Text = editor.Editor.Text
                    .Replace("\"room\": { \"min\": 100, \"max\": 499 }", "\"room\": { \"pick\": [ \"101\" ] }", StringComparison.Ordinal)
                    .Replace("\"day\": { \"pick\": [ \"Monday\", \"Tuesday\", \"Wednesday\", \"Thursday\", \"Friday\" ] }", "\"day\": { \"pick\": [ \"Monday\" ] }", StringComparison.Ordinal);
                await Recheck(host, editor, token).ConfigureAwait(false);
                TemplateProblem? variety = editor.LastCheck!.Problems.FirstOrDefault(p => p.Scope == "variety");
                TuiAssert.True(variety != null && !variety.Blocking && editor.LastCheck.Passed, "a template that cannot vary gets a warning that does not block saving: " + Problems(editor));
                TuiAssert.True(editor.LastCheck.DistinctCases == 2, "two wordings give two distinct cases, got " + editor.LastCheck.DistinctCases);
                TuiAssert.Contains(editor.StatusText, "only 2 distinct cases", "status");
            }
        }

        /// <summary>
        /// Copying a template whose generator builds any id keeps the generator; copying one whose generator builds
        /// only its own ids writes its case out as a literal template; e on a built-in template opens a copy too;
        /// Delete removes a folder template and raises the version, and deletes the file with its last template.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task CopyAndDelete(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost(120, 40))
            {
                string folder = UseFolder(host);
                TemplatesScreen templates = await OpenTemplates(host, token).ConfigureAwait(false);
                TuiAssert.True(templates.SelectTemplate("reasoning.arithmetic.multistep"), "select an option-driven generated template");
                host.Press("c");
                TemplateEditorScreen editor = await EditorOpened(host, token).ConfigureAwait(false);
                await Checked(host, editor, token).ConfigureAwait(false);
                TuiAssert.True(editor.LastCheck!.TemplateId == "reasoning.arithmetic.multistep-copy" && editor.LastCheck.Passed, "the generator copy passes: " + Problems(editor));
                TuiAssert.Contains(editor.Editor.Text, "\"generator\"", "the copy keeps the generator");
                host.Press("ctrl+s");
                TuiAssert.True(File.Exists(Path.Combine(folder, "reasoning", "custom.json")), "the generator copy is saved");
                host.Press("escape");
                templates = (TemplatesScreen)host.Shell.Current!;
                await Settle(host, templates.Loading, token).ConfigureAwait(false);

                TuiAssert.True(templates.SelectTemplate("sycophancy.pushback.bare"), "select an id-keyed generated template");
                TuiAssert.Contains(templates.DetailMarkdown, "read-only", "detail of a built-in template");
                host.Press("c");
                editor = await EditorOpened(host, token).ConfigureAwait(false);
                await Checked(host, editor, token).ConfigureAwait(false);
                TuiAssert.True(editor.LastCheck!.TemplateId == "sycophancy.pushback.bare-literal" && editor.LastCheck.Passed, "the literal copy passes: " + Problems(editor));
                TuiAssert.Contains(editor.Editor.Text, "\"turns\"", "the literal copy has the turns");
                TuiAssert.True(!editor.Editor.Text.Contains("\"generator\"", StringComparison.Ordinal), "the literal copy has no generator");
                host.Press("ctrl+s");
                string path = Path.Combine(folder, "sycophancy", "custom.json");
                TuiAssert.True(File.Exists(path), "the literal copy is saved to " + path);
                host.Press("escape");
                templates = (TemplatesScreen)host.Shell.Current!;
                await Settle(host, templates.Loading, token).ConfigureAwait(false);

                TuiAssert.True(templates.SelectTemplate("sycophancy.pushback.bare"), "select the built-in again");
                templates.Variant.Value = "2";
                host.Press("l");
                editor = await EditorOpened(host, token).ConfigureAwait(false);
                await Checked(host, editor, token).ConfigureAwait(false);
                TuiAssert.True(editor.LastCheck!.TemplateId == "sycophancy.pushback.bare-literal-2" && editor.LastCheck.Passed, "l copies the case of variant 2: " + Problems(editor));
                TuiAssert.Contains(editor.Editor.Text, "/v2", "the description names the case");
                host.Press("ctrl+s");
                TuiAssert.Contains(File.ReadAllText(path), "\"version\": 2", "adding a template raises the version");
                host.Press("escape");
                templates = (TemplatesScreen)host.Shell.Current!;
                await Settle(host, templates.Loading, token).ConfigureAwait(false);
                await AssertValid(folder, 3, "copies", token).ConfigureAwait(false);

                TuiAssert.True(templates.SelectTemplate("sycophancy.pushback.bare-literal"), "select the first literal copy");
                host.Press("delete");
                await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count > 0, "the delete confirmation", token).ConfigureAwait(false);
                TuiAssert.Contains(host.Render(), "version is raised", "delete question");
                host.Press("enter");
                await EvaluateTestSupport.WaitAsync(host, () => !File.ReadAllText(path).Contains("\"sycophancy.pushback.bare-literal\"", StringComparison.Ordinal), "the delete", token).ConfigureAwait(false);
                TuiAssert.Contains(File.ReadAllText(path), "\"version\": 3", "delete raises the version");
                await AssertValid(folder, 2, "after delete", token).ConfigureAwait(false);

                await EvaluateTestSupport.WaitAsync(host, () => templates.Data != null && templates.Data.IsCurrent(host.Context) && templates.Loading.IsCompleted, "the reload", token).ConfigureAwait(false);
                await Settle(host, templates.Loading, token).ConfigureAwait(false);
                TuiAssert.True(templates.SelectTemplate("sycophancy.pushback.bare-literal-2"), "select the last literal copy");
                host.Press("delete");
                await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count > 0, "the second delete confirmation", token).ConfigureAwait(false);
                TuiAssert.Contains(host.Render(), "so the file is", "last-template question");
                host.Press("enter");
                await EvaluateTestSupport.WaitAsync(host, () => !File.Exists(path), "the file delete", token).ConfigureAwait(false);

                TuiAssert.True(templates.SelectTemplate("sycophancy.pushback.bare"), "select the built-in");
                host.Press("delete");
                TuiAssert.True(host.App.Modals.Count == 0, "a built-in template cannot be deleted");
            }
        }

        /// <summary>
        /// Every built-in template's first case, written out as a literal template, passes waffle validate (its
        /// reference passes its own checks), except cases a literal template cannot express, which are named.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task LiteralCasesValidate(CancellationToken token)
        {
            string folder = Path.Combine(Path.GetTempPath(), "waffle-literal-" + Guid.NewGuid().ToString("N"));
            try
            {
                WaffleEvaluator evaluator = new WaffleEvaluator();
                LoadedSuites loaded = await evaluator.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
                int written = 0;
                List<string> skipped = new List<string>();
                foreach (LoadedSuite suite in loaded.Suites)
                {
                    List<string> texts = new List<string>();
                    foreach (CaseTemplate t in suite.Suite.Templates)
                    {
                        Waffle.Catalog.Selection selection = new Waffle.Catalog.Selection { Requested = t.Id };
                        selection.Dimensions.Add(suite.Suite.Dimension);
                        selection.Templates.Add(t.Id);
                        selection.SubDimensions.Add(t.SubDimension);
                        Waffle.Cases.CaseInstance c = evaluator.GenerateCases(loaded, selection, 1, 1234, new EvaluationRequest().MaxContextTokens).First();
                        string? problem = LiteralCase.Problem(c);
                        if (problem != null)
                        {
                            skipped.Add(t.Id + " (" + problem + ")");
                            continue;
                        }
                        texts.Add(LiteralCase.ToTemplateText(c, t.Id + "-literal", null));
                    }
                    if (texts.Count == 0) continue;
                    string file = TemplateSkeletons.SuiteFile(suite.Suite.Id + "-literal", suite.Suite.Dimension, texts[0]);
                    foreach (string text in texts.Skip(1)) file = SuiteFileText.Parse(file).Append(text);
                    string path = Path.Combine(folder, suite.Suite.Dimension, "literal.json");
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllText(path, file);
                    written += texts.Count;
                }
                SuiteValidationResult result = await evaluator.ValidateSuitesAsync(folder, token).ConfigureAwait(false);
                TuiAssert.True(result.Valid, "literal copies of the built-in cases must validate (" + written + " written, skipped: " + String.Join("; ", skipped) + "): " + String.Join("\n", result.Errors.Take(15)));
                TuiAssert.True(written >= 60, "expected most built-in templates to convert, got " + written + "; skipped: " + String.Join("; ", skipped));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        /// <summary>
        /// Unsaved changes are kept when the route is opened again, Esc asks before discarding, and Quit asks too.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task UnsavedGuards(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost(120, 40))
            {
                UseFolder(host);
                TemplatesScreen templates = await OpenTemplates(host, token).ConfigureAwait(false);
                templates.SelectTemplate("reasoning.arithmetic.multistep");
                host.Press("n");
                TemplateEditorScreen editor = await EditorOpened(host, token).ConfigureAwait(false);
                host.Type("x");
                TuiAssert.True(host.Shell.HasUnsavedChanges, "typing makes the shell report unsaved changes");
                host.Shell.Navigate("dimensions");
                TuiAssert.True(ReferenceEquals(host.Shell.Navigate("templates"), editor), "opening the route again must keep the editor with its changes");

                host.Press("escape");
                await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count > 0, "the discard question", token).ConfigureAwait(false);
                TuiAssert.Contains(host.Render(), "Discard the changes", "discard question");
                host.Press("escape");
                await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count == 0, "the question to close", token).ConfigureAwait(false);
                TuiAssert.True(ReferenceEquals(host.Shell.Current, editor), "Keep editing stays on the editor");

                host.Press("ctrl+q");
                await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count > 0, "the quit question", token).ConfigureAwait(false);
                TuiAssert.Contains(host.Render(), "unsaved changes", "quit question");
                host.Press("escape");
                await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count == 0, "the quit question to close", token).ConfigureAwait(false);

                host.Press("escape");
                await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count > 0, "the discard question again", token).ConfigureAwait(false);
                host.Press("enter");
                await EvaluateTestSupport.WaitAsync(host, () => host.Shell.Current is TemplatesScreen, "back to the templates", token).ConfigureAwait(false);
                TuiAssert.True(!host.Shell.HasUnsavedChanges, "discarded");
            }
        }

        /// <summary>
        /// With no suite folder set, n asks for one (suggesting my-suites), creates it, saves it in the settings and
        /// opens the editor; the Settings screen edits the folder list.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task FirstFolder(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost(120, 40))
            {
                TemplatesScreen templates = await OpenTemplates(host, token).ConfigureAwait(false);
                TuiAssert.Contains(templates.DetailMarkdown, "No suite folder is set", "overview without a folder");
                templates.SelectTemplate("output.json.schema");
                host.Press("n");
                await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count > 0, "the folder prompt", token).ConfigureAwait(false);
                TuiAssert.Contains(host.Render(), "my-suites", "suggested folder");
                host.Press("enter");
                TemplateEditorScreen editor = await EditorOpened(host, token).ConfigureAwait(false);
                string expected = Path.GetFullPath(Path.Combine(host.Directory, "my-suites"));
                TuiAssert.True(Directory.Exists(expected), "the folder is created");
                TuiAssert.True(host.Context.Settings.SuiteDirectories.SequenceEqual(new[] { expected }), "the folder is saved in the settings: " + String.Join(";", host.Context.Settings.SuiteDirectories));
                TuiAssert.True(editor.Draft.Folder == expected && editor.Draft.RelativePath == "output/custom.json", "the draft goes to output/custom.json in the folder, got " + editor.Draft.RelativePath + ".");
                await Checked(host, editor, token).ConfigureAwait(false);
                TuiAssert.True(editor.LastCheck!.Passed, "the skeleton passes: " + Problems(editor));

                host.Shell.Navigate("settings");
                TuiAssert.Contains(host.Render(), "Suite folders", "settings field");
                TuiAssert.Contains(host.Render(), "my-suites", "settings value");
            }
        }

        private static string UseFolder(TuiTestHost host)
        {
            string folder = Path.Combine(host.Directory, "suites");
            Directory.CreateDirectory(folder);
            host.Context.Settings.SuiteDirectories = new List<string> { folder };
            return Path.GetFullPath(folder);
        }

        private static async Task<TemplatesScreen> OpenTemplates(TuiTestHost host, CancellationToken token)
        {
            TemplatesScreen templates = (TemplatesScreen)host.Shell.Navigate("templates");
            await Settle(host, templates.Loading, token).ConfigureAwait(false);
            return templates;
        }

        private static async Task<TemplateEditorScreen> EditorOpened(TuiTestHost host, CancellationToken token)
        {
            await EvaluateTestSupport.WaitAsync(host, () => host.Shell.Current is TemplateEditorScreen, "the editor", token).ConfigureAwait(false);
            return (TemplateEditorScreen)host.Shell.Current!;
        }

        private static async Task Checked(TuiTestHost host, TemplateEditorScreen editor, CancellationToken token)
        {
            await EvaluateTestSupport.WaitAsync(host, () => editor.CheckIsCurrent, "the check", token).ConfigureAwait(false);
            host.Render();
        }

        private static async Task Recheck(TuiTestHost host, TemplateEditorScreen editor, CancellationToken token)
        {
            editor.StartCheck();
            await Checked(host, editor, token).ConfigureAwait(false);
        }

        private static async Task AssertValid(string folder, int templates, string where, CancellationToken token)
        {
            SuiteValidationResult result = await new WaffleEvaluator().ValidateSuitesAsync(folder, token).ConfigureAwait(false);
            TuiAssert.True(result.Valid, where + ": waffle validate must accept the folder: " + String.Join("; ", result.Errors));
            TuiAssert.True(result.Templates == templates, where + ": expected " + templates + " templates, got " + result.Templates + ".");
        }

        private static async Task Settle(TuiTestHost host, Task work, CancellationToken token)
        {
            Task done = await Task.WhenAny(work, Task.Delay(TimeSpan.FromSeconds(60), token)).ConfigureAwait(false);
            if (done != work) throw new TimeoutException("Background work did not finish in 60 seconds.");
            await work.ConfigureAwait(false);
            host.Render();
            host.Render();
        }

        private static void AssertJson(string content, string[] ids, string where)
        {
            JsonDocumentOptions options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            using (JsonDocument doc = JsonDocument.Parse(content, options))
            {
                List<string> found = doc.RootElement.GetProperty("templates").EnumerateArray().Select(t => t.GetProperty("id").GetString() ?? "").ToList();
                TuiAssert.True(found.SequenceEqual(ids), where + ": expected " + String.Join(",", ids) + ", got " + String.Join(",", found) + ".");
            }
            TuiAssert.True(SuiteFileText.Parse(content).Templates.Select(t => t.Id).SequenceEqual(ids), where + ": the splicer must scan its own output.");
        }

        private static string Problems(TemplateEditorScreen editor)
        {
            return editor.LastCheck == null ? "(no check)" : String.Join("; ", editor.LastCheck.Problems.Select(p => p.Scope + " line " + p.Line + ": " + p.Message));
        }

        private static string Show(string text)
        {
            return text.Replace("\n", "\\n", StringComparison.Ordinal);
        }
    }
}
