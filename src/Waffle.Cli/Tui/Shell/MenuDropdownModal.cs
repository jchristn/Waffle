namespace Waffle.Cli.Tui.Shell
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using TUIKit;
    using TUIKit.Input;
    using TUIKit.Modals;
    using TUIKit.Theming;
    using TUIKit.Unicode;

    /// <summary>
    /// An open menu of the menu bar, drawn under its title. Up and Down move, Left and Right switch menus, Enter runs
    /// the highlighted command, Esc closes. The modal closes with the chosen ShellCommand, or null.
    /// </summary>
    public class MenuDropdownModal : Modal, IThemeable
    {
        private readonly List<string> _Titles;
        private readonly List<List<ShellCommand>> _Items;
        private readonly Func<int, int> _AnchorX;
        private readonly int _AnchorY;
        private int _Active;
        private int _Highlight;
        private Rect _Box;
        private CellStyle _Menu = CellStyle.Default;
        private CellStyle _Border = CellStyle.Default.WithForeground(Color.FromPalette(6));
        private CellStyle _Highlighted = CellStyle.Default.WithForeground(Color.FromRgb(0, 0, 0)).WithBackground(Color.FromPalette(6));
        private CellStyle _Disabled = CellStyle.Default.WithAttribute(CellAttributes.Dim, true);
        private CellStyle _Keys = CellStyle.Default.WithForeground(Color.FromPalette(8));

        /// <summary>
        /// Raised when the open menu changes, with its index.
        /// </summary>
        public event Action<int>? ActiveChanged;

        /// <summary>
        /// Raised on the UI thread when the dropdown closes, with the chosen command or null.
        /// </summary>
        public event Action<ShellCommand?>? Closed;

        /// <summary>
        /// Index of the open menu.
        /// </summary>
        public int Active
        {
            get { return _Active; }
        }

        /// <summary>
        /// The highlighted command, or null.
        /// </summary>
        public ShellCommand? Highlighted
        {
            get
            {
                List<ShellCommand> items = _Items[_Active];
                return _Highlight >= 0 && _Highlight < items.Count ? items[_Highlight] : null;
            }
        }

        /// <summary>
        /// Create a dropdown.
        /// </summary>
        /// <param name="titles">Menu titles.</param>
        /// <param name="items">Commands per menu, same order as titles.</param>
        /// <param name="active">Menu to open.</param>
        /// <param name="anchorX">Column of a menu's title.</param>
        /// <param name="anchorY">Row the dropdown starts at (below the menu bar).</param>
        public MenuDropdownModal(List<string> titles, List<List<ShellCommand>> items, int active, Func<int, int> anchorX, int anchorY)
        {
            ArgumentNullException.ThrowIfNull(titles);
            ArgumentNullException.ThrowIfNull(items);
            ArgumentNullException.ThrowIfNull(anchorX);
            if (titles.Count == 0 || titles.Count != items.Count) throw new ArgumentException("Each menu needs a title and a list of commands.", nameof(items));
            _Titles = titles;
            _Items = items;
            _AnchorX = anchorX;
            _AnchorY = Math.Max(0, anchorY);
            _Active = Math.Max(0, Math.Min(titles.Count - 1, active));
            _Highlight = First(_Active);
        }

        /// <inheritdoc />
        public void ApplyTheme(Theme theme)
        {
            ArgumentNullException.ThrowIfNull(theme);
            _Menu = theme.Text;
            _Border = theme.Accent;
            _Highlighted = theme.Selection;
            _Disabled = theme.Disabled;
            _Keys = theme.Muted;
        }

        /// <inheritdoc />
        public override bool HandleKey(KeyEvent key)
        {
            List<ShellCommand> items = _Items[_Active];
            switch (key.Code)
            {
                case KeyCode.Escape:
                case KeyCode.F10:
                    Finish(null);
                    return true;
                case KeyCode.Up:
                    Move(-1);
                    return true;
                case KeyCode.Down:
                case KeyCode.Tab:
                    Move(1);
                    return true;
                case KeyCode.Home:
                    _Highlight = First(_Active);
                    return true;
                case KeyCode.End:
                    for (int i = items.Count - 1; i >= 0; i--)
                    {
                        if (items[i].IsEnabled) { _Highlight = i; break; }
                    }
                    return true;
                case KeyCode.Left:
                    Switch(-1);
                    return true;
                case KeyCode.Right:
                    Switch(1);
                    return true;
                case KeyCode.Enter:
                    Pick(_Highlight);
                    return true;
                default:
                    return true;
            }
        }

        /// <inheritdoc />
        public override bool HandleMouse(MouseEvent mouse)
        {
            ArgumentNullException.ThrowIfNull(mouse);
            bool inside = _Box.Contains(new Point(mouse.X, mouse.Y));
            int index = inside ? mouse.Y - _Box.Y - 1 : -1;
            if (mouse.Kind == MouseEventKind.Move)
            {
                if (index >= 0 && index < _Items[_Active].Count && _Items[_Active][index].IsEnabled) _Highlight = index;
                return true;
            }
            if (mouse.Kind != MouseEventKind.Press) return true;
            if (mouse.Y == _AnchorY - 1)
            {
                for (int i = 0; i < _Titles.Count; i++)
                {
                    int start = _AnchorX(i);
                    if (mouse.X >= start && mouse.X < start + TextFit.Width(_Titles[i]) + 2)
                    {
                        SetActive(i);
                        return true;
                    }
                }
            }
            if (!inside)
            {
                Finish(null);
                return true;
            }
            Pick(index);
            return true;
        }

        /// <inheritdoc />
        public override void Render(ISurface surface)
        {
            ArgumentNullException.ThrowIfNull(surface);
            List<ShellCommand> items = _Items[_Active];
            int labelWidth = items.Count == 0 ? 8 : items.Max(c => TextFit.Width(c.Title));
            int keysWidth = items.Count == 0 ? 0 : items.Max(c => TextFit.Width(c.KeysLabel));
            int width = Math.Min(surface.Size.Width, labelWidth + (keysWidth > 0 ? keysWidth + 4 : 0) + 4);
            int height = Math.Min(surface.Size.Height - _AnchorY, Math.Max(1, items.Count) + 2);
            if (width < 6 || height < 3)
            {
                _Box = default;
                return;
            }
            int x = Math.Max(0, Math.Min(_AnchorX(_Active) - 1, surface.Size.Width - width));
            _Box = new Rect(x, _AnchorY, width, height);
            surface.Fill(_Box, Cell.Blank(_Menu));
            surface.DrawBox(_Box, _Border, BorderStyle.Line);
            if (items.Count == 0)
            {
                surface.DrawText(x + 2, _AnchorY + 1, "(empty)", _Disabled.Over(_Menu));
                return;
            }
            for (int i = 0; i < items.Count && i < height - 2; i++)
            {
                ShellCommand c = items[i];
                int row = _AnchorY + 1 + i;
                bool enabled = c.IsEnabled;
                CellStyle style = !enabled ? _Disabled.Over(_Menu) : (i == _Highlight ? _Highlighted : _Menu);
                if (i == _Highlight && enabled) surface.Fill(new Rect(x + 1, row, width - 2, 1), Cell.Blank(_Highlighted));
                surface.DrawText(x + 2, row, TextFit.Ellipsize(c.Title, width - 4 - (keysWidth > 0 ? keysWidth + 2 : 0)), style);
                string keys = c.KeysLabel;
                if (keys.Length > 0) surface.DrawText(x + width - 2 - TextFit.Width(keys), row, keys, i == _Highlight && enabled ? _Highlighted : _Keys.Over(_Menu));
            }
        }

        private int First(int menu)
        {
            List<ShellCommand> items = _Items[menu];
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].IsEnabled) return i;
            }
            return -1;
        }

        private void Move(int direction)
        {
            List<ShellCommand> items = _Items[_Active];
            if (items.Count == 0) return;
            int i = _Highlight;
            for (int n = 0; n < items.Count; n++)
            {
                i = (i + direction + items.Count) % items.Count;
                if (items[i].IsEnabled)
                {
                    _Highlight = i;
                    return;
                }
            }
        }

        private void Switch(int direction)
        {
            SetActive((_Active + direction + _Titles.Count) % _Titles.Count);
        }

        private void SetActive(int index)
        {
            _Active = index;
            _Highlight = First(_Active);
            Action<int>? h = ActiveChanged;
            if (h != null) h(_Active);
        }

        private void Pick(int index)
        {
            List<ShellCommand> items = _Items[_Active];
            if (index < 0 || index >= items.Count || !items[index].IsEnabled) return;
            Finish(items[index]);
        }

        private void Finish(ShellCommand? chosen)
        {
            Close(chosen);
            Action<ShellCommand?>? h = Closed;
            if (h != null) h(chosen);
        }
    }
}
