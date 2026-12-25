namespace Waffle.Cli.Tui.Widgets
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using TUIKit;
    using TUIKit.Input;
    using TUIKit.Theming;
    using TUIKit.Unicode;
    using TUIKit.Widgets;

    /// <summary>
    /// A multi-line editor for JSON: line numbers, syntax colors (keys, strings, <c>{{placeholders}}</c>, numbers,
    /// literals, comments), problem markers in the gutter, auto-indent, paging, undo and redo. Tab is left to focus
    /// traversal; Ctrl letters it does not bind fall through to the host, so screen and app shortcuts keep working.
    /// </summary>
    public sealed class CodeEditor : IWidget, IFocusable, IFocusAware, IMouseAware, IThemeable, ITextEntry, ITextEntryKeys, IKeyHintSource, IPasteTarget
    {
        private const int _EditNone = 0;
        private const int _EditType = 1;
        private const int _EditDelete = 2;
        private const int _MaxUndo = 500;
        private const string _IndentUnit = "  ";

        private readonly List<string> _Lines = new List<string> { "" };
        private readonly List<CodeEditorState> _Undo = new List<CodeEditorState>();
        private readonly List<CodeEditorState> _Redo = new List<CodeEditorState>();
        private HashSet<int> _ProblemLines = new HashSet<int>();
        private int _Row = 0;
        private int _Column = 0;
        private int _PreferredColumn = -1;
        private int _Top = 0;
        private int _Left = 0;
        private int _ViewHeight = 10;
        private int _GutterWidth = 0;
        private int _LastEdit = _EditNone;

        /// <summary>
        /// Raised after every change to the text.
        /// </summary>
        public event EventHandler? TextChanged;

        /// <summary>
        /// True while focused.
        /// </summary>
        public bool IsFocused { get; private set; } = false;

        /// <summary>
        /// True: the text cannot be changed.
        /// </summary>
        public bool IsReadOnly { get; set; } = false;

        /// <summary>
        /// Plain text style.
        /// </summary>
        public CellStyle TextStyle { get; set; } = CellStyle.Default;

        /// <summary>
        /// Object key style.
        /// </summary>
        public CellStyle KeyStyle { get; set; } = CellStyle.Default.WithForeground(Color.FromPalette(6));

        /// <summary>
        /// String value style.
        /// </summary>
        public CellStyle StringStyle { get; set; } = CellStyle.Default.WithForeground(Color.FromPalette(2));

        /// <summary>
        /// Placeholder style, for <c>{{name}}</c> inside strings.
        /// </summary>
        public CellStyle PlaceholderStyle { get; set; } = CellStyle.Default.WithForeground(Color.FromPalette(3)).WithAttribute(CellAttributes.Bold, true);

        /// <summary>
        /// Number style.
        /// </summary>
        public CellStyle NumberStyle { get; set; } = CellStyle.Default.WithForeground(Color.FromPalette(5));

        /// <summary>
        /// Style of true, false and null.
        /// </summary>
        public CellStyle LiteralStyle { get; set; } = CellStyle.Default.WithForeground(Color.FromPalette(3));

        /// <summary>
        /// Comment style.
        /// </summary>
        public CellStyle CommentStyle { get; set; } = CellStyle.Default.WithAttribute(CellAttributes.Dim, true);

        /// <summary>
        /// Line number style.
        /// </summary>
        public CellStyle GutterStyle { get; set; } = CellStyle.Default.WithAttribute(CellAttributes.Dim, true);

        /// <summary>
        /// Line number style on the caret line.
        /// </summary>
        public CellStyle CurrentGutterStyle { get; set; } = CellStyle.Default.WithAttribute(CellAttributes.Bold, true);

        /// <summary>
        /// Line number style on a line with a problem.
        /// </summary>
        public CellStyle ProblemStyle { get; set; } = CellStyle.Default.WithForeground(Color.FromPalette(1)).WithAttribute(CellAttributes.Bold, true);

        /// <summary>
        /// The text, lines joined with newlines. Setting it moves the caret to the start and clears undo.
        /// </summary>
        public string Text
        {
            get { return String.Join("\n", _Lines); }
            set
            {
                SetLines(CliGuard.NotNull(value));
                _Row = 0;
                _Column = 0;
                _Top = 0;
                _Left = 0;
                _Undo.Clear();
                _Redo.Clear();
                _LastEdit = _EditNone;
                RaiseChanged();
            }
        }

        /// <summary>
        /// Number of lines.
        /// </summary>
        public int LineCount
        {
            get { return _Lines.Count; }
        }

        /// <summary>
        /// Caret line, 0-based.
        /// </summary>
        public int CaretRow
        {
            get { return _Row; }
        }

        /// <summary>
        /// Caret character index in its line.
        /// </summary>
        public int CaretColumn
        {
            get { return _Column; }
        }

        /// <summary>
        /// First visible line, 0-based.
        /// </summary>
        public int TopRow
        {
            get { return _Top; }
        }

        /// <summary>
        /// 1-based lines marked as having a problem.
        /// </summary>
        public IReadOnlyCollection<int> ProblemLines
        {
            get { return _ProblemLines; }
            set { _ProblemLines = value != null ? new HashSet<int>(value) : new HashSet<int>(); }
        }

        /// <summary>
        /// True: text keys type into the editor.
        /// </summary>
        public bool AcceptsText
        {
            get { return !IsReadOnly; }
        }

        /// <summary>
        /// Hint for leaving the editor.
        /// </summary>
        public KeyHint? LeaveHint { get; set; } = KeyHint.For("tab", "Next pane");

        /// <summary>
        /// Hints shown before the editor's own in the status bar, for the host screen's shortcuts.
        /// </summary>
        public List<KeyHint> ExtraHints { get; } = new List<KeyHint>();

        /// <summary>
        /// True when the undo history has a state.
        /// </summary>
        public bool CanUndo
        {
            get { return _Undo.Count > 0; }
        }

        /// <summary>
        /// Move the caret to a line and column (1-based) and scroll it into view.
        /// </summary>
        /// <param name="line">Line, 1-based.</param>
        /// <param name="column">Column, 1-based; 0 for the first non-blank character.</param>
        public void GoTo(int line, int column)
        {
            _Row = Math.Clamp(line - 1, 0, _Lines.Count - 1);
            string text = _Lines[_Row];
            _Column = column > 0 ? Math.Clamp(column - 1, 0, text.Length) : text.Length - text.TrimStart().Length;
            _PreferredColumn = -1;
            _LastEdit = _EditNone;
            _Top = Math.Max(0, _Row - _ViewHeight / 3);
        }

        /// <summary>
        /// Insert text at the caret.
        /// </summary>
        /// <param name="text">Text; tabs become two spaces.</param>
        public void Insert(string? text)
        {
            if (IsReadOnly || String.IsNullOrEmpty(text)) return;
            Snapshot(text.Length == 1 && !Char.IsWhiteSpace(text[0]) ? _EditType : _EditNone);
            InsertRaw(text);
            RaiseChanged();
        }

        /// <summary>
        /// Undo the last change.
        /// </summary>
        public void Undo()
        {
            if (_Undo.Count == 0) return;
            _Redo.Add(State());
            Restore(_Undo[_Undo.Count - 1]);
            _Undo.RemoveAt(_Undo.Count - 1);
            _LastEdit = _EditNone;
            RaiseChanged();
        }

        /// <summary>
        /// Redo the last undone change.
        /// </summary>
        public void Redo()
        {
            if (_Redo.Count == 0) return;
            _Undo.Add(State());
            Restore(_Redo[_Redo.Count - 1]);
            _Redo.RemoveAt(_Redo.Count - 1);
            _LastEdit = _EditNone;
            RaiseChanged();
        }

        /// <inheritdoc />
        public bool ConsumesChord(KeyChord chord)
        {
            bool ctrl = (chord.Modifiers & KeyModifiers.Ctrl) != 0;
            if (ctrl && chord.Code == KeyCode.Character)
            {
                int rune = Char.ToLowerInvariant((char)chord.Rune);
                return rune == 'z' || rune == 'y' || rune == 'd';
            }
            switch (chord.Code)
            {
                case KeyCode.Enter:
                case KeyCode.Backspace:
                case KeyCode.Delete:
                case KeyCode.Left:
                case KeyCode.Right:
                case KeyCode.Up:
                case KeyCode.Down:
                case KeyCode.Home:
                case KeyCode.End:
                case KeyCode.PageUp:
                case KeyCode.PageDown:
                    return true;
                default:
                    return chord.Code == KeyCode.Character && !ctrl;
            }
        }

        /// <inheritdoc />
        public IReadOnlyList<KeyHint>? GetKeyHints()
        {
            List<KeyHint> hints = new List<KeyHint>(ExtraHints);
            if (!IsReadOnly) hints.AddRange(new[] { KeyHint.For("ctrl+z", "Undo"), KeyHint.For("ctrl+y", "Redo"), KeyHint.For("ctrl+d", "Delete line") });
            return hints;
        }

        /// <inheritdoc />
        public bool HandleKey(KeyEvent key)
        {
            bool ctrl = (key.Modifiers & KeyModifiers.Ctrl) != 0;
            bool editable = !IsReadOnly;
            if (ctrl && key.Code == KeyCode.Character)
            {
                switch (Char.ToLowerInvariant((char)key.Rune))
                {
                    case 'z':
                        if (editable) Undo();
                        return editable;
                    case 'y':
                        if (editable) Redo();
                        return editable;
                    case 'd':
                        if (editable) DeleteLine();
                        return editable;
                    default:
                        return false;
                }
            }
            switch (key.Code)
            {
                case KeyCode.Character:
                    if (!editable || (key.Modifiers & KeyModifiers.Alt) != 0) return false;
                    Insert(Char.ConvertFromUtf32(key.Rune));
                    return true;
                case KeyCode.Enter:
                    if (!editable) return false;
                    NewLine();
                    return true;
                case KeyCode.Backspace:
                    if (!editable) return false;
                    Backspace();
                    return true;
                case KeyCode.Delete:
                    if (!editable) return false;
                    DeleteForward();
                    return true;
                case KeyCode.Left:
                    MoveHorizontal(-1, ctrl);
                    return true;
                case KeyCode.Right:
                    MoveHorizontal(1, ctrl);
                    return true;
                case KeyCode.Up:
                    MoveVertical(-1);
                    return true;
                case KeyCode.Down:
                    MoveVertical(1);
                    return true;
                case KeyCode.PageUp:
                    MoveVertical(-Math.Max(1, _ViewHeight - 1));
                    return true;
                case KeyCode.PageDown:
                    MoveVertical(Math.Max(1, _ViewHeight - 1));
                    return true;
                case KeyCode.Home:
                    if (ctrl)
                    {
                        _Row = 0;
                        _Column = 0;
                    }
                    else
                    {
                        int first = _Lines[_Row].Length - _Lines[_Row].TrimStart().Length;
                        _Column = _Column == first ? 0 : first;
                    }
                    _PreferredColumn = -1;
                    _LastEdit = _EditNone;
                    return true;
                case KeyCode.End:
                    if (ctrl) _Row = _Lines.Count - 1;
                    _Column = _Lines[_Row].Length;
                    _PreferredColumn = -1;
                    _LastEdit = _EditNone;
                    return true;
                default:
                    return false;
            }
        }

        /// <inheritdoc />
        public bool HandlePaste(string text)
        {
            CliGuard.NotNull(text, nameof(text));
            if (IsReadOnly) return false;
            Snapshot(_EditNone);
            InsertRaw(text);
            _LastEdit = _EditNone;
            RaiseChanged();
            return true;
        }

        /// <inheritdoc />
        public void OnFocusChanged(bool focused)
        {
            IsFocused = focused;
        }

        /// <inheritdoc />
        public bool HandleMouse(MouseEvent mouse)
        {
            CliGuard.NotNull(mouse, nameof(mouse));
            if (mouse.Kind == MouseEventKind.Wheel || mouse.Button == MouseButton.WheelUp || mouse.Button == MouseButton.WheelDown)
            {
                int delta = mouse.Button == MouseButton.WheelUp ? -3 : mouse.Button == MouseButton.WheelDown ? 3 : 0;
                _Top = Math.Clamp(_Top + delta, 0, Math.Max(0, _Lines.Count - 1));
                return delta != 0;
            }
            if (mouse.Kind == MouseEventKind.Press && mouse.Button == MouseButton.Left)
            {
                _Row = Math.Clamp(_Top + mouse.Y, 0, _Lines.Count - 1);
                _Column = IndexAtColumn(_Lines[_Row], Math.Max(0, mouse.X - _GutterWidth + _Left));
                _PreferredColumn = -1;
                _LastEdit = _EditNone;
                return true;
            }
            return false;
        }

        /// <inheritdoc />
        public void ApplyTheme(Theme theme)
        {
            ArgumentNullException.ThrowIfNull(theme);
            TextStyle = theme.Text;
            KeyStyle = theme.Accent;
            StringStyle = theme.Success;
            PlaceholderStyle = theme.Warning.WithAttribute(CellAttributes.Bold, true);
            NumberStyle = theme.Info;
            LiteralStyle = theme.Warning;
            CommentStyle = theme.Muted;
            GutterStyle = theme.Muted;
            CurrentGutterStyle = theme.Text.WithAttribute(CellAttributes.Bold, true);
            ProblemStyle = theme.Error.WithAttribute(CellAttributes.Bold, true);
        }

        /// <inheritdoc />
        public Size Measure(Size available)
        {
            return new Size(available.Width, available.Height);
        }

        /// <inheritdoc />
        public void Render(ISurface surface)
        {
            ArgumentNullException.ThrowIfNull(surface);
            int width = surface.Size.Width;
            int height = surface.Size.Height;
            surface.Fill(new Rect(0, 0, Math.Max(0, width), Math.Max(0, height)), Cell.Blank(TextStyle));
            if (width <= 0 || height <= 0) return;
            _ViewHeight = height;
            int digits = Math.Max(2, _Lines.Count.ToString(CultureInfo.InvariantCulture).Length);
            _GutterWidth = width > digits + 8 ? digits + 2 : 0;
            int textWidth = Math.Max(1, width - _GutterWidth);

            if (_Row < _Top) _Top = _Row;
            if (_Row >= _Top + height) _Top = _Row - height + 1;
            _Top = Math.Clamp(_Top, 0, Math.Max(0, _Lines.Count - 1));
            int caretX = ColumnOf(_Lines[_Row], _Column);
            if (caretX < _Left) _Left = Math.Max(0, caretX - 4);
            if (caretX >= _Left + textWidth) _Left = caretX - textWidth + 1;

            bool inComment = BlockCommentBefore(_Top);
            for (int y = 0; y < height; y++)
            {
                int row = _Top + y;
                if (row >= _Lines.Count) break;
                if (_GutterWidth > 0)
                {
                    bool problem = _ProblemLines.Contains(row + 1);
                    string number = (row + 1).ToString(CultureInfo.InvariantCulture).PadLeft(digits);
                    CellStyle style = problem ? ProblemStyle : row == _Row && IsFocused ? CurrentGutterStyle : GutterStyle;
                    surface.DrawText(0, y, number + (problem ? "!" : " "), style);
                }
                string line = _Lines[row];
                CellStyle[] styles = Highlight(line, ref inComment);
                int x = 0;
                int i = 0;
                while (i < line.Length)
                {
                    int next = Char.IsSurrogatePair(line, i) ? i + 2 : i + 1;
                    string glyph = line.Substring(i, next - i);
                    int w = Math.Max(1, TextFit.Width(glyph));
                    int screenX = x - _Left;
                    if (screenX >= textWidth) break;
                    if (screenX >= 0 && screenX + w <= textWidth)
                    {
                        surface.Set(_GutterWidth + screenX, y, Cell.Glyph(glyph, styles[i], w));
                        if (w == 2) surface.Set(_GutterWidth + screenX + 1, y, Cell.Continuation(styles[i]));
                    }
                    x += w;
                    i = next;
                }
            }

            if (IsFocused)
            {
                int cy = _Row - _Top;
                int cx = caretX - _Left;
                if (cy >= 0 && cy < height && cx >= 0 && cx < textWidth)
                {
                    string line = _Lines[_Row];
                    string glyph = _Column < line.Length ? line.Substring(_Column, Char.IsSurrogatePair(line, _Column) ? 2 : 1) : " ";
                    if (TextFit.Width(glyph) != 1) glyph = " ";
                    surface.Set(_GutterWidth + cx, cy, Cell.Glyph(glyph, TextStyle.WithAttribute(CellAttributes.Reverse, true), 1));
                }
            }
        }

        private void SetLines(string text)
        {
            _Lines.Clear();
            _Lines.AddRange(text.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\t", _IndentUnit).Split('\n'));
            if (_Lines.Count == 0) _Lines.Add("");
        }

        private CodeEditorState State()
        {
            return new CodeEditorState { Text = Text, Row = _Row, Column = _Column };
        }

        private void Restore(CodeEditorState state)
        {
            SetLines(state.Text);
            _Row = Math.Clamp(state.Row, 0, _Lines.Count - 1);
            _Column = Math.Clamp(state.Column, 0, _Lines[_Row].Length);
            _PreferredColumn = -1;
        }

        private void Snapshot(int kind)
        {
            if (kind == _EditNone || kind != _LastEdit)
            {
                _Undo.Add(State());
                if (_Undo.Count > _MaxUndo) _Undo.RemoveAt(0);
            }
            _Redo.Clear();
            _LastEdit = kind;
            _PreferredColumn = -1;
        }

        private void RaiseChanged()
        {
            TextChanged?.Invoke(this, EventArgs.Empty);
        }

        private void InsertRaw(string text)
        {
            string[] parts = text.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\t", _IndentUnit).Split('\n');
            string line = _Lines[_Row];
            string before = line.Substring(0, _Column);
            string after = line.Substring(_Column);
            if (parts.Length == 1)
            {
                _Lines[_Row] = before + parts[0] + after;
                _Column += parts[0].Length;
                return;
            }
            _Lines[_Row] = before + parts[0];
            for (int i = 1; i < parts.Length; i++) _Lines.Insert(_Row + i, parts[i]);
            _Row += parts.Length - 1;
            _Column = _Lines[_Row].Length;
            _Lines[_Row] = _Lines[_Row] + after;
        }

        private void NewLine()
        {
            Snapshot(_EditNone);
            string line = _Lines[_Row];
            string indent = line.Substring(0, line.Length - line.TrimStart().Length);
            string before = line.Substring(0, _Column).TrimEnd();
            string after = line.Substring(_Column).TrimStart();
            bool opens = before.EndsWith("{", StringComparison.Ordinal) || before.EndsWith("[", StringComparison.Ordinal);
            bool closes = after.StartsWith("}", StringComparison.Ordinal) || after.StartsWith("]", StringComparison.Ordinal);
            _Lines[_Row] = line.Substring(0, _Column).TrimEnd();
            if (opens && closes)
            {
                _Lines.Insert(_Row + 1, indent + _IndentUnit);
                _Lines.Insert(_Row + 2, indent + after);
                _Row++;
                _Column = _Lines[_Row].Length;
            }
            else
            {
                string inner = opens ? indent + _IndentUnit : indent;
                _Lines.Insert(_Row + 1, inner + after);
                _Row++;
                _Column = inner.Length;
            }
            _LastEdit = _EditNone;
            RaiseChanged();
        }

        private void Backspace()
        {
            if (_Column == 0 && _Row == 0) return;
            Snapshot(_EditDelete);
            if (_Column == 0)
            {
                int previous = _Lines[_Row - 1].Length;
                _Lines[_Row - 1] = _Lines[_Row - 1] + _Lines[_Row];
                _Lines.RemoveAt(_Row);
                _Row--;
                _Column = previous;
            }
            else
            {
                string line = _Lines[_Row];
                int remove = 1;
                if (line.Substring(0, _Column).Trim().Length == 0 && _Column >= _IndentUnit.Length) remove = _Column % _IndentUnit.Length == 0 ? _IndentUnit.Length : _Column % _IndentUnit.Length;
                else if (_Column >= 2 && Char.IsSurrogatePair(line, _Column - 2)) remove = 2;
                _Lines[_Row] = line.Substring(0, _Column - remove) + line.Substring(_Column);
                _Column -= remove;
            }
            RaiseChanged();
        }

        private void DeleteForward()
        {
            string line = _Lines[_Row];
            if (_Column >= line.Length && _Row >= _Lines.Count - 1) return;
            Snapshot(_EditDelete);
            if (_Column >= line.Length)
            {
                _Lines[_Row] = line + _Lines[_Row + 1];
                _Lines.RemoveAt(_Row + 1);
            }
            else
            {
                int remove = Char.IsSurrogatePair(line, _Column) ? 2 : 1;
                _Lines[_Row] = line.Substring(0, _Column) + line.Substring(_Column + remove);
            }
            RaiseChanged();
        }

        private void DeleteLine()
        {
            Snapshot(_EditNone);
            if (_Lines.Count == 1) _Lines[0] = "";
            else _Lines.RemoveAt(_Row);
            _Row = Math.Min(_Row, _Lines.Count - 1);
            _Column = Math.Min(_Column, _Lines[_Row].Length);
            _LastEdit = _EditNone;
            RaiseChanged();
        }

        private void MoveHorizontal(int direction, bool word)
        {
            _PreferredColumn = -1;
            _LastEdit = _EditNone;
            string line = _Lines[_Row];
            if (direction < 0)
            {
                if (_Column == 0)
                {
                    if (_Row > 0)
                    {
                        _Row--;
                        _Column = _Lines[_Row].Length;
                    }
                    return;
                }
                if (word)
                {
                    int i = _Column;
                    while (i > 0 && !Char.IsLetterOrDigit(line[i - 1])) i--;
                    while (i > 0 && Char.IsLetterOrDigit(line[i - 1])) i--;
                    _Column = i;
                    return;
                }
                _Column -= _Column >= 2 && Char.IsSurrogatePair(line, _Column - 2) ? 2 : 1;
                return;
            }
            if (_Column >= line.Length)
            {
                if (_Row < _Lines.Count - 1)
                {
                    _Row++;
                    _Column = 0;
                }
                return;
            }
            if (word)
            {
                int i = _Column;
                while (i < line.Length && Char.IsLetterOrDigit(line[i])) i++;
                while (i < line.Length && !Char.IsLetterOrDigit(line[i])) i++;
                _Column = i;
                return;
            }
            _Column += Char.IsSurrogatePair(line, _Column) ? 2 : 1;
        }

        private void MoveVertical(int delta)
        {
            _LastEdit = _EditNone;
            if (_PreferredColumn < 0) _PreferredColumn = ColumnOf(_Lines[_Row], _Column);
            int row = Math.Clamp(_Row + delta, 0, _Lines.Count - 1);
            if (row == _Row)
            {
                _Column = delta < 0 ? 0 : _Lines[_Row].Length;
                return;
            }
            if (Math.Abs(delta) > 1) _Top = Math.Clamp(_Top + delta, 0, Math.Max(0, _Lines.Count - 1));
            _Row = row;
            _Column = IndexAtColumn(_Lines[_Row], _PreferredColumn);
        }

        private static int ColumnOf(string line, int index)
        {
            return TextFit.Width(line.Substring(0, Math.Clamp(index, 0, line.Length)));
        }

        private static int IndexAtColumn(string line, int column)
        {
            int x = 0;
            int i = 0;
            while (i < line.Length)
            {
                int next = Char.IsSurrogatePair(line, i) ? i + 2 : i + 1;
                int w = Math.Max(1, TextFit.Width(line.Substring(i, next - i)));
                if (x + w > column) return i;
                x += w;
                i = next;
            }
            return line.Length;
        }

        private bool BlockCommentBefore(int row)
        {
            bool inComment = false;
            for (int r = 0; r < row && r < _Lines.Count; r++) Highlight(_Lines[r], ref inComment);
            return inComment;
        }

        private CellStyle[] Highlight(string line, ref bool inComment)
        {
            CellStyle[] styles = new CellStyle[line.Length];
            int i = 0;
            while (i < line.Length)
            {
                if (inComment)
                {
                    int close = line.IndexOf("*/", i, StringComparison.Ordinal);
                    int end = close < 0 ? line.Length : close + 2;
                    Fill(styles, i, end, CommentStyle);
                    if (close >= 0) inComment = false;
                    i = end;
                    continue;
                }
                char c = line[i];
                if (c == '/' && i + 1 < line.Length && line[i + 1] == '/')
                {
                    Fill(styles, i, line.Length, CommentStyle);
                    break;
                }
                if (c == '/' && i + 1 < line.Length && line[i + 1] == '*')
                {
                    inComment = true;
                    Fill(styles, i, i + 2, CommentStyle);
                    i += 2;
                    continue;
                }
                if (c == '"')
                {
                    int end = i + 1;
                    while (end < line.Length && line[end] != '"') end += line[end] == '\\' ? 2 : 1;
                    end = Math.Min(line.Length, end + 1);
                    int after = end;
                    while (after < line.Length && line[after] == ' ') after++;
                    bool isKey = after < line.Length && line[after] == ':';
                    Fill(styles, i, end, isKey ? KeyStyle : StringStyle);
                    if (!isKey) MarkPlaceholders(line, i, end, styles);
                    i = end;
                    continue;
                }
                if (c == '-' || Char.IsDigit(c))
                {
                    int end = i + 1;
                    while (end < line.Length && (Char.IsDigit(line[end]) || ".eE+-".IndexOf(line[end]) >= 0)) end++;
                    Fill(styles, i, end, NumberStyle);
                    i = end;
                    continue;
                }
                if (Char.IsLetter(c))
                {
                    int end = i + 1;
                    while (end < line.Length && Char.IsLetter(line[end])) end++;
                    string word = line.Substring(i, end - i);
                    Fill(styles, i, end, word == "true" || word == "false" || word == "null" ? LiteralStyle : TextStyle);
                    i = end;
                    continue;
                }
                styles[i] = TextStyle;
                i++;
            }
            return styles;
        }

        private void MarkPlaceholders(string line, int start, int end, CellStyle[] styles)
        {
            int at = line.IndexOf("{{", start, StringComparison.Ordinal);
            while (at >= 0 && at < end)
            {
                int close = line.IndexOf("}}", at + 2, StringComparison.Ordinal);
                if (close < 0 || close + 2 > end) break;
                Fill(styles, at, close + 2, PlaceholderStyle);
                at = line.IndexOf("{{", close + 2, StringComparison.Ordinal);
            }
        }

        private static void Fill(CellStyle[] styles, int start, int end, CellStyle style)
        {
            for (int i = Math.Max(0, start); i < end && i < styles.Length; i++) styles[i] = style;
        }
    }
}
