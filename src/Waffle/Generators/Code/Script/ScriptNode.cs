namespace Waffle.Generators.Code.Script
{
    using System.Collections.Generic;

    /// <summary>
    /// A statement or an expression. ScriptNodeEnum says what the parts mean.
    /// </summary>
    internal sealed class ScriptNode
    {
        internal ScriptNodeEnum Kind { get; }

        internal string Text { get; }

        internal object? Value { get; }

        internal int Line { get; }

        internal List<ScriptNode> Children { get; } = new List<ScriptNode>();

        internal List<ScriptNode> Body { get; } = new List<ScriptNode>();

        internal List<ScriptNode> Otherwise { get; } = new List<ScriptNode>();

        internal ScriptNode(ScriptNodeEnum kind, string text, object? value, int line, params ScriptNode[] children)
        {
            Kind = Guard.Defined(kind);
            Text = text;
            Value = value;
            Line = Guard.AtLeastZero(line);
            Children.AddRange(children);
        }
    }
}
