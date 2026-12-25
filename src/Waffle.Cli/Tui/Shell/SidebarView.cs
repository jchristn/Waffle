namespace Waffle.Cli.Tui.Shell
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using TUIKit;
    using TUIKit.Input;
    using TUIKit.Theming;
    using TUIKit.Unicode;
    using TUIKit.Widgets;

    /// <summary>
    /// The navigation sidebar: section headings and route entries with optional badges. Up and Down move, Enter (or a
    /// click) opens the highlighted route. The route on screen is marked even when the sidebar does not have focus.
    /// </summary>
    public class SidebarView : IWidget, IFocusable, IFocusAware, IMouseAware, IKeyHintSource, IThemeable
    {
        private readonly List<ShellRoute> _Routes = new List<ShellRoute>();
        private readonly List<int> _RowToRoute = new List<int>();
        private int _Highlight = 0;
        private bool _Focused = false;
        private CellStyle _Text = CellStyle.Default;
        private CellStyle _Muted = CellStyle.Default.WithForeground(Color.FromPalette(8));
        private CellStyle _Accent = CellStyle.Default.WithForeground(Color.FromPalette(6)).WithAttribute(CellAttributes.Bold, true);
        private CellStyle _Selection = CellStyle.Default.WithForeground(Color.FromRgb(0, 0, 0)).WithBackground(Color.FromPalette(6));
        private CellStyle _Badge = CellStyle.Default.WithForeground(Color.FromPalette(3));
        private string _CurrentRouteId = "";

        /// <summary>
        /// Raised when the user opens a route.
        /// </summary>
        public event Action<ShellRoute>? Activated;

        /// <summary>
        /// Id of the route on screen.
        /// Not null.
        /// </summary>
        public string CurrentRouteId
        {
            get { return _CurrentRouteId; }
            set { _CurrentRouteId = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Use ASCII markers instead of Unicode.
        /// </summary>
        public bool Ascii { get; set; } = false;

        /// <summary>
        /// Routes in display order.
        /// </summary>
        public IReadOnlyList<ShellRoute> Routes
        {
            get { return _Routes; }
        }

        /// <summary>
        /// The highlighted route, or null when there are none.
        /// </summary>
        public ShellRoute? Highlighted
        {
            get { return _Highlight >= 0 && _Highlight < _Routes.Count ? _Routes[_Highlight] : null; }
        }

        /// <summary>
        /// True while the sidebar has keyboard focus.
        /// </summary>
        public bool HasFocus
        {
            get { return _Focused; }
        }

        /// <summary>
        /// Set the routes. The highlight moves to the current route.
        /// </summary>
        /// <param name="routes">Routes in display order; entries of one section must be adjacent.</param>
        public void SetRoutes(IEnumerable<ShellRoute> routes)
        {
            ArgumentNullException.ThrowIfNull(routes);
            _Routes.Clear();
            _Routes.AddRange(routes);
            HighlightCurrent();
        }

        /// <summary>
        /// Move the highlight to the route on screen.
        /// </summary>
        public void HighlightCurrent()
        {
            int i = _Routes.FindIndex(r => String.Equals(r.Id, CurrentRouteId, StringComparison.Ordinal));
            _Highlight = i >= 0 ? i : 0;
        }

        /// <inheritdoc />
        public Size Measure(Size available)
        {
            return available;
        }

        /// <inheritdoc />
        public void Render(ISurface surface)
        {
            ArgumentNullException.ThrowIfNull(surface);
            int width = surface.Size.Width;
            int height = surface.Size.Height;
            if (width < 4 || height < 1) return;
            _RowToRoute.Clear();
            string section = "";
            int row = 0;
            for (int i = 0; i < _Routes.Count && row < height; i++)
            {
                ShellRoute r = _Routes[i];
                if (!String.Equals(r.Section, section, StringComparison.Ordinal))
                {
                    section = r.Section;
                    if (section.Length > 0)
                    {
                        if (row > 0 && row < height)
                        {
                            _RowToRoute.Add(-1);
                            row++;
                        }
                        if (row >= height) break;
                        surface.DrawText(0, row, TextFit.Ellipsize(section.ToUpperInvariant(), width), _Muted);
                        _RowToRoute.Add(-1);
                        row++;
                        if (row >= height) break;
                    }
                }

                bool current = String.Equals(r.Id, CurrentRouteId, StringComparison.Ordinal);
                bool highlighted = i == _Highlight && _Focused;
                // The frame padding gives the column before the marker; the title starts after the marker and a space.
                int indent = 2;
                string? badge = r.Badge != null ? r.Badge() : null;
                CellStyle style = highlighted ? _Selection : (current ? _Accent : _Text);
                if (highlighted) surface.Fill(new Rect(0, row, width, 1), Cell.Blank(_Selection));
                if (current) surface.DrawText(0, row, Ascii ? ">" : "▌", highlighted ? _Selection : _Accent);
                int badgeWidth = String.IsNullOrEmpty(badge) ? 0 : TextFit.Width(badge);
                surface.DrawText(indent, row, TextFit.Ellipsize(r.Title, Math.Max(1, width - indent - badgeWidth - (badgeWidth > 0 ? 1 : 0))), style);
                if (!String.IsNullOrEmpty(badge)) surface.DrawText(width - badgeWidth, row, badge, highlighted ? _Selection : _Badge);
                _RowToRoute.Add(i);
                row++;
            }
        }

        /// <inheritdoc />
        public bool HandleKey(KeyEvent key)
        {
            if (_Routes.Count == 0) return false;
            if (key.Modifiers != KeyModifiers.None) return false;
            switch (key.Code)
            {
                case KeyCode.Up:
                    _Highlight = (_Highlight - 1 + _Routes.Count) % _Routes.Count;
                    return true;
                case KeyCode.Down:
                    _Highlight = (_Highlight + 1) % _Routes.Count;
                    return true;
                case KeyCode.Home:
                    _Highlight = 0;
                    return true;
                case KeyCode.End:
                    _Highlight = _Routes.Count - 1;
                    return true;
                case KeyCode.Enter:
                case KeyCode.Right:
                    Activate(_Highlight);
                    return true;
                default:
                    return false;
            }
        }

        /// <inheritdoc />
        public bool HandleMouse(MouseEvent mouse)
        {
            ArgumentNullException.ThrowIfNull(mouse);
            if (mouse.Kind == MouseEventKind.Wheel)
            {
                return HandleKey(KeyEvent.Special(mouse.Button == MouseButton.WheelUp ? KeyCode.Up : KeyCode.Down));
            }
            if (mouse.Kind != MouseEventKind.Press || mouse.Button != MouseButton.Left) return false;
            if (mouse.Y < 0 || mouse.Y >= _RowToRoute.Count) return false;
            int index = _RowToRoute[mouse.Y];
            if (index < 0) return true;
            _Highlight = index;
            Activate(index);
            return true;
        }

        /// <inheritdoc />
        public void OnFocusChanged(bool focused)
        {
            _Focused = focused;
            if (focused) HighlightCurrent();
        }

        /// <inheritdoc />
        public IReadOnlyList<KeyHint>? GetKeyHints()
        {
            return new List<KeyHint>
            {
                new KeyHint("Enter", "Open"),
                new KeyHint("Up/Down", "Move"),
                new KeyHint("Tab", "Screen")
            };
        }

        /// <inheritdoc />
        public void ApplyTheme(Theme theme)
        {
            ArgumentNullException.ThrowIfNull(theme);
            _Text = theme.Text;
            _Muted = theme.Muted;
            _Accent = theme.Accent.WithAttribute(CellAttributes.Bold, true);
            _Selection = theme.Selection;
            _Badge = theme.Warning;
            Ascii = theme.UseAsciiBorders;
        }

        private void Activate(int index)
        {
            if (index < 0 || index >= _Routes.Count) return;
            Action<ShellRoute>? h = Activated;
            if (h != null) h(_Routes[index]);
        }
    }
}
