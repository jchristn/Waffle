namespace Waffle.Generators.Code.Script
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// A dict, or a set when Values are not used. Items keep the order in which they were added.
    /// </summary>
    internal sealed class ScriptDict
    {
        private readonly Dictionary<string, LinkedListNode<KeyValuePair<object?, object?>>> _Index = new Dictionary<string, LinkedListNode<KeyValuePair<object?, object?>>>(StringComparer.Ordinal);
        private readonly LinkedList<KeyValuePair<object?, object?>> _Items = new LinkedList<KeyValuePair<object?, object?>>();

        internal bool IsSet { get; }

        internal int Count
        {
            get { return _Items.Count; }
        }

        internal ScriptDict(bool isSet)
        {
            IsSet = isSet;
        }

        internal List<KeyValuePair<object?, object?>> Items()
        {
            return _Items.ToList();
        }

        internal bool Find(object? key, out object? value)
        {
            LinkedListNode<KeyValuePair<object?, object?>>? node;
            bool found = _Index.TryGetValue(ScriptValues.Key(key), out node);
            value = found ? node!.Value.Value : null;
            return found;
        }

        internal void Set(object? key, object? value)
        {
            string k = ScriptValues.Key(key);
            LinkedListNode<KeyValuePair<object?, object?>>? node;
            if (_Index.TryGetValue(k, out node)) node.Value = new KeyValuePair<object?, object?>(node.Value.Key, value);
            else _Index[k] = _Items.AddLast(new KeyValuePair<object?, object?>(key, value));
        }

        internal bool Remove(object? key)
        {
            LinkedListNode<KeyValuePair<object?, object?>>? node;
            if (!_Index.Remove(ScriptValues.Key(key), out node)) return false;
            _Items.Remove(node);
            return true;
        }

        internal void Clear()
        {
            _Index.Clear();
            _Items.Clear();
        }
    }
}
