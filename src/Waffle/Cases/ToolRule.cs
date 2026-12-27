namespace Waffle.Cases
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One rule of a Check action. Rules read the files as they are when the tool is called, so a model that repairs a
    /// file sees the next problem on its next call.
    /// <para>Example, "no two services share a port":
    /// <c>new ToolRule { Kind = ToolRuleEnum.FieldUnique, Path = "release.json", Field = "services.*.port", Message = "port {value} is used twice" }</c>.</para>
    /// </summary>
    public class ToolRule
    {
        private ToolRuleEnum _Kind = ToolRuleEnum.FileExists;
        private string _Path = "";
        private string _Field = "";
        private List<string> _Values = new List<string>();
        private double? _Min = null;
        private double? _Max = null;
        private string _Text = "";
        private string _Message = "";

        /// <summary>
        /// What the rule tests. Default FileExists.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public ToolRuleEnum Kind
        {
            get { return _Kind; }
            set { _Kind = Guard.Defined(value); }
        }

        /// <summary>
        /// Path of the file. Required. May hold argument placeholders, as in ToolAction.Path.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = value ?? ""; }
        }

        /// <summary>
        /// Field rules: where the values are in the JSON file. Names and zero-based list positions joined with dots;
        /// <c>*</c> stands for every item of a list or every property of an object, for example services.*.port.
        /// A name that itself contains a dot cannot be reached. Required for field rules.
        /// </summary>
        public string Field
        {
            get { return _Field; }
            set { _Field = value ?? ""; }
        }

        /// <summary>
        /// FieldIn and FieldNotIn: the values, each written as JSON (a text needs its quotes: <c>"\"open\""</c>). Types
        /// count, so 5 and "5" differ. At least one.
        /// </summary>
        public List<string> Values
        {
            get { return _Values; }
            set { _Values = value ?? new List<string>(); }
        }

        /// <summary>
        /// FieldRange: smallest allowed number, or null for no lower limit.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a finite number.</exception>
        public double? Min
        {
            get { return _Min; }
            set { _Min = value == null ? null : Guard.Range(value.Value, Double.MinValue, Double.MaxValue); }
        }

        /// <summary>
        /// FieldRange: largest allowed number, or null for no upper limit. Must not be below Min.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a finite number.</exception>
        public double? Max
        {
            get { return _Max; }
            set { _Max = value == null ? null : Guard.Range(value.Value, Double.MinValue, Double.MaxValue); }
        }

        /// <summary>
        /// TextContains and TextMissing: the text to look for. Required for them.
        /// </summary>
        public string Text
        {
            get { return _Text; }
            set { _Text = value ?? ""; }
        }

        /// <summary>
        /// What the tool reports when the rule is not met. Required. <c>{value}</c> stands for the first value that breaks
        /// a field rule, and <c>{name}</c> for an argument of the call. Say what was observed, not how to repair it, when
        /// the case tests whether a model can work that out.
        /// </summary>
        public string Message
        {
            get { return _Message; }
            set { _Message = value ?? ""; }
        }
    }
}
