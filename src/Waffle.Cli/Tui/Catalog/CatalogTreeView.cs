namespace Waffle.Cli.Tui.Catalog
{
    using System;
    using TUIKit;
    using TUIKit.Input;
    using TUIKit.Widgets;

    /// <summary>
    /// A tree of dimensions and templates that reports selection changes and activates templates on Enter.
    /// </summary>
    public class CatalogTreeView : IWidget, IFocusable, IMouseAware
    {
        private readonly CatalogNode _Root;
        private readonly Tree<CatalogNode> _Tree;
        private CatalogNode? _LastSelected;

        /// <summary>
        /// Raised when the selected node changes.
        /// </summary>
        public event Action<CatalogNode>? SelectionChanged;

        /// <summary>
        /// Raised when Enter is pressed on a template node.
        /// </summary>
        public event Action<CatalogNode>? Activated;

        /// <summary>
        /// The tree's root.
        /// </summary>
        public CatalogNode RootNode
        {
            get { return _Root; }
        }

        /// <summary>
        /// The selected node.
        /// </summary>
        public CatalogNode SelectedNode
        {
            get { return _Tree.SelectedNode; }
        }

        /// <summary>
        /// The underlying tree.
        /// </summary>
        public Tree<CatalogNode> Tree
        {
            get { return _Tree; }
        }

        /// <summary>
        /// Build a tree over a root whose children may be replaced later (call <see cref="Refresh"/>).
        /// </summary>
        /// <param name="root">Root node. Not null.</param>
        /// <exception cref="ArgumentNullException">Root is null.</exception>
        public CatalogTreeView(CatalogNode root)
        {
            ArgumentNullException.ThrowIfNull(root);
            _Root = root;
            _Tree = new Tree<CatalogNode>(root, n => n.Children, n => n.Label, n => n.Children.Count > 0);
        }

        /// <summary>
        /// Rebuild after the root's children changed, expanding every dimension when asked.
        /// </summary>
        /// <param name="expandAll">Expand every dimension.</param>
        public void Refresh(bool expandAll)
        {
            _Tree.Invalidate(_Root);
            _Tree.Refresh();
            _Tree.Expand(_Root);
            if (expandAll)
                foreach (CatalogNode d in _Root.Children) _Tree.Expand(d);
            RaiseIfChanged();
        }

        /// <summary>
        /// Expand a node.
        /// </summary>
        /// <param name="node">Node. Not null.</param>
        public void Expand(CatalogNode node)
        {
            CliGuard.NotNull(node, nameof(node));
            _Tree.Expand(node);
        }

        /// <inheritdoc />
        public bool HandleKey(KeyEvent key)
        {
            if (key.Code == KeyCode.Enter && key.Modifiers == KeyModifiers.None)
            {
                CatalogNode node = _Tree.SelectedNode;
                if (node.IsTemplate)
                {
                    Activated?.Invoke(node);
                    return true;
                }
                if (_Tree.IsExpanded(node) && node != _Root) _Tree.Collapse(node);
                else _Tree.Expand(node);
                return true;
            }
            bool handled = _Tree.HandleKey(key);
            if (handled) RaiseIfChanged();
            return handled;
        }

        /// <inheritdoc />
        public bool HandleMouse(MouseEvent mouse)
        {
            CliGuard.NotNull(mouse, nameof(mouse));
            bool handled = _Tree.HandleMouse(mouse);
            if (handled) RaiseIfChanged();
            return handled;
        }

        /// <inheritdoc />
        public Size Measure(Size available)
        {
            return _Tree.Measure(available);
        }

        /// <inheritdoc />
        public void Render(ISurface surface)
        {
            CliGuard.NotNull(surface, nameof(surface));
            _Tree.Render(surface);
        }

        private void RaiseIfChanged()
        {
            CatalogNode current = _Tree.SelectedNode;
            if (ReferenceEquals(current, _LastSelected)) return;
            _LastSelected = current;
            SelectionChanged?.Invoke(current);
        }
    }
}
