namespace Waffle.Cli.Tui.Shell
{
    using System;
    using System.Collections.Generic;
    using TUIKit;
    using TUIKit.Input;
    using TUIKit.Theming;
    using TUIKit.Unicode;
    using TUIKit.Widgets;

    /// <summary>
    /// The one-row menu bar: menu titles on the left and "F10 Menu" on the right. The menus open as a dropdown modal
    /// (MenuDropdownModal) so they can draw over the screen below.
    /// </summary>
    public class MenuBarView : IWidget, IMouseAware, IThemeable
    {
        private readonly List<int> _TitleX = new List<int>();
        private CellStyle _Bar = CellStyle.Default;
        private CellStyle _Title = CellStyle.Default;
        private CellStyle _Active = CellStyle.Default.WithForeground(Color.FromRgb(0, 0, 0)).WithBackground(Color.FromPalette(6));
        private CellStyle _Muted = CellStyle.Default.WithForeground(Color.FromPalette(8));
        private int _OpenIndex = -1;

        /// <summary>
        /// Menu titles, in order.
        /// </summary>
        public List<string> Titles { get; } = new List<string>();

        /// <summary>
        /// Index of the open menu, or -1.
        /// Values below -1 count as -1.
        /// </summary>
        public int OpenIndex
        {
            get { return _OpenIndex; }
            set { _OpenIndex = CliGuard.AtLeast(value, -1); }
        }

        /// <summary>
        /// Raised when a title is clicked, with its index.
        /// </summary>
        public event Action<int>? TitleClicked;

        /// <summary>
        /// Column where a menu's title starts, for anchoring its dropdown.
        /// </summary>
        /// <param name="index">Menu index.</param>
        /// <returns>Column.</returns>
        public int TitleX(int index)
        {
            if (index >= 0 && index < _TitleX.Count) return _TitleX[index];
            int x = 0;
            for (int i = 0; i < index && i < Titles.Count; i++) x += TextFit.Width(Titles[i]) + 2;
            return x;
        }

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
            surface.Fill(new Rect(0, 0, width, 1), Cell.Blank(_Bar));
            _TitleX.Clear();
            int x = 0;
            for (int i = 0; i < Titles.Count; i++)
            {
                string t = " " + Titles[i] + " ";
                _TitleX.Add(x);
                if (x + TextFit.Width(t) > width) break;
                surface.DrawText(x, 0, t, i == OpenIndex ? _Active : _Title.Over(_Bar));
                x += TextFit.Width(t);
            }
            string hint = "F10 Menu";
            if (x + TextFit.Width(hint) + 2 <= width) surface.DrawText(width - TextFit.Width(hint), 0, hint, _Muted.Over(_Bar));
        }

        /// <inheritdoc />
        public bool HandleMouse(MouseEvent mouse)
        {
            ArgumentNullException.ThrowIfNull(mouse);
            if (mouse.Kind != MouseEventKind.Press || mouse.Button != MouseButton.Left) return false;
            for (int i = 0; i < Titles.Count && i < _TitleX.Count; i++)
            {
                int start = _TitleX[i];
                int end = start + TextFit.Width(Titles[i]) + 2;
                if (mouse.X >= start && mouse.X < end)
                {
                    Action<int>? h = TitleClicked;
                    if (h != null) h(i);
                    return true;
                }
            }
            return false;
        }

        /// <inheritdoc />
        public void ApplyTheme(Theme theme)
        {
            ArgumentNullException.ThrowIfNull(theme);
            _Title = theme.Text;
            _Active = theme.Selection;
            _Muted = theme.Muted;
        }
    }
}
