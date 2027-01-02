namespace Waffle.Generators.Output.Data
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Words and parts of cases that the output generators with levels share.
    /// </summary>
    internal static class OutputKit
    {
        internal const int Levels = 5;

        internal static readonly string[] Families = new string[] { "Reyes", "Okafor", "Lindgren", "Moreau", "Tanaka", "Novak", "Duarte", "Haddad", "Petrov", "Keller", "Osei", "Brandt", "Silva", "Walsh", "Iyer", "Larsen", "Costa", "Ferrari" };

        // Remarks with quotes, backslashes, commas and other characters that formats have to escape.
        internal static readonly string[] Remarks = new string[]
        {
            "Label reads \"fragile\", box is fine",
            "Files are in C:\\temp\\new, not on the share",
            "Ask for \"Nora\" at the desk",
            "Path is \\\\store\\raw, user \"guest\"",
            "Width 3/4\", length 12\"",
            "Pattern is ^\\d+\\.txt$",
            "Says \"back soon\", with a C:\\ prompt behind it",
            "Type \\n at the end, as two characters",
            "Use {\"mode\": \"safe\"} to start it",
            "He wrote \"don't\", twice",
            "Nothing special about this one",
            "Red, green, blue; in that order"
        };

        internal static string Person(SeededRandom r)
        {
            return r.Pick(WordBank.Names) + " " + r.Pick(Families);
        }

        internal static string Iso(DateOnly d)
        {
            return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        internal static string Long(DateOnly d)
        {
            return d.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);
        }

        internal static DateOnly Day(SeededRandom r, int firstYear, int lastYear)
        {
            return new DateOnly(r.Range(firstYear, lastYear), r.Range(1, 12), r.Range(1, 28));
        }

        internal static string Count(long n)
        {
            return n.ToString("N0", CultureInfo.InvariantCulture);
        }

        internal static string Money(long cents)
        {
            return (cents / 100).ToString(CultureInfo.InvariantCulture) + "." + (cents % 100).ToString("00", CultureInfo.InvariantCulture);
        }

        internal static string Render(DataNode node, string format)
        {
            if (format == "yaml") return StrictYaml.Write(node);
            return format == "json" ? node.ToJson(true) : String.Join("\n", node.Items.Select(i => i.ToJson(false)));
        }

        // A case whose whole reply is one document.
        internal static CaseInstance Document(GeneratorContext context, int level, string prompt, DataNode expected, string format, bool keyOrder)
        {
            ArgumentNullException.ThrowIfNull(context);
            CaseInstance c = CaseKit.Single(context, null, null, prompt, Render(expected, format));
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Parameters["format"] = format;
            Dictionary<string, string> args = new Dictionary<string, string>(StringComparer.Ordinal) { { "format", format }, { "expected", Marked(expected) } };
            if (keyOrder) args["keyOrder"] = "true";
            CaseKit.Grader(c, "checker", CaseKit.Checker("data", StructuredDataChecker.CheckerName, args));

            // The right values in a fence with a greeting, and a key that nobody asked for.
            DataNode chatty = DataNode.ReadJson(Marked(expected));
            DataNode first = chatty.Kind == DataKindEnum.List ? chatty.Items[0] : chatty;
            first.With("comment", "All fields are filled in " + OutputFlaws.EmDash + " please check");
            CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, "Sure " + OutputFlaws.EmDash + " here" + OutputFlaws.Apostrophe + "s the result:\n\n```" + format + "\n" + Render(chatty, format) + "\n```\n\nLet me know if you need anything else" + OutputFlaws.Ellipsis);
            return c;
        }

        // The expected value with the marks for text that holds JSON or CSV.
        internal static string Marked(DataNode n)
        {
            if (n.Kind == DataKindEnum.Object) return "{" + String.Join(",", n.Members.Select(m => DataNode.Quote(m.Key) + ":" + Marked(m.Value))) + "}";
            if (n.Kind == DataKindEnum.List) return "[" + String.Join(",", n.Items.Select(Marked)) + "]";
            return n.ToJson(false);
        }
    }
}
