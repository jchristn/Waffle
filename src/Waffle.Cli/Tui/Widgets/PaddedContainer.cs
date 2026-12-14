namespace Waffle.Cli.Tui.Widgets
{
    using TUIKit.Widgets;

    /// <summary>
    /// A focus container (a form, tabs, a tree with a filter) drawn with a column of space on each side; it forwards
    /// focus movement to the container. Create through <see cref="Pad.Of"/>.
    /// </summary>
    public class PaddedContainer : PaddedLeaf, IFocusContainer, IFocusPathNode
    {
        /// <summary>
        /// Wrap a focus container.
        /// </summary>
        /// <param name="inner">Widget. Not null.</param>
        public PaddedContainer(IWidget inner) : base(inner)
        {
        }

        /// <inheritdoc />
        public IFocusable? FocusedLeaf
        {
            get { return Inner is IFocusContainer c ? c.FocusedLeaf : null; }
        }

        /// <inheritdoc />
        public IFocusable? FocusedChild
        {
            get { return Inner as IFocusable; }
        }

        /// <inheritdoc />
        public bool MoveFocus(bool forward)
        {
            return Inner is IFocusContainer c && c.MoveFocus(forward);
        }

        /// <inheritdoc />
        public void FocusEdge(bool first)
        {
            if (Inner is IFocusContainer c) c.FocusEdge(first);
        }
    }
}
