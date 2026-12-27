namespace Waffle.Generators.Code.Steps
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;

    /// <summary>
    /// One step of a step program. Which properties a step uses depends on its kind.
    /// </summary>
    public class StepInstruction
    {
        private StepKindEnum _Kind = StepKindEnum.Keep;
        private string _Field = "";
        private string _Operator = "";
        private string _Other = "";
        private StepValue _Left = new StepValue(0);
        private StepValue _Right = new StepValue(0);
        private int _Count = 0;

        /// <summary>
        /// Kind.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public StepKindEnum Kind
        {
            get { return _Kind; }
            set { _Kind = Guard.Defined(value); }
        }

        /// <summary>
        /// Column to test, sort, group or join by, or the column that a derive step makes.
        /// </summary>
        public string Field
        {
            get { return _Field; }
            set { _Field = value ?? ""; }
        }

        /// <summary>
        /// Comparison of a keep step, sign of a derive step, up or down of a sort step, or sum, count, max or min of a
        /// group step.
        /// </summary>
        public string Operator
        {
            get { return _Operator; }
            set { _Operator = value ?? ""; }
        }

        /// <summary>
        /// Second name: the column a keep step compares with (empty when it compares with a value), the column a group step
        /// makes, or the table of a join step.
        /// </summary>
        public string Other
        {
            get { return _Other; }
            set { _Other = value ?? ""; }
        }

        /// <summary>
        /// Value of a keep step, or left operand of a derive step (a text names a column), or the column that a group step
        /// reads.
        /// </summary>
        public StepValue Left
        {
            get { return _Left; }
            set { _Left = value ?? new StepValue(0); }
        }

        /// <summary>
        /// Right operand of a derive step (a text names a column).
        /// </summary>
        public StepValue Right
        {
            get { return _Right; }
            set { _Right = value ?? new StepValue(0); }
        }

        /// <summary>
        /// Rows a take step keeps. At least 0.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Below 0.</exception>
        public int Count
        {
            get { return _Count; }
            set
            {
                ArgumentOutOfRangeException.ThrowIfNegative(value);
                _Count = value;
            }
        }

        /// <summary>
        /// A copy with another operator.
        /// </summary>
        /// <param name="value">Operator. Not null.</param>
        /// <returns>Copy.</returns>
        public StepInstruction WithOperator(string value)
        {
            ArgumentNullException.ThrowIfNull(value);
            StepInstruction ret = (StepInstruction)MemberwiseClone();
            ret.Operator = value;
            return ret;
        }

        /// <summary>
        /// A copy with another count.
        /// </summary>
        /// <param name="value">Count, at least 0.</param>
        /// <returns>Copy.</returns>
        public StepInstruction WithCount(int value)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            StepInstruction ret = (StepInstruction)MemberwiseClone();
            ret.Count = value;
            return ret;
        }

        /// <summary>
        /// Write a program as JSON, one step per line.
        /// </summary>
        /// <param name="steps">Steps. Not null.</param>
        /// <param name="names">Operation name by kind. Not null.</param>
        /// <returns>JSON array.</returns>
        public static string Write(IEnumerable<StepInstruction> steps, IReadOnlyDictionary<StepKindEnum, string> names)
        {
            ArgumentNullException.ThrowIfNull(names);
            List<string> lines = new List<string>();
            foreach (StepInstruction s in Guard.NoNulls(steps, nameof(steps))) lines.Add("  " + s.Write(names));
            return "[\n" + String.Join(",\n", lines) + "\n]";
        }

        private string Write(IReadOnlyDictionary<StepKindEnum, string> names)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
                {
                    w.WriteStartObject();
                    w.WriteString("step", names[Kind]);
                    switch (Kind)
                    {
                        case StepKindEnum.Keep:
                            w.WriteString("field", Field);
                            w.WriteString("is", Operator);
                            if (Other.Length > 0) w.WriteString("column", Other);
                            else Value(w, "value", Left);
                            break;
                        case StepKindEnum.Derive:
                            w.WriteString("make", Field);
                            Value(w, "left", Left);
                            w.WriteString("sign", Operator);
                            Value(w, "right", Right);
                            break;
                        case StepKindEnum.Sort:
                            w.WriteString("by", Field);
                            w.WriteString("order", Operator);
                            break;
                        case StepKindEnum.Take:
                            w.WriteNumber("count", Count);
                            break;
                        case StepKindEnum.Group:
                            w.WriteString("by", Field);
                            w.WriteString("make", Other);
                            w.WriteString("using", Operator);
                            if (Operator != "count") Value(w, "of", Left);
                            break;
                        default:
                            w.WriteString("table", Other);
                            w.WriteString("by", Field);
                            break;
                    }
                    w.WriteEndObject();
                }
                return Encoding.UTF8.GetString(stream.ToArray()).Replace("\":", "\": ", StringComparison.Ordinal).Replace(",\"", ", \"", StringComparison.Ordinal);
            }
        }

        private static void Value(Utf8JsonWriter writer, string name, StepValue value)
        {
            if (value.Text != null) writer.WriteString(name, value.Text);
            else writer.WriteNumber(name, value.Number);
        }
    }
}
