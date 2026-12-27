namespace Waffle.Generators.Code.Script
{
    using System.Collections.Generic;

    /// <summary>
    /// Something a script can call: a function or lambda of the script (Node and Scope), a built-in function (Name), or a
    /// method of a value (Name and Target).
    /// </summary>
    internal sealed class ScriptFunction
    {
        internal string Name { get; }

        internal ScriptNode? Node { get; }

        internal ScriptScope? Scope { get; }

        internal object? Target { get; }

        internal bool Method { get; }

        /// <summary>
        /// Values of the last parameters, worked out when the function was made.
        /// </summary>
        internal List<object?> Defaults { get; } = new List<object?>();

        internal ScriptFunction(ScriptNode node, ScriptScope scope)
        {
            Name = node.Text;
            Node = node;
            Scope = scope;
        }

        internal ScriptFunction(string name)
        {
            Name = name;
        }

        internal ScriptFunction(string name, object? target)
        {
            Name = name;
            Target = target;
            Method = true;
        }
    }
}
