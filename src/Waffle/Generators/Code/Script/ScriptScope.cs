namespace Waffle.Generators.Code.Script
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The variables of a function call, with the scope in which the function was made.
    /// </summary>
    internal sealed class ScriptScope
    {
        private readonly Dictionary<string, object?> _Values = new Dictionary<string, object?>(StringComparer.Ordinal);
        private readonly HashSet<string> _Outer = new HashSet<string>(StringComparer.Ordinal);
        private readonly ScriptScope? _Parent;

        internal ScriptScope(ScriptScope? parent)
        {
            _Parent = parent;
        }

        internal void Outer(string name)
        {
            _Outer.Add(name);
        }

        internal bool Find(string name, out object? value)
        {
            for (ScriptScope? s = this; s != null; s = s._Parent)
                if (s._Values.TryGetValue(name, out value)) return true;
            value = null;
            return false;
        }

        internal void Set(string name, object? value)
        {
            if (_Outer.Contains(name))
            {
                for (ScriptScope? s = _Parent; s != null; s = s._Parent)
                {
                    if (!s._Values.ContainsKey(name) && s._Parent != null) continue;
                    s._Values[name] = value;
                    return;
                }
            }
            _Values[name] = value;
        }
    }
}
