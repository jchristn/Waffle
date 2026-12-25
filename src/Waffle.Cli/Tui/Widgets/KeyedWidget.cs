namespace Waffle.Cli.Tui.Widgets
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using TUIKit;
    using TUIKit.Input;
    using TUIKit.Theming;
    using TUIKit.Widgets;

    /// <summary>
    /// Wraps a focusable leaf widget (such as a data table) and handles a few screen keys before it, so a screen can
    /// bind letters like "d" or "c" that are active only while that widget has focus.
    /// </summary>
    public sealed class KeyedWidget : IWidget, IFocusable, IFocusAware, IMouseAware, IThemeable, IKeyHintSource
    {
        private readonly IWidget _Inner;
        private readonly List<KeyedAction> _Actions = new List<KeyedAction>();

        /// <summary>
        /// The wrapped widget.
        /// </summary>
        public IWidget Inner
        {
            get { return _Inner; }
        }

        /// <summary>
        /// The keys, in the order they were added.
        /// </summary>
        public IReadOnlyList<KeyedAction> Actions
        {
            get { return _Actions; }
        }

        /// <summary>
        /// True while this widget has focus.
        /// </summary>
        public bool IsFocused { get; private set; } = false;

        /// <summary>
        /// Wrap a widget.
        /// </summary>
        /// <param name="inner">The widget. Should be focusable.</param>
        /// <exception cref="ArgumentNullException">Inner is null.</exception>
        public KeyedWidget(IWidget inner)
        {
            ArgumentNullException.ThrowIfNull(inner);
            _Inner = inner;
        }

        /// <summary>
        /// Add a key.
        /// </summary>
        /// <param name="keys">Chord text, for example "d".</param>
        /// <param name="description">What it does.</param>
        /// <param name="action">Action.</param>
        /// <returns>This widget.</returns>
        public KeyedWidget On(string keys, string description, Action action)
        {
            return On(keys, description, action, true);
        }

        /// <summary>
        /// Add a key, optionally without a status bar hint.
        /// </summary>
        /// <param name="keys">Chord text, for example "delete".</param>
        /// <param name="description">What it does.</param>
        /// <param name="action">Action.</param>
        /// <param name="showHint">False to leave it out of the hints.</param>
        /// <returns>This widget.</returns>
        public KeyedWidget On(string keys, string description, Action action, bool showHint)
        {
            CliGuard.NotNull(keys, nameof(keys));
            CliGuard.NotNull(description, nameof(description));
            CliGuard.NotNull(action, nameof(action));
            _Actions.Add(new KeyedAction(keys, description, action) { ShowHint = showHint });
            return this;
        }

        /// <inheritdoc />
        public bool HandleKey(KeyEvent key)
        {
            KeyChord chord = ChordOf(key);
            foreach (KeyedAction a in _Actions)
            {
                if (a.Chord.Equals(chord))
                {
                    a.Action();
                    return true;
                }
            }
            return _Inner is IFocusable f && f.HandleKey(key);
        }

        /// <summary>
        /// The chord of a key, with an upper-case letter read as Shift and the letter (terminals send "S", not
        /// Shift+s), so "shift+s" matches it and "s" does not.
        /// </summary>
        /// <param name="key">Key.</param>
        /// <returns>Chord.</returns>
        public static KeyChord ChordOf(KeyEvent key)
        {
            if (key.Code == KeyCode.Character && key.Rune > 0 && key.Rune < 0x10000 && Char.IsUpper((char)key.Rune))
                return new KeyChord(KeyCode.Character, key.Rune, key.Modifiers | KeyModifiers.Shift);
            return KeyChord.FromKeyEvent(key);
        }

        /// <inheritdoc />
        public void OnFocusChanged(bool focused)
        {
            IsFocused = focused;
            if (_Inner is IFocusAware a) a.OnFocusChanged(focused);
        }

        /// <inheritdoc />
        public bool HandleMouse(MouseEvent mouse)
        {
            CliGuard.NotNull(mouse, nameof(mouse));
            return _Inner is IMouseAware m && m.HandleMouse(mouse);
        }

        /// <inheritdoc />
        public void ApplyTheme(Theme theme)
        {
            CliGuard.NotNull(theme, nameof(theme));
            if (_Inner is IThemeable t) t.ApplyTheme(theme);
        }

        /// <inheritdoc />
        public IReadOnlyList<KeyHint>? GetKeyHints()
        {
            List<KeyHint> hints = new List<KeyHint>();
            foreach (KeyedAction a in _Actions.Where(x => x.ShowHint)) hints.Add(new KeyHint(a.Chord, a.Description));
            if (_Inner is IKeyHintSource s)
            {
                IReadOnlyList<KeyHint>? inner = s.GetKeyHints();
                if (inner != null) hints.AddRange(inner);
            }
            return hints;
        }

        /// <inheritdoc />
        public Size Measure(Size available)
        {
            return _Inner.Measure(available);
        }

        /// <inheritdoc />
        public void Render(ISurface surface)
        {
            CliGuard.NotNull(surface, nameof(surface));
            _Inner.Render(surface);
        }
    }
}
