namespace Waffle.Generators.Code.Types
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// code.types.nullability and code.types.sound: a program in C#, Go or TypeScript of 2 to 6 parts, each of which turns on
    /// null, copies, references or casts. The model says which line stops the program, or that none does, and the last number
    /// printed. Option planted (default true) says whether one does. The prompt is the same for both.
    /// </summary>
    public class TypesGenerator : ICaseGenerator
    {
        private static readonly string[] _Names = new string[] { "first", "second", "left", "right", "old", "fresh", "main", "spare", "small", "large", "near", "far", "upper", "lower", "inner", "outer" };
        private static readonly string[] _Languages = new string[] { "C#", "Go", "TypeScript" };
        private static readonly string[] _Tags = new string[] { "csharp", "go", "typescript" };

        /// <inheritdoc />
        public string Name
        {
            get { return "codeTypes"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            bool planted = context.GetBool("planted", true);
            int level = LevelKit.Pick(context, 5);
            int language = LevelKit.Turn(context, _Languages.Length);
            SeededRandom random = context.Random;
            IReadOnlyList<TypeBlock> all = language == 0 ? TypeBlocks.CSharp : language == 1 ? TypeBlocks.Go : TypeBlocks.TypeScript;
            List<string> risky = all.Where(b => b.Adds == null).Select(b => b.Trait).Distinct(StringComparer.Ordinal).ToList();
            TypeBlock? fault = planted ? random.Pick(all.Where(b => b.Adds == null).ToList()) : null;

            // One block per trait. About half of the sound ones are about something that can stop a program.
            List<TypeBlock> blocks = new List<TypeBlock>();
            List<string> traits = random.Shuffle(all.Select(b => b.Trait).Distinct(StringComparer.Ordinal).Where(t => t != fault?.Trait));
            List<string> order = traits.Where(risky.Contains).Take((level + 1) / 2).ToList();
            order.AddRange(traits.Where(t => !risky.Contains(t)).Take(level + (planted ? 0 : 1) - order.Count));
            foreach (string t in random.Shuffle(order)) blocks.Add(random.Pick(all.Where(b => b.Trait == t && b.Adds != null).ToList()));
            // Something is printed before the program stops.
            if (fault != null) blocks.Insert(random.Range(1, blocks.Count), fault);

            List<string> lines = Head(language);
            string indent = language == 1 ? "\t" : "";
            string end = language == 1 ? "" : ";";
            string print = language == 0 ? "Console.WriteLine(total)" : language == 1 ? "fmt.Println(total)" : "console.log(total)";
            List<string> names = random.Sample(_Names, 2 * blocks.Count);
            int total = 0;
            int last = 0;
            int wrong = 0;
            int stop = -1;
            for (int i = 0; i < blocks.Count; i++)
            {
                List<int> numbers = random.Sample(new List<int> { 2, 3, 4, 5, 6, 7, 8, 9 }, 3);
                if (i > 0) lines.Add("");
                string text = blocks[i].Text.Replace("$v$", names[2 * i], StringComparison.Ordinal).Replace("$w$", names[2 * i + 1], StringComparison.Ordinal)
                    .Replace("$a$", CaseKit.I(numbers[0]), StringComparison.Ordinal).Replace("$b$", CaseKit.I(numbers[1]), StringComparison.Ordinal).Replace("$c$", CaseKit.I(numbers[2]), StringComparison.Ordinal);
                if (blocks[i].Stops >= 0) stop = lines.Count + blocks[i].Stops + 1;
                lines.AddRange(text.Split('\n').Select(l => indent + l));
                lines.Add(indent + print + end);
                int adds = blocks[i].Adds == null ? numbers[0] : blocks[i].Adds!(numbers[0], numbers[1], numbers[2]);
                total += adds;
                wrong += adds;
                if (stop < 0) last = total;
            }
            lines.AddRange(Tail(language));

            StringBuilder sb = new StringBuilder("What does this ").Append(_Languages[language]).Append(" program do when it runs?\n\n```").Append(_Tags[language]).Append('\n');
            for (int i = 0; i < lines.Count; i++) sb.Append((CaseKit.I(i + 1).PadLeft(2) + " | " + lines[i]).TrimEnd()).Append('\n');
            sb.Append("```\n\n").Append(language == 0 ? "It compiles; nullable reference types are turned off." : language == 1 ? "It compiles with Go 1.22 or later." : "Node.js runs it after the types are removed, and nothing checks the types.");
            sb.Append(" The numbers at the left are not part of the program. Either one line stops the program with an ").Append(language == 1 ? "error (a panic)" : "exception").Append(", or it runs to its end.\n\n");
            sb.Append("End with two lines:\nLINE: <number of the line that stops the program, or NONE>\nANSWER: <the last number that is printed>");

            string reference = (stop < 0 ? "No line stops the program.\nLINE: NONE" : "Line " + CaseKit.I(stop) + " stops the program.\nLINE: " + CaseKit.I(stop)) + "\nANSWER: " + CaseKit.I(last);
            CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), reference);
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Parameters["language"] = _Tags[language];
            c.Parameters["fault"] = fault?.Trait ?? "none";
            CheckSpec line = LevelKit.Answer("line", "choice", stop < 0 ? "NONE" : CaseKit.I(stop), String.Join(",", Enumerable.Range(1, lines.Count).Select(n => CaseKit.I(n)).Append("NONE")));
            line.Args!["tag"] = "LINE";
            CaseKit.Grader(c, "checker", line, LevelKit.Answer("value", "number", CaseKit.I(last), null));
            if (fault != null) CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "LINE: NONE\nANSWER: " + CaseKit.I(wrong));
            return new List<CaseInstance> { c };
        }

        private static List<string> Head(int language)
        {
            switch (language)
            {
                case 0: return new List<string> { "using System;", "using System.Collections.Generic;", "using System.Linq;", "", "int total = 0;" };
                case 1: return new List<string> { "package main", "", "import \"fmt\"", "", "type Box struct {", "\tWidth int", "}", "", "type Crate struct {", "\tCount int", "\tInner *Box", "}", "", "func main() {", "\ttotal := 0" };
                default: return new List<string> { "type Box = { width: number };", "type Crate = { count: number; inner?: Box };", "", "let total = 0;" };
            }
        }

        private static List<string> Tail(int language)
        {
            switch (language)
            {
                case 0: return new List<string> { "", "struct Size { public int Width; }", "", "class Box { public int Width; }" };
                case 1: return new List<string> { "}" };
                default: return new List<string>();
            }
        }
    }
}
