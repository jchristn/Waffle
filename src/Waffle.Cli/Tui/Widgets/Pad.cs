namespace Waffle.Cli.Tui.Widgets
{
    using System;
    using System.Runtime.CompilerServices;
    using TUIKit.Widgets;

    /// <summary>
    /// Wraps widgets so their content keeps one column of space from the frame on the left and on the right.
    /// </summary>
    public static class Pad
    {
        /// <summary>
        /// Columns of space on each side.
        /// </summary>
        public const int Columns = 1;

        private static readonly ConditionalWeakTable<IWidget, IWidget> _Wrappers = new ConditionalWeakTable<IWidget, IWidget>();

        /// <summary>
        /// The widget with one column of space on each side. A framed stack is returned unchanged, since it frames its
        /// own children; so is a widget that is already padded. The wrapper takes the same part in focus as the widget:
        /// none, a focusable leaf, or a focus container. The same widget always gets the same wrapper, so a stack method
        /// that takes a child (Focus, Remove) can be called with <c>Pad.Of(child)</c>.
        /// </summary>
        /// <param name="widget">Widget. Not null.</param>
        /// <returns>The padded widget.</returns>
        /// <exception cref="ArgumentNullException">Widget is null.</exception>
        public static IWidget Of(IWidget widget)
        {
            ArgumentNullException.ThrowIfNull(widget);
            if (widget is FramedStack || widget is PaddedView || widget is PaddedLeaf || widget is PaddedContainer) return widget;
            return _Wrappers.GetValue(widget, Wrap);
        }

        private static IWidget Wrap(IWidget widget)
        {
            if (widget is IFocusContainer) return new PaddedContainer(widget);
            if (widget is IFocusable) return new PaddedLeaf(widget);
            return new PaddedView(widget);
        }
    }
}
