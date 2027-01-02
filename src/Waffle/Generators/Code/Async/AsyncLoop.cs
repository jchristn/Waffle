namespace Waffle.Generators.Code.Async
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Runs an asynchronous program in simulated time and writes down what it prints, with the order of Node.js or of asyncio:
    /// the queue of what is ready goes first, in order, and timers follow. One loop runs one program. Not thread safe.
    /// </summary>
    internal sealed class AsyncLoop
    {
        private readonly List<List<AsyncStep>> _Functions;
        private readonly bool _Python;
        private readonly Queue<Action> _Ready = new Queue<Action>();
        private readonly List<KeyValuePair<int, Action>> _Timers = new List<KeyValuePair<int, Action>>();
        private readonly Dictionary<int, AsyncPromise> _Started = new Dictionary<int, AsyncPromise>();
        private readonly List<int> _Moments = new List<int>();
        private int _Now = 0;

        /// <summary>
        /// Words in the order in which they are printed.
        /// </summary>
        internal List<string> Printed { get; } = new List<string>();

        /// <summary>
        /// Whether two timers end so close together that the speed of a computer could change their order.
        /// </summary>
        internal bool Close
        {
            get
            {
                List<int> sorted = _Moments.OrderBy(m => m).ToList();
                return sorted.Zip(sorted.Skip(1)).Any(p => p.Second - p.First < 10);
            }
        }

        /// <param name="functions">Bodies. The first is main.</param>
        /// <param name="python">asyncio, or Node.js when false.</param>
        internal AsyncLoop(List<List<AsyncStep>> functions, bool python)
        {
            _Functions = functions;
            _Python = python;
        }

        /// <summary>
        /// Runs the program. In JavaScript, the words of last are printed by the script itself, after it called main.
        /// </summary>
        internal void Run(List<string> last)
        {
            bool stop = false;
            AsyncPromise main = Start(0);
            if (_Python) main.Waiters.Add(() => stop = true);
            Printed.AddRange(last);
            while (!stop && (_Ready.Count > 0 || _Timers.Count > 0))
            {
                // asyncio runs what is ready in rounds, and ends after the round in which it learns that main is done.
                for (int left = _Ready.Count; left > 0; left--) _Ready.Dequeue()();
                if (stop || _Ready.Count > 0 || _Timers.Count < 1) continue;
                KeyValuePair<int, Action> next = _Timers.MinBy(t => t.Key);
                _Timers.Remove(next);
                _Now = next.Key;
                next.Value();
            }
        }

        private AsyncPromise Start(int function)
        {
            AsyncPromise ret = new AsyncPromise();
            IEnumerator<AsyncPromise?> body = Body(_Functions[function]).GetEnumerator();
            void Step()
            {
                if (!body.MoveNext()) Finish(ret);
                else if (body.Current == null || body.Current.Done) _Ready.Enqueue(Step);
                else body.Current.Waiters.Add(Step);
            }
            // A coroutine becomes a task that runs later; an async function runs at once up to its first await.
            if (_Python) _Ready.Enqueue(Step);
            else Step();
            return ret;
        }

        private void Finish(AsyncPromise promise)
        {
            promise.Done = true;
            foreach (Action waiter in promise.Waiters) _Ready.Enqueue(waiter);
        }

        private void After(int delay, Action action)
        {
            // Among equal moments MinBy takes the first one added, as the real loops do for equal delays.
            _Timers.Add(new KeyValuePair<int, Action>(_Now + delay, action));
            if (delay > 0) _Moments.Add(_Now + delay);
        }

        private IEnumerable<AsyncPromise?> Body(List<AsyncStep> steps)
        {
            foreach (AsyncStep s in steps)
            {
                switch (s.Kind)
                {
                    case AsyncStepEnum.Print:
                        Printed.Add(s.Word!);
                        break;
                    case AsyncStepEnum.Timer:
                        After(s.Delay, () => Printed.Add(s.Word!));
                        break;
                    case AsyncStepEnum.Then:
                        _Ready.Enqueue(() => Printed.Add(s.Word!));
                        break;
                    case AsyncStepEnum.Yield:
                        yield return null;
                        break;
                    case AsyncStepEnum.Sleep:
                        AsyncPromise wake = new AsyncPromise();
                        After(s.Delay, () => Finish(wake));
                        yield return wake;
                        break;
                    case AsyncStepEnum.Start:
                        _Started[s.Functions[0]] = Start(s.Functions[0]);
                        break;
                    case AsyncStepEnum.Join:
                        // A finished task is not waited for in Python; await in JavaScript always gives way once.
                        if (!_Python || !_Started[s.Functions[0]].Done) yield return _Started[s.Functions[0]];
                        break;
                    case AsyncStepEnum.Call:
                        if (!_Python) yield return Start(s.Functions[0]);
                        else foreach (AsyncPromise? p in Body(_Functions[s.Functions[0]])) yield return p;
                        break;
                    default:
                        AsyncPromise all = new AsyncPromise();
                        List<AsyncPromise> parts = s.Functions.Select(Start).ToList();
                        int open = parts.Count;
                        foreach (AsyncPromise part in parts)
                        {
                            void Count()
                            {
                                if (--open == 0) Finish(all);
                            }
                            if (part.Done) _Ready.Enqueue(Count);
                            else part.Waiters.Add(Count);
                        }
                        yield return all;
                        break;
                }
            }
        }
    }
}
