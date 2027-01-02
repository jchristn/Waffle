namespace Test.Shared.GeneratorsOutput
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Generators.Output.Data;

    /// <summary>
    /// Writes a value as YAML in the different styles that people and models use.
    /// </summary>
    internal static class YamlStyles
    {
        internal static List<string> All(DataNode value)
        {
            List<string> ret = new List<string>();
            foreach (bool single in new bool[] { true, false })
                foreach (bool flush in new bool[] { true, false })
                    foreach (int step in new int[] { 2, 4 })
                    {
                        StringBuilder sb = new StringBuilder(single ? "---\n" : "");
                        Write(sb, value, 0, step, flush, single);
                        ret.Add(sb.ToString());
                    }
            return ret;
        }

        private static void Write(StringBuilder sb, DataNode n, int indent, int step, bool flush, bool single)
        {
            if (n.Kind == DataKindEnum.List)
                foreach (DataNode i in n.Items)
                {
                    if (Scalar(i, single) is string s) sb.Append(' ', indent).Append("- ").Append(s).Append('\n');
                    else
                    {
                        StringBuilder inner = new StringBuilder();
                        Write(inner, i, indent + 2, step, flush, single);
                        sb.Append(' ', indent).Append("- ").Append(inner.ToString().Substring(indent + 2));
                    }
                }
            else
                foreach (KeyValuePair<string, DataNode> m in n.Members)
                {
                    sb.Append(' ', indent).Append(Text(m.Key, single)).Append(':');
                    if (Scalar(m.Value, single) is string s) sb.Append(' ').Append(s).Append('\n');
                    else
                    {
                        sb.Append('\n');
                        Write(sb, m.Value, m.Value.Kind == DataKindEnum.List && flush ? indent : indent + step, step, flush, single);
                    }
                }
        }

        private static string? Scalar(DataNode n, bool single)
        {
            switch (n.Kind)
            {
                case DataKindEnum.List: return n.Items.Count < 1 ? "[]" : null;
                case DataKindEnum.Object: return n.Members.Count < 1 ? "{}" : null;
                case DataKindEnum.Null: return single ? "null" : "~";
                case DataKindEnum.Text: return Text(n.Value, single);
                default: return n.Value;
            }
        }

        // Words stay plain in one style, everything else is quoted.
        private static string Text(string value, bool single)
        {
            if (single) return "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
            return value.Length > 2 && value.All(Char.IsAsciiLetter) && !new string[] { "yes", "off", "null", "true", "false" }.Contains(value.ToLowerInvariant()) ? value : DataNode.Quote(value);
        }
    }
}
