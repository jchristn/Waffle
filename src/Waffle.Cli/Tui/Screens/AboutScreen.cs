namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit;
    using TUIKit.Layout;
    using TUIKit.Modals;
    using TUIKit.Widgets;
    using Waffle.Catalog;
    using Waffle.Cli.Tui.Catalog;
    using Waffle.Cli.Tui.Widgets;

    /// <summary>
    /// The about route: version, license, repository, the folders in use, catalog counts and a key summary.
    /// </summary>
    public class AboutScreen : ITuiScreen
    {
        /// <summary>
        /// The project repository.
        /// </summary>
        public const string Repository = "https://github.com/jchristn/waffle";

        private readonly WaffleTuiShell _Shell;
        private readonly FramedStack _Root;
        private readonly MarkdownView _Body;
        private CatalogData? _Data;

        /// <summary>
        /// Screen title.
        /// </summary>
        public string Title
        {
            get { return "About"; }
        }

        /// <summary>
        /// Root widget.
        /// </summary>
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// The suites load, started by <see cref="OnShown"/>.
        /// </summary>
        public Task Loading { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// The Markdown of the body.
        /// </summary>
        public string BodyMarkdown
        {
            get { return _Body.Markdown; }
        }

        /// <summary>
        /// Build the screen.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public AboutScreen(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _Shell = shell;
            AsciiArtText banner = WaffleBanner.Create();
            int bannerHeight = WaffleBanner.Height();
            _Body = new MarkdownView("") { IsFocusStop = true, UseThemeStyles = true };
            _Root = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(banner), StackSize.Fixed(bannerHeight), "Waffle " + TuiText.Version)
                .Add(Pad.Of(_Body), StackSize.Weighted(1, 4), "About");
        }

        /// <summary>
        /// Fill the body and load the catalog counts.
        /// </summary>
        public void OnShown()
        {
            _Body.Markdown = Describe();
            if (_Data != null || !Loading.IsCompleted) return;
            Loading = CatalogData.LoadAsync(_Shell.Context, CancellationToken.None).ContinueWith(t =>
            {
                if (t.Status == TaskStatus.RanToCompletion)
                {
                    _Shell.Post(() =>
                    {
                        _Data = t.Result;
                        _Body.Markdown = Describe();
                        _Shell.App.RequestRender();
                    });
                }
            }, TaskScheduler.Default);
        }

        /// <summary>
        /// Not handled: Esc goes back.
        /// </summary>
        /// <returns>False.</returns>
        public bool OnBack()
        {
            return false;
        }

        /// <summary>
        /// The body Markdown.
        /// </summary>
        /// <returns>Markdown.</returns>
        public string Describe()
        {
            TuiContext ctx = _Shell.Context;
            StringBuilder sb = new StringBuilder();
            sb.Append("**Waffle ").Append(CasePreview.Escape(TuiText.Version)).Append("** (alpha): behavioral evaluation for language models and agent harnesses.\n\n");
            sb.Append("- **License:** MIT\n");
            sb.Append("- **Repository:** ").Append(Repository).Append('\n');
            sb.Append("- **Results folder:** ").Append(CasePreview.Escape(ctx.ResultsDirectory)).Append('\n');
            sb.Append("- **Config folder:** ").Append(CasePreview.Escape(String.IsNullOrEmpty(ctx.Options.ConfigDirectory) ? "(default)" : ctx.Options.ConfigDirectory)).Append('\n');
            int dimensions = _Data != null ? _Data.DimensionIds().Count : DimensionCatalog.Dimensions.Count;
            sb.Append("- **Catalog:** ").Append(dimensions.ToString(CultureInfo.InvariantCulture)).Append(" dimensions, ");
            sb.Append(_Data != null ? _Data.Templates.Count.ToString(CultureInfo.InvariantCulture) + " templates" : "templates loading").Append("\n\n");
            sb.Append("## Keys\n\n");
            List<KeyHelpEntry> entries = _Shell.HelpEntries();
            foreach (string category in entries.Select(e => e.Category).Distinct())
            {
                sb.Append("**").Append(CasePreview.Escape(category)).Append("**\n\n");
                foreach (KeyHelpEntry e in entries.Where(e => e.Category == category))
                    sb.Append("- ").Append(CasePreview.Escape(e.Keys)).Append(": ").Append(CasePreview.Escape(e.Description)).Append('\n');
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
