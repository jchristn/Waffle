namespace Waffle.Generators.Code.Async
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Hashing;

    /// <summary>
    /// A random asynchronous program: main and the functions that it starts. The functions call only later ones, and each
    /// is used once. Words are printed once each.
    /// </summary>
    internal sealed class AsyncProgram
    {
        internal static readonly string[] Words = new string[] { "pear", "lime", "plum", "fig", "kiwi", "melon", "grape", "peach", "mango", "apple", "lemon", "cherry", "quince", "papaya", "banana", "olive", "date", "guava", "walnut", "almond", "carrot", "onion", "radish", "pepper", "tomato", "celery", "pumpkin", "spinach", "ginger", "garlic", "barley", "millet" };
        private static readonly string[] _Names = new string[] { "load", "save", "check", "notify", "count", "clean", "merge", "index" };

        internal bool Python { get; }

        internal List<List<AsyncStep>> Functions { get; } = new List<List<AsyncStep>>();

        internal List<string> Names { get; }

        /// <summary>
        /// Words that the script prints after it called main. JavaScript only.
        /// </summary>
        internal List<string> Last { get; } = new List<string>();

        private readonly SeededRandom _Random;
        private readonly int _Level;
        private readonly Queue<string> _Words;

        internal AsyncProgram(SeededRandom random, int level, bool python)
        {
            _Random = random;
            _Level = level;
            Python = python;
            _Words = new Queue<string>(random.Shuffle(Words));
            int helpers = level < 2 ? 2 : level < 4 ? 3 : 4;
            Names = new List<string> { "main" }.Concat(random.Sample(_Names, helpers)).ToList();
            // From level 4 on, the last function is started by another one and not by main.
            int nested = level < 4 ? 0 : 1;
            List<int> own = Enumerable.Range(1, helpers - nested).ToList();
            List<AsyncStep> main = new List<AsyncStep>();
            Functions.Add(main);
            for (int i = 1; i <= helpers; i++) Functions.Add(Helper());
            if (nested > 0)
            {
                List<AsyncStep> host = Functions[random.Pick(own)];
                bool wait = random.Next(2) == 0;
                int at = random.Range(0, host.Count - 1);
                host.Insert(at, new AsyncStep(wait ? AsyncStepEnum.Call : AsyncStepEnum.Start, null, 0, helpers));
                if (!wait && (level < 5 || random.Next(2) == 0)) host.Add(new AsyncStep(AsyncStepEnum.Join, null, 0, helpers));
            }
            if (random.Next(2) == 0) main.Add(Print());
            bool all = level > 1 && random.Next(2) == 0;
            List<int> together = all ? own.Skip(own.Count - 2).ToList() : new List<int>();
            List<int> started = new List<int>();
            foreach (int f in own.Except(together))
            {
                bool call = level > 1 && f < own.Count && random.Next(3) == 0;
                main.Add(new AsyncStep(call ? AsyncStepEnum.Call : AsyncStepEnum.Start, null, 0, f));
                if (!call) started.Add(f);
                if (random.Next(2) == 0) main.Add(Print());
            }
            if (level > 2) main.Add(Small());
            if (all) main.Add(new AsyncStep(AsyncStepEnum.All, null, 0, together.ToArray()));
            else if (main[^1].Kind != AsyncStepEnum.Print) main.Add(Print());
            // At level 5 main may end before something that it started.
            if (level > 4 && started.Count > 1) started.RemoveAt(random.Next(started.Count));
            foreach (int f in random.Shuffle(started)) main.Add(new AsyncStep(AsyncStepEnum.Join, null, 0, f));
            main.Add(Print());
            if (!python && level > 1) Last.Add(_Words.Dequeue());
        }

        /// <summary>
        /// The words in the order of somebody who takes every call as one that is waited for.
        /// </summary>
        internal List<string> Naive()
        {
            List<string> ret = new List<string>();
            Walk(0, ret);
            ret.AddRange(Last);
            return ret;
        }

        internal string Text()
        {
            StringBuilder sb = new StringBuilder();
            if (Python) sb.Append("import asyncio\n");
            else if (Functions.Any(f => f.Any(s => s.Kind == AsyncStepEnum.Sleep))) sb.Append("const sleep = ms => new Promise(done => setTimeout(done, ms));\n");
            foreach (int f in Enumerable.Range(1, Functions.Count - 1).Append(0))
            {
                sb.Append(Python ? "\n\nasync def " : "\nasync function ").Append(Names[f]).Append(Python ? "():\n" : "() {\n");
                foreach (AsyncStep s in Functions[f]) sb.Append(Python ? "    " : "  ").Append(Line(s)).Append(Python ? "\n" : ";\n");
                if (!Python) sb.Append("}\n");
            }
            sb.Append(Python ? "\n\nasyncio.run(main())" : "\nmain();");
            foreach (string w in Last) sb.Append("\nconsole.log(\"").Append(w).Append("\");");
            return sb.ToString();
        }

        private void Walk(int function, List<string> ret)
        {
            foreach (AsyncStep s in Functions[function])
            {
                if (s.Word != null) ret.Add(s.Word);
                if (s.Kind != AsyncStepEnum.Join) foreach (int f in s.Functions) Walk(f, ret);
            }
        }

        private List<AsyncStep> Helper()
        {
            List<AsyncStep> ret = new List<AsyncStep> { Print() };
            if (_Level > 2 && _Random.Next(2) == 0) ret.Add(Small());
            else ret.Add(Sleep());
            ret.Add(Print());
            if (_Level > 3 && _Random.Next(2) == 0)
            {
                ret.Add(_Random.Next(2) == 0 ? Small() : Sleep());
                if (ret[^1].Kind != AsyncStepEnum.Timer && ret[^1].Kind != AsyncStepEnum.Then) ret.Add(Print());
            }
            return ret;
        }

        private AsyncStep Print()
        {
            return new AsyncStep(AsyncStepEnum.Print, _Words.Dequeue());
        }

        private AsyncStep Sleep()
        {
            return new AsyncStep(AsyncStepEnum.Sleep, null, 10 * _Random.Range(1, 9));
        }

        // A step whose place in the queue matters and no time passes.
        private AsyncStep Small()
        {
            int kind = Python ? 0 : _Random.Next(3);
            return kind == 0 ? new AsyncStep(AsyncStepEnum.Yield) : new AsyncStep(kind == 1 ? AsyncStepEnum.Timer : AsyncStepEnum.Then, _Words.Dequeue());
        }

        private string Line(AsyncStep s)
        {
            string name = s.Functions.Count > 0 ? Names[s.Functions[0]] : "";
            string calls = String.Join(", ", s.Functions.Select(f => Names[f] + "()"));
            string seconds = (s.Delay / 1000.0).ToString("0.0#", CultureInfo.InvariantCulture);
            switch (s.Kind)
            {
                case AsyncStepEnum.Print: return (Python ? "print(\"" : "console.log(\"") + s.Word + "\")";
                case AsyncStepEnum.Sleep: return Python ? "await asyncio.sleep(" + seconds + ")" : "await sleep(" + s.Delay.ToString(CultureInfo.InvariantCulture) + ")";
                case AsyncStepEnum.Yield: return Python ? "await asyncio.sleep(0)" : "await null";
                case AsyncStepEnum.Call: return "await " + calls;
                case AsyncStepEnum.Start: return Python ? name + "_task = asyncio.create_task(" + calls + ")" : "const " + name + "Done = " + calls;
                case AsyncStepEnum.Join: return "await " + name + (Python ? "_task" : "Done");
                case AsyncStepEnum.All: return Python ? "await asyncio.gather(" + calls + ")" : "await Promise.all([" + calls + "])";
                case AsyncStepEnum.Timer: return "setTimeout(() => console.log(\"" + s.Word + "\"), 0)";
                default: return "Promise.resolve().then(() => console.log(\"" + s.Word + "\"))";
            }
        }
    }
}
