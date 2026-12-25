namespace Waffle.Cli.Tui.Shell
{
    using System;
    using TUIKit;
    using TUIKit.Theming;
    using TUIKit.Unicode;
    using TUIKit.Widgets;

    /// <summary>
    /// The top row: product name and where you are on the left, run activity and the results folder on the right.
    /// </summary>
    public class HeaderBar : IWidget, IThemeable
    {
        private CellStyle _Text = CellStyle.Default;
        private CellStyle _Brand = CellStyle.Default.WithForeground(Color.FromPalette(6)).WithAttribute(CellAttributes.Bold, true);
        private CellStyle _Muted = CellStyle.Default.WithForeground(Color.FromPalette(8));
        private CellStyle _Active = CellStyle.Default.WithForeground(Color.FromPalette(3));
        private string _Version = "";
        private string _Location = "";
        private string _Activity = "";
        private string _Note = "";

        /// <summary>
        /// Version text after the name.
        /// Not null.
        /// </summary>
        public string Version
        {
            get { return _Version; }
            set { _Version = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Breadcrumb of the screen on display, for example "Reports > gemma3:4b".
        /// Not null.
        /// </summary>
        public string Location
        {
            get { return _Location; }
            set { _Location = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Run activity, for example "2 running, 1 queued", or empty when idle.
        /// Not null.
        /// </summary>
        public string Activity
        {
            get { return _Activity; }
            set { _Activity = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Right-hand note, for example the results folder.
        /// Not null.
        /// </summary>
        public string Note
        {
            get { return _Note; }
            set { _Note = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Use ASCII separators.
        /// </summary>
        public bool Ascii { get; set; } = false;

        /// <inheritdoc />
        public Size Measure(Size available)
        {
            return new Size(available.Width, Math.Min(1, available.Height));
        }

        /// <inheritdoc />
        public void Render(ISurface surface)
        {
            ArgumentNullException.ThrowIfNull(surface);
            int width = surface.Size.Width;
            if (width < 1 || surface.Size.Height < 1) return;
            int x = 0;
            x += surface.DrawText(x, 0, "Waffle", _Brand);
            if (!String.IsNullOrEmpty(Version)) x += surface.DrawText(x, 0, " " + Version, _Muted);

            string right = "";
            if (!String.IsNullOrEmpty(Activity)) right = (Ascii ? "* " : "● ") + Activity;
            string note = Note;
            int rightWidth = TextFit.Width(right) + (note.Length > 0 ? TextFit.Width(note) + 3 : 0);
            if (!String.IsNullOrEmpty(Location))
            {
                string sep = Ascii ? "  >  " : "  ›  ";
                int room = width - x - rightWidth - 2;
                if (room > 6) x += surface.DrawText(x, 0, sep + TextFit.Ellipsize(Location, room - TextFit.Width(sep)), _Text);
            }
            int rx = width - rightWidth;
            if (rx <= x + 1)
            {
                note = "";
                rx = width - TextFit.Width(right);
            }
            if (rx > x && right.Length > 0) rx += surface.DrawText(rx, 0, right, _Active);
            if (note.Length > 0 && rx > x) surface.DrawText(rx + (right.Length > 0 ? 3 : 0), 0, note, _Muted);
        }

        /// <inheritdoc />
        public void ApplyTheme(Theme theme)
        {
            ArgumentNullException.ThrowIfNull(theme);
            _Text = theme.Text;
            _Brand = theme.Accent.WithAttribute(CellAttributes.Bold, true);
            _Muted = theme.Muted;
            _Active = theme.Warning;
            Ascii = theme.UseAsciiBorders;
        }
    }
}
