namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit;
    using TUIKit.Input;
    using TUIKit.Layout;
    using TUIKit.Modals;
    using TUIKit.Widgets;
    using Waffle.Cli.Commands;
    using Waffle.Cli.Tui.Catalog;
    using Waffle.Cli.Tui.Editor;
    using Waffle.Cli.Tui.Widgets;

    /// <summary>
    /// Edits one template of a suite folder as JSON. Every pause in typing checks the template the way
    /// <c>waffle validate</c> does (structure, generation and a self-test of its reference over three variants) and
    /// refreshes the case preview. Saving writes only this template into its suite file, keeping the rest of the file
    /// as it was, and can raise the suite version.
    /// </summary>
    public class TemplateEditorScreen : ITuiScreen, IScreenKeys, IScreenShortcuts, IUnsavedChanges
    {
        /// <summary>
        /// Milliseconds of no typing before the template is checked.
        /// </summary>
        public const int CheckDelayMs = 500;

        private static readonly KeyChord _Save = KeyChord.Parse("ctrl+s");
        private static readonly KeyChord _Check = KeyChord.Parse("ctrl+r");
        private static readonly KeyChord _NextProblem = KeyChord.Parse("ctrl+e");

        private readonly WaffleTuiShell _Shell;
        private readonly TemplateDraft _Draft;
        private readonly bool _IsNew;
        private readonly string _InitialText;
        private readonly CodeEditor _Editor;
        private readonly LinesView _Status;
        private readonly TextField _Seed;
        private readonly TextField _Variant;
        private readonly Checkbox _RaiseVersion;
        private readonly Form _Form;
        private readonly ButtonRow _Buttons;
        private readonly TabView _Tabs;
        private readonly MarkdownView _Problems;
        private readonly MarkdownView _Prompt;
        private readonly MarkdownView _Tools;
        private readonly MarkdownView _Checks;
        private readonly MarkdownView _Reference;
        private readonly MarkdownView _Format;
        private readonly FramedStack _Root;
        private string _SavedText;
        private string? _FileWhenRead;
        private bool _VersionRaised = false;
        private int _Pending = 0;
        private int _Generation = 0;
        private int _ProblemCursor = -1;
        private TemplateCheck? _LastCheck = null;
        private string? _CheckedText = null;

        /// <summary>
        /// Screen title.
        /// </summary>
        public string Title
        {
            get { return (_IsNew && _Draft.SavedId == null ? "New template" : "Edit template") + (HasUnsavedChanges ? " *" : ""); }
        }

        /// <summary>
        /// Root widget.
        /// </summary>
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// The draft: suite folder, file and saved id.
        /// </summary>
        public TemplateDraft Draft
        {
            get { return _Draft; }
        }

        /// <summary>
        /// The editor.
        /// </summary>
        public CodeEditor Editor
        {
            get { return _Editor; }
        }

        /// <summary>
        /// The seed field.
        /// </summary>
        public TextField Seed
        {
            get { return _Seed; }
        }

        /// <summary>
        /// The variant field.
        /// </summary>
        public TextField Variant
        {
            get { return _Variant; }
        }

        /// <summary>
        /// The raise-version checkbox.
        /// </summary>
        public Checkbox RaiseVersion
        {
            get { return _RaiseVersion; }
        }

        /// <summary>
        /// The detail tabs: Problems, Prompt, Tools, Checks, Reference, Format.
        /// </summary>
        public TabView Tabs
        {
            get { return _Tabs; }
        }

        /// <summary>
        /// The last finished check, or null.
        /// </summary>
        public TemplateCheck? LastCheck
        {
            get { return _LastCheck; }
        }

        /// <summary>
        /// True when the last finished check was of the text in the editor now.
        /// </summary>
        public bool CheckIsCurrent
        {
            get { return _LastCheck != null && String.Equals(_CheckedText, _Editor.Text, StringComparison.Ordinal); }
        }

        /// <summary>
        /// The check in progress, or the last one.
        /// </summary>
        public Task Checking { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// The last save, or a completed task.
        /// </summary>
        public Task Saving { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// The status lines as plain text.
        /// </summary>
        public string StatusText
        {
            get { return _Status.PlainText(); }
        }

        /// <summary>
        /// The Markdown of the Problems tab.
        /// </summary>
        public string ProblemsMarkdown
        {
            get { return _Problems.Markdown; }
        }

        /// <summary>
        /// True when the text differs from the last saved text.
        /// </summary>
        public bool HasUnsavedChanges
        {
            get { return !String.Equals(_Editor.Text, _SavedText, StringComparison.Ordinal); }
        }

        /// <summary>
        /// Instantiate the screen.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="draft">Where the template lives. Not null.</param>
        /// <param name="text">Template text to start from. Not null.</param>
        /// <param name="isNew">True when the template is not in the file yet (new or copied), so it starts unsaved.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public TemplateEditorScreen(WaffleTuiShell shell, TemplateDraft draft, string text, bool isNew)
        {
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(draft);
            ArgumentNullException.ThrowIfNull(text);
            _Shell = shell;
            _Draft = draft;
            _IsNew = isNew;
            _InitialText = text;
            _FileWhenRead = ReadFileOrNull();

            _Editor = new CodeEditor { Text = text };
            _Editor.ApplyTheme(shell.App.Theme);
            _Editor.ExtraHints.Add(KeyHint.For("ctrl+s", "Save"));
            _Editor.ExtraHints.Add(KeyHint.For("ctrl+e", "Next problem"));
            _Editor.TextChanged += (s, e) => OnEdited();
            _SavedText = isNew ? "" : text;

            _Status = new LinesView();
            _Seed = new TextField { Value = TemplatesScreen.DefaultSeed.ToString(CultureInfo.InvariantCulture), UseLineEditingKeys = true };
            _Variant = new TextField { Value = "0", UseLineEditingKeys = true };
            _Seed.ValueChanged += (s, e) => ScheduleCheck();
            _Variant.ValueChanged += (s, e) => ScheduleCheck();
            _RaiseVersion = new Checkbox("Raise on save", draft.FileExists);
            _Form = new Form { LabelPlacement = FormLabelPlacement.Left, LabelWidth = 11, ShowFieldErrors = false, ShowButtons = false, WrapFocus = false };
            _Form.Add("Seed", _Seed, null);
            _Form.Add("Variant", _Variant, null);
            _Form.Add("Version", _RaiseVersion, null);
            _Buttons = new ButtonRow();
            _Buttons.Add("Save", Save);
            _Buttons.Add("Check", () => StartCheck());
            _Buttons.Add("Revert", Revert);

            _Problems = Markdown("Checking...");
            _Prompt = Markdown("No preview yet.");
            _Tools = Markdown("No preview yet.");
            _Checks = Markdown("No preview yet.");
            _Reference = Markdown("No preview yet.");
            _Format = Markdown(FormatGuide.Markdown);
            _Tabs = new TabView { StripFocusStop = true, ForwardKeys = true };
            _Tabs.Add("Problems", _Problems);
            _Tabs.Add("Prompt", _Prompt);
            _Tabs.Add("Tools", _Tools);
            _Tabs.Add("Checks", _Checks);
            _Tabs.Add("Reference", _Reference);
            _Tabs.Add("Format", _Format);

            FramedStack left = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(_Editor), StackSize.Weighted(1, 6), "Template JSON");
            FramedStack right = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(_Status), StackSize.Fixed(3), "Check")
                .Add(Pad.Of(_Form), StackSize.Fixed(Math.Max(3, _Form.ContentHeight)), "Preview and save")
                .Add(Pad.Of(_Buttons), StackSize.Fixed(1), null)
                .Add(Pad.Of(_Tabs), StackSize.Weighted(1, 4), "Details");
            _Root = new FramedStack(SplitOrientation.Horizontal) { ShowFrames = false }
                .Add(Pad.Of(left), StackSize.Weighted(3, 40), null)
                .Add(Pad.Of(right), StackSize.Weighted(2, 30), null);
            left.Focus(Pad.Of(_Editor));
            _Root.Focus(Pad.Of(left));
            UpdateStatus(Text.From("Checking...").Dim());
        }

        /// <summary>
        /// Check the template when the screen is first shown.
        /// </summary>
        public void OnShown()
        {
            if (_LastCheck == null && Checking.IsCompleted) StartCheck();
        }

        /// <summary>
        /// Ask before leaving with unsaved changes.
        /// </summary>
        /// <returns>True when handled (the question is open).</returns>
        public bool OnBack()
        {
            if (!HasUnsavedChanges) return false;
            _ = _Shell.ConfirmAsync("Discard the changes to " + (CurrentId() ?? "this template") + "?", "Discard", "Keep editing").ContinueWith(t =>
            {
                if (t.Status == TaskStatus.RanToCompletion && t.Result)
                {
                    _Shell.Post(() =>
                    {
                        _SavedText = _Editor.Text;
                        _Shell.Back();
                    });
                }
            }, TaskScheduler.Default);
            return true;
        }

        /// <summary>
        /// Ctrl+S saves, Ctrl+R checks now, Ctrl+E moves to the next problem, from any pane of the screen.
        /// </summary>
        /// <param name="key">Key.</param>
        /// <returns>True when handled.</returns>
        public bool HandleShortcut(KeyEvent key)
        {
            KeyChord chord = KeyChord.FromKeyEvent(key);
            if (chord.Equals(_Save))
            {
                Save();
                return true;
            }
            if (chord.Equals(_Check))
            {
                StartCheck();
                return true;
            }
            if (chord.Equals(_NextProblem))
            {
                NextProblem();
                return true;
            }
            return false;
        }

        /// <summary>
        /// Keys of this screen, for the help overlay.
        /// </summary>
        /// <returns>Key and description pairs.</returns>
        public List<KeyValuePair<string, string>> ScreenKeys()
        {
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("Ctrl+S", "Save the template into its suite file"),
                new KeyValuePair<string, string>("Ctrl+R", "Check now (also runs after every pause in typing)"),
                new KeyValuePair<string, string>("Ctrl+E", "Move to the next problem's line"),
                new KeyValuePair<string, string>("Ctrl+Z, Ctrl+Y", "Undo, redo"),
                new KeyValuePair<string, string>("Ctrl+D", "Delete the line"),
                new KeyValuePair<string, string>("PgUp, PgDn, Ctrl+Home, Ctrl+End", "Move by page, to the start or end"),
                new KeyValuePair<string, string>("Tab", "Editor, preview settings, buttons, detail tabs"),
                new KeyValuePair<string, string>("Esc", "Back (asks first when there are unsaved changes)")
            };
        }

        /// <summary>
        /// Check the template now, in the background. The result replaces the last one unless a newer check started.
        /// </summary>
        /// <returns>True when the check started.</returns>
        public bool StartCheck()
        {
            int seed;
            if (!Int32.TryParse(_Seed.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out seed))
            {
                UpdateStatus(Text.From("The seed must be a whole number.").Red());
                return false;
            }
            int variant;
            if (!Int32.TryParse(_Variant.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out variant) || variant < 0 || variant > 49)
            {
                UpdateStatus(Text.From("The variant must be a whole number from 0 to 49.").Red());
                return false;
            }
            int generation = ++_Generation;
            string text = _Editor.Text;
            string? file = ReadFileOrNull();
            WaffleEvaluator evaluator = _Shell.Context.Evaluator;
            List<string> folders = _Shell.Context.SuiteFolders;
            UpdateStatus(Text.From("Checking...").Dim());
            Checking = Task.Run(async () =>
            {
                TemplateCheck check;
                try
                {
                    check = await TemplateCheck.RunAsync(evaluator, folders, _Draft, text, file, seed, variant, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception e) when (!(e is OperationCanceledException))
                {
                    // The check reads files and runs generators on half-typed text; show any failure instead of losing it.
                    check = new TemplateCheck();
                    check.Problems.Add(new TemplateProblem { Scope = "template", Message = "The check failed: " + e.Message });
                }
                _Shell.Post(() =>
                {
                    if (generation == _Generation) Show(check, text);
                });
            });
            return true;
        }

        /// <summary>
        /// Save the template into its suite file. The text must be one JSON object; other problems are allowed (the
        /// file is saved, and a run reports them until they are fixed). Asks first when the file changed on disk.
        /// </summary>
        public void Save()
        {
            string text = _Editor.Text;
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Object) throw new JsonException("A template is one JSON object.");
                }
            }
            catch (JsonException e)
            {
                _Shell.Notify("Not saved: the text is not one JSON object (" + TemplateCheck.JsonMessage(e) + ").", NotificationSeverity.Error);
                return;
            }
            string? disk;
            try
            {
                disk = _Draft.ReadFile();
            }
            catch (IOException e)
            {
                _Shell.Notify("Not saved: " + e.Message, NotificationSeverity.Error);
                return;
            }
            if (!String.Equals(disk, _FileWhenRead, StringComparison.Ordinal))
            {
                Saving = _Shell.ConfirmAsync(_Draft.RelativePath + " changed on disk since it was opened. Save this template into it anyway? The other changes are kept.", "Save", "Cancel").ContinueWith(t =>
                {
                    if (t.Status == TaskStatus.RanToCompletion && t.Result) _Shell.Post(() => Write(text, _Draft.ReadFile()));
                }, TaskScheduler.Default);
                return;
            }
            Write(text, disk);
        }

        /// <summary>
        /// Go back to the saved text (or the starting text of a template that was never saved).
        /// </summary>
        public void Revert()
        {
            if (!HasUnsavedChanges) return;
            _ = _Shell.ConfirmAsync("Revert to the saved template? The changes are lost.", "Revert", "Keep editing").ContinueWith(t =>
            {
                if (t.Status == TaskStatus.RanToCompletion && t.Result)
                    _Shell.Post(() => _Editor.Text = _SavedText.Length > 0 ? _SavedText : _InitialText);
            }, TaskScheduler.Default);
        }

        /// <summary>
        /// Move the caret to the next problem that has a line.
        /// </summary>
        /// <returns>True when there was one.</returns>
        public bool NextProblem()
        {
            List<TemplateProblem> withLines = (_LastCheck?.Problems ?? new List<TemplateProblem>()).Where(p => p.Line > 0).ToList();
            if (withLines.Count == 0)
            {
                _Shell.Notify("No problem points at a line.", NotificationSeverity.Info);
                return false;
            }
            _ProblemCursor = (_ProblemCursor + 1) % withLines.Count;
            TemplateProblem problem = withLines[_ProblemCursor];
            _Editor.GoTo(problem.Line, problem.Column);
            _Tabs.Activate(0);
            UpdateStatus(null, Text.From("Line " + problem.Line.ToString(CultureInfo.InvariantCulture) + ": " + TuiText.Plain(problem.Message)).Red());
            _Shell.App.RequestRender();
            return true;
        }

        private void Write(string text, string? disk)
        {
            string content = _Draft.Compose(disk, text);
            string note = "";
            if (disk != null && _RaiseVersion.Checked && !_VersionRaised)
            {
                SuiteFileText file = SuiteFileText.Parse(content);
                if (file.Version.HasValue)
                {
                    content = file.WithVersion(file.Version.Value + 1);
                    _VersionRaised = true;
                    note = ", suite version " + (file.Version.Value + 1).ToString(CultureInfo.InvariantCulture);
                }
            }
            try
            {
                string full = _Draft.FullPath;
                string? dir = Path.GetDirectoryName(full);
                if (!String.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                SafeFile.WriteText(full, content);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _Shell.Notify("Not saved: " + e.Message, NotificationSeverity.Error);
                return;
            }
            _Draft.SavedId = SuiteFileText.IdOf(text) ?? _Draft.SavedId;
            _SavedText = text;
            _FileWhenRead = content;
            CatalogData.Invalidate(_Shell.Context);
            bool clean = _LastCheck != null && _LastCheck.Passed && String.Equals(_CheckedText, text, StringComparison.Ordinal);
            string where = Path.GetFileName(_Draft.Folder) + "/" + _Draft.RelativePath;
            if (clean) _Shell.Notify("Saved " + (_Draft.SavedId ?? "the template") + " to " + where + note + ".", NotificationSeverity.Success);
            else _Shell.Notify("Saved to " + where + note + ". It has problems: runs that include it fail until they are fixed.", NotificationSeverity.Warning);
            _Shell.UpdateHeader();
            StartCheck();
        }

        private void Show(TemplateCheck check, string text)
        {
            _LastCheck = check;
            _CheckedText = text;
            _ProblemCursor = -1;
            _Editor.ProblemLines = check.ProblemLines;
            List<TemplateProblem> blocking = check.Problems.Where(p => p.Blocking).ToList();
            List<TemplateProblem> other = check.Problems.Where(p => !p.Blocking).ToList();
            StyledText result;
            if (check.Passed && other.Count == 0)
                result = Text.From("Valid").Green().Bold().Append(Text.From(": " + Num(check.Cases) + " cases pass").Dim());
            else if (check.Passed && other.Any(p => p.Scope == "variety"))
                result = Text.From("Valid").Green().Bold().Append(Text.From("; only " + Num(check.DistinctCases) + " distinct cases").Yellow());
            else if (check.Passed)
                result = Text.From("Valid").Green().Bold().Append(Text.From("; " + Num(other.Count) + " problems in other files").Yellow());
            else
                result = Text.From(Num(blocking.Count) + (blocking.Count == 1 ? " problem" : " problems")).Red().Bold().Append(Text.From(blocking.Any(p => p.Line > 0) ? ": Ctrl+E goes to it" : ": see Problems").Dim());
            UpdateStatus(result);
            _Problems.Markdown = ProblemsText(check);
            CasePreview? preview = check.Preview;
            string waiting = "Fix the problems to see the preview.";
            _Prompt.Markdown = preview != null ? preview.PromptMarkdown() : waiting;
            _Tools.Markdown = preview != null ? preview.ToolsMarkdown() : waiting;
            _Checks.Markdown = preview != null ? preview.ChecksMarkdown() : waiting;
            _Reference.Markdown = preview != null ? preview.ReferenceMarkdown() : waiting;
            _Shell.UpdateHeader();
            _Shell.App.RequestRender();
        }

        private string ProblemsText(TemplateCheck check)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("# Problems\n\n");
            if (check.Problems.Count == 0)
            {
                sb.Append("None. The template loads, generates ").Append(Num(check.Cases)).Append(" cases over ").Append(Num(TemplateCheck.Variants))
                    .Append(" variants, its reference passes every required check, and it gives at least ").Append(Num(TemplateCheck.VarietyTarget))
                    .Append(" distinct cases.\n\n");
            }
            foreach (TemplateProblem p in check.Problems)
            {
                sb.Append("- ");
                if (p.Line > 0) sb.Append("**line ").Append(Num(p.Line)).Append("** ");
                sb.Append('(').Append(CasePreview.Escape(p.Scope)).Append(") ").Append(CasePreview.Escape(p.Message)).Append('\n');
            }
            if (check.Problems.Count > 0) sb.Append('\n');
            sb.Append("## File\n\n");
            sb.Append("- **Suite folder:** ").Append(CasePreview.Escape(_Draft.Folder)).Append('\n');
            sb.Append("- **Suite file:** ").Append(CasePreview.Escape(_Draft.RelativePath)).Append(_Draft.FileExists ? "" : " (created on the first save)").Append('\n');
            sb.Append("- **Saved:** ").Append(HasUnsavedChanges ? "no, there are unsaved changes" : "yes").Append('\n');
            return sb.ToString();
        }

        private void OnEdited()
        {
            UpdateStatus(null);
            _Shell.UpdateHeader();
            ScheduleCheck();
        }

        private void ScheduleCheck()
        {
            int stamp = ++_Pending;
            _ = Task.Delay(CheckDelayMs).ContinueWith(t => _Shell.Post(() =>
            {
                if (stamp == _Pending) StartCheck();
            }), TaskScheduler.Default);
        }

        private void UpdateStatus(StyledText? result)
        {
            UpdateStatus(result, null);
        }

        private void UpdateStatus(StyledText? result, StyledText? detail)
        {
            List<StyledText> lines = new List<StyledText>();
            StyledText state = HasUnsavedChanges ? Text.From("Unsaved").Yellow().Bold() : Text.From("Saved").Green();
            lines.Add(state.Append(Text.From("  " + _Draft.RelativePath).Dim()));
            List<StyledText> previous = _Status.Lines;
            if (result != null) lines.Add(result);
            else if (previous.Count > 1) lines.Add(previous[1]);
            if (detail != null) lines.Add(detail);
            _Status.Lines = lines;
            _Shell.App.RequestRender();
        }

        private string? CurrentId()
        {
            return SuiteFileText.IdOf(_Editor.Text) ?? _Draft.SavedId;
        }

        private string? ReadFileOrNull()
        {
            try
            {
                return _Draft.ReadFile();
            }
            catch (IOException)
            {
                return null;
            }
        }

        private static MarkdownView Markdown(string text)
        {
            return new MarkdownView(text) { IsFocusStop = true, UseThemeStyles = true };
        }

        private static string Num(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
