namespace Waffle.Generators.Code.Script
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Runtime.CompilerServices;

    /// <summary>
    /// Runs a script by walking over its nodes. It knows numbers, texts, lists, tuples, dicts, sets and the functions of
    /// ScriptLibrary, and nothing of the computer: no files, processes, network, clock or .NET types can be reached.
    /// Every step, copied item and call counts as work, and the work, the length of texts and lists, the size of numbers
    /// and the depth of calls are limited, so a run always ends. Not thread safe.
    /// </summary>
    internal sealed class ScriptInterpreter
    {
        internal const int MaxText = 100000;
        internal const int MaxItems = 200000;
        internal const int MaxDepth = 900;

        private readonly ScriptScope _Global = new ScriptScope(null);
        private readonly ScriptLibrary _Library;
        private readonly long _MaxWork;
        private readonly Stopwatch _Time = Stopwatch.StartNew();
        private long _Work = 0;
        private long _NextLook = 0;
        private int _Depth = 0;
        private object? _Result = null;

        internal ScriptInterpreter(long maxWork)
        {
            _MaxWork = maxWork;
            _Library = new ScriptLibrary(this);
        }

        // Run the program and then call one of its functions.
        internal object? Run(List<ScriptNode> program, string function, List<object?> arguments)
        {
            try
            {
                _Global.Set("__name__", "script");
                Block(program, _Global);
                object? f;
                if (!_Global.Find(function, out f) || f is not ScriptFunction call || call.Node == null) throw new ScriptException("there is no function " + function);
                object? ret = Invoke(call, arguments, null);
                Shallow(ret);
                return ret;
            }
            catch (InsufficientExecutionStackException e)
            {
                throw new ScriptException("the calls or values are nested too deeply", e);
            }
            catch (OverflowException e)
            {
                throw new ScriptException("a number is too large", e);
            }
        }

        // A result is read outside of the limits of the run, so it must not be nested without end.
        private static void Shallow(object? result)
        {
            List<object?> level = new List<object?> { result };
            for (int depth = 0; level.Count > 0; depth++)
            {
                if (depth > 100) throw new ScriptException("the result is nested too deeply");
                level = level.SelectMany(v => v is ScriptDict d ? d.Items().Select(i => i.Value) : ScriptValues.Sequence(v) ?? Array.Empty<object?>()).Where(v => v is ScriptDict || ScriptValues.Sequence(v) != null).Distinct(ReferenceEqualityComparer.Instance).ToList();
            }
        }

        internal void Work(long amount)
        {
            _Work += amount;
            if (_Work > _MaxWork) throw new ScriptException("the run was stopped after " + _MaxWork + " steps");
            if (_Work < _NextLook) return;
            _NextLook = _Work + 20000;
            // The work ends every run long before this; it is a second safeguard.
            if (_Time.Elapsed > TimeSpan.FromSeconds(30)) throw new ScriptException("the run took too long");
        }

        internal void Room(long items)
        {
            if (items > MaxItems) throw new ScriptException("a list, dict or set is too long");
            Work(items);
        }

        // Counts everything inside a value, before something goes through all of it. Lists can hold the same list many
        // times, so a value can be far larger than the memory it takes.
        internal void Weigh(object? v)
        {
            IReadOnlyList<object?>? items = ScriptValues.Sequence(v);
            if (items == null && v is not ScriptDict) return;
            RuntimeHelpers.EnsureSufficientExecutionStack();
            Work(1);
            if (items != null)
            {
                Work(items.Count);
                foreach (object? item in items) Weigh(item);
                return;
            }
            foreach (KeyValuePair<object?, object?> item in ((ScriptDict)v!).Items())
            {
                Work(1);
                Weigh(item.Value);
            }
        }

        // The items of anything a loop can go through, counted as work.
        internal IEnumerable<object?> Each(object? v)
        {
            switch (v)
            {
                case List<object?> l:
                    // By position, so that a loop sees changes of its list as in Python.
                    for (int i = 0; i < l.Count; i++)
                    {
                        Work(1);
                        yield return l[i];
                    }
                    break;
                case object?[] t:
                    foreach (object? item in t)
                    {
                        Work(1);
                        yield return item;
                    }
                    break;
                case string s:
                    foreach (char c in s)
                    {
                        Work(1);
                        yield return c.ToString();
                    }
                    break;
                case ScriptRange r:
                    for (long i = 0; i < r.Count; i++)
                    {
                        Work(1);
                        yield return r.Start + i * r.Step;
                    }
                    break;
                case ScriptDict d:
                    Work(d.Count);
                    foreach (KeyValuePair<object?, object?> item in d.Items())
                    {
                        yield return item.Key;
                        if (d.Count != 0 && !d.Find(item.Key, out _)) throw new ScriptException("a " + ScriptValues.Type(d) + " changed during a loop over it");
                    }
                    break;
                default:
                    throw new ScriptException("a " + ScriptValues.Type(v) + " has no items");
            }
        }

        internal List<object?> ToList(object? v)
        {
            List<object?> ret = new List<object?>();
            foreach (object? item in Each(v))
            {
                if (ret.Count >= MaxItems) throw new ScriptException("a list is too long");
                ret.Add(item);
            }
            return ret;
        }

        internal object? Invoke(object? callee, List<object?> arguments, Dictionary<string, object?>? named)
        {
            Work(5);
            if (callee is not ScriptFunction f) throw new ScriptException("a " + ScriptValues.Type(callee) + " cannot be called");
            if (f.Node == null) return f.Method ? _Library.Method(f.Target, f.Name, arguments, named) : _Library.Function(f.Name, arguments, named);
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (++_Depth > MaxDepth) throw new ScriptException("more than " + MaxDepth + " calls inside each other");
            List<ScriptNode> parameters = f.Node.Children;
            if (arguments.Count > parameters.Count) throw new ScriptException(f.Name + " takes " + parameters.Count + " arguments, not " + arguments.Count);
            ScriptScope scope = new ScriptScope(f.Scope);
            int used = 0;
            for (int i = 0; i < parameters.Count; i++)
            {
                object? value;
                int fallback = i - (parameters.Count - f.Defaults.Count);
                if (i < arguments.Count) value = arguments[i];
                else if (named != null && named.TryGetValue(parameters[i].Text, out value)) used++;
                else if (fallback >= 0) value = f.Defaults[fallback];
                else throw new ScriptException(f.Name + " needs the argument " + parameters[i].Text);
                scope.Set(parameters[i].Text, value);
            }
            if (named != null && used != named.Count) throw new ScriptException(f.Name + " got a named argument that it does not have or that was given twice");
            object? ret = null;
            if (f.Node.Kind == ScriptNodeEnum.Lambda) ret = Value(f.Node.Body[0], scope);
            else if (Block(f.Node.Body, scope) == ScriptFlowEnum.Return) ret = _Result;
            _Depth--;
            return ret;
        }

        private ScriptFlowEnum Block(List<ScriptNode> body, ScriptScope scope)
        {
            foreach (ScriptNode node in body)
            {
                ScriptFlowEnum flow = Statement(node, scope);
                if (flow != ScriptFlowEnum.Next) return flow;
            }
            return ScriptFlowEnum.Next;
        }

        private ScriptFlowEnum Statement(ScriptNode node, ScriptScope scope)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            Work(1);
            switch (node.Kind)
            {
                case ScriptNodeEnum.Expression:
                    Value(node.Children[0], scope);
                    return ScriptFlowEnum.Next;
                case ScriptNodeEnum.Assign:
                    object? value = Value(node.Children[^1], scope);
                    for (int i = 0; i < node.Children.Count - 1; i++) Assign(node.Children[i], value, scope);
                    return ScriptFlowEnum.Next;
                case ScriptNodeEnum.Change:
                    Change(node, scope);
                    return ScriptFlowEnum.Next;
                case ScriptNodeEnum.If:
                    return Block(ScriptValues.True(Value(node.Children[0], scope)) ? node.Body : node.Otherwise, scope);
                case ScriptNodeEnum.While:
                    while (ScriptValues.True(Value(node.Children[0], scope)))
                    {
                        Work(1);
                        ScriptFlowEnum flow = Block(node.Body, scope);
                        if (flow == ScriptFlowEnum.Break) return ScriptFlowEnum.Next;
                        if (flow == ScriptFlowEnum.Return) return flow;
                    }
                    return Block(node.Otherwise, scope);
                case ScriptNodeEnum.For:
                    foreach (object? item in Each(Value(node.Children[1], scope)))
                    {
                        Assign(node.Children[0], item, scope);
                        ScriptFlowEnum flow = Block(node.Body, scope);
                        if (flow == ScriptFlowEnum.Break) return ScriptFlowEnum.Next;
                        if (flow == ScriptFlowEnum.Return) return flow;
                    }
                    return Block(node.Otherwise, scope);
                case ScriptNodeEnum.Function:
                    scope.Set(node.Text, Function(node, scope));
                    return ScriptFlowEnum.Next;
                case ScriptNodeEnum.Return:
                    _Result = Value(node.Children[0], scope);
                    return ScriptFlowEnum.Return;
                case ScriptNodeEnum.Break: return ScriptFlowEnum.Break;
                case ScriptNodeEnum.Continue: return ScriptFlowEnum.Continue;
                case ScriptNodeEnum.Outer:
                    foreach (string name in node.Text.Split(',')) scope.Outer(name);
                    return ScriptFlowEnum.Next;
                case ScriptNodeEnum.Delete:
                    _Library.Delete(Value(node.Children[0].Children[0], scope), Key(node.Children[0].Children[1], scope));
                    return ScriptFlowEnum.Next;
                default: return ScriptFlowEnum.Next;
            }
        }

        private ScriptFunction Function(ScriptNode node, ScriptScope scope)
        {
            ScriptFunction ret = new ScriptFunction(node, scope);
            foreach (ScriptNode p in node.Children.Where(p => p.Children.Count > 0)) ret.Defaults.Add(Value(p.Children[0], scope));
            return ret;
        }

        private void Assign(ScriptNode target, object? value, ScriptScope scope)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (target.Kind == ScriptNodeEnum.Name)
            {
                scope.Set(target.Text, value);
                return;
            }
            if (target.Kind == ScriptNodeEnum.Index)
            {
                _Library.Store(Value(target.Children[0], scope), Key(target.Children[1], scope), value);
                return;
            }
            List<object?> parts = ToList(value);
            int star = target.Children.FindIndex(c => c.Kind == ScriptNodeEnum.Star);
            if (star >= 0 && parts.Count >= target.Children.Count - 1)
            {
                int rest = parts.Count - target.Children.Count + 1;
                List<object?> held = parts.GetRange(star, rest);
                parts.RemoveRange(star, rest);
                parts.Insert(star, held);
            }
            if (parts.Count != target.Children.Count) throw new ScriptException("line " + target.Line + ": " + parts.Count + " values for " + target.Children.Count + " names");
            for (int i = 0; i < parts.Count; i++) Assign(i == star ? target.Children[i].Children[0] : target.Children[i], parts[i], scope);
        }

        private void Change(ScriptNode node, ScriptScope scope)
        {
            ScriptNode target = node.Children[0];
            if (target.Kind == ScriptNodeEnum.Name)
            {
                scope.Set(target.Text, _Library.Change(node.Text, Value(target, scope), Value(node.Children[1], scope)));
                return;
            }
            object? holder = Value(target.Children[0], scope);
            object? key = Key(target.Children[1], scope);
            object? old = _Library.Item(holder, key);
            _Library.Store(holder, key, _Library.Change(node.Text, old, Value(node.Children[1], scope)));
        }

        // An index, or a slice as an array of three inside a node of its own kind.
        private object? Key(ScriptNode node, ScriptScope scope)
        {
            if (node.Kind != ScriptNodeEnum.Slice) return Value(node, scope);
            return new ScriptSlice(Value(node.Children[0], scope), Value(node.Children[1], scope), Value(node.Children[2], scope));
        }

        private object? Value(ScriptNode node, ScriptScope scope)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            Work(1);
            switch (node.Kind)
            {
                case ScriptNodeEnum.Number:
                case ScriptNodeEnum.Text:
                case ScriptNodeEnum.Constant: return node.Value;
                case ScriptNodeEnum.Name:
                    object? found;
                    if (scope.Find(node.Text, out found)) return found;
                    if (ScriptLibrary.Functions.Contains(node.Text)) return new ScriptFunction(node.Text);
                    throw new ScriptException("line " + node.Line + ": the name " + node.Text + " is not defined");
                case ScriptNodeEnum.List: return Values(node.Children, scope);
                case ScriptNodeEnum.Tuple: return Values(node.Children, scope).ToArray();
                case ScriptNodeEnum.Dict:
                    ScriptDict dict = new ScriptDict(false);
                    for (int i = 0; i < node.Children.Count; i += 2) dict.Set(Value(node.Children[i], scope), Value(node.Children[i + 1], scope));
                    return dict;
                case ScriptNodeEnum.Set:
                    ScriptDict set = new ScriptDict(true);
                    foreach (object? v in Values(node.Children, scope)) set.Set(v, null);
                    return set;
                case ScriptNodeEnum.Named:
                    object? named = Value(node.Children[1], scope);
                    scope.Set(node.Children[0].Text, named);
                    return named;
                case ScriptNodeEnum.Unary: return _Library.Unary(node.Text, Value(node.Children[0], scope));
                case ScriptNodeEnum.Binary:
                    object? left = Value(node.Children[0], scope);
                    return _Library.Binary(node.Text, left, Value(node.Children[1], scope));
                case ScriptNodeEnum.Compare: return Compare(node, scope);
                case ScriptNodeEnum.And:
                case ScriptNodeEnum.Or:
                    object? last = null;
                    foreach (ScriptNode c in node.Children)
                    {
                        last = Value(c, scope);
                        if (ScriptValues.True(last) == (node.Kind == ScriptNodeEnum.Or)) break;
                    }
                    return last;
                case ScriptNodeEnum.Choice: return Value(ScriptValues.True(Value(node.Children[1], scope)) ? node.Children[0] : node.Children[2], scope);
                case ScriptNodeEnum.Attribute: return new ScriptFunction(node.Text, Value(node.Children[0], scope));
                case ScriptNodeEnum.Index:
                    object? holder = Value(node.Children[0], scope);
                    return _Library.Item(holder, Key(node.Children[1], scope));
                case ScriptNodeEnum.Lambda: return Function(node, scope);
                case ScriptNodeEnum.Comprehension: return Comprehension(node, scope);
                case ScriptNodeEnum.Call: return Call(node, scope);
                default: throw new ScriptException("line " + node.Line + ": this has no value");
            }
        }

        private List<object?> Values(List<ScriptNode> nodes, ScriptScope scope)
        {
            List<object?> ret = new List<object?>();
            foreach (ScriptNode n in nodes)
            {
                if (n.Kind == ScriptNodeEnum.Star) ret.AddRange(ToList(Value(n.Children[0], scope)));
                else ret.Add(Value(n, scope));
            }
            return ret;
        }

        private object? Call(ScriptNode node, ScriptScope scope)
        {
            object? callee = Value(node.Children[0], scope);
            List<object?> arguments = new List<object?>();
            Dictionary<string, object?>? named = null;
            foreach (ScriptNode a in node.Children.Skip(1))
            {
                if (a.Kind == ScriptNodeEnum.Keyword)
                {
                    named ??= new Dictionary<string, object?>(StringComparer.Ordinal);
                    named[a.Text] = Value(a.Children[0], scope);
                }
                else if (a.Kind == ScriptNodeEnum.Star) arguments.AddRange(ToList(Value(a.Children[0], scope)));
                else if (named != null) throw new ScriptException("line " + node.Line + ": an argument without a name follows one with a name");
                else arguments.Add(Value(a, scope));
            }
            return Invoke(callee, arguments, named);
        }

        private bool Compare(ScriptNode node, ScriptScope scope)
        {
            string[] signs = node.Text.Split(',');
            object? left = Value(node.Children[0], scope);
            for (int i = 0; i < signs.Length; i++)
            {
                object? right = Value(node.Children[i + 1], scope);
                if (!_Library.Compare(signs[i], left, right)) return false;
                left = right;
            }
            return true;
        }

        private object? Comprehension(ScriptNode node, ScriptScope scope)
        {
            List<object?> list = new List<object?>();
            ScriptDict dict = new ScriptDict(node.Text == "set");
            Fill(node, 0, new ScriptScope(scope), s =>
            {
                object? first = Value(node.Children[0], s);
                if (node.Text == "dict") dict.Set(first, Value(node.Children[1], s));
                else if (node.Text == "set") dict.Set(first, null);
                else list.Add(first);
                if (list.Count > MaxItems) throw new ScriptException("a list is too long");
            });
            return node.Text == "dict" || node.Text == "set" ? dict : list;
        }

        private void Fill(ScriptNode node, int loop, ScriptScope scope, Action<ScriptScope> add)
        {
            if (loop == node.Body.Count)
            {
                add(scope);
                return;
            }
            RuntimeHelpers.EnsureSufficientExecutionStack();
            ScriptNode f = node.Body[loop];
            foreach (object? item in Each(Value(f.Children[1], scope)))
            {
                Assign(f.Children[0], item, scope);
                if (f.Children.Skip(2).All(c => ScriptValues.True(Value(c, scope)))) Fill(node, loop + 1, scope, add);
            }
        }
    }
}
