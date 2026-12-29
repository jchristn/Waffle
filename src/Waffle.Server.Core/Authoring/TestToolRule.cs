namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// One rule of a tool that checks the simulated files.
    /// </summary>
    public class TestToolRule
    {
        private string _Kind = "fileExists";
        private string _Path = "";
        private string? _Field = null;
        private List<string>? _Values = null;
        private double? _Min = null;
        private double? _Max = null;
        private string? _Text = null;
        private string _Message = "";

        /// <summary>
        /// What the rule tests, a code of <c>testToolRule</c>. Default <c>fileExists</c>. At most 256 characters.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = TestLimits.Name(value) ?? "fileExists"; }
        }

        /// <summary>
        /// Path of the file. <c>{name}</c> stands for an argument of the call. At most 10,000 characters.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = TestLimits.Value(value) ?? ""; }
        }

        /// <summary>
        /// Rules about a field: names and list positions from 0, joined with dots. <c>*</c> stands for every item. At most 10,000 characters.
        /// </summary>
        public string? Field
        {
            get { return _Field; }
            set { _Field = TestLimits.Value(value); }
        }

        /// <summary>
        /// <c>fieldIn</c> and <c>fieldNotIn</c>: the values, each written as JSON, so a text needs its quotes. At most 1,000 entries.
        /// </summary>
        public List<string>? Values
        {
            get { return _Values; }
            set { _Values = TestLimits.Texts(value, TestLimits.MaxValue); }
        }

        /// <summary>
        /// <c>fieldRange</c>: smallest allowed number, or null for no lower limit.
        /// </summary>
        public double? Min
        {
            get { return _Min; }
            set { _Min = TestLimits.Number(value); }
        }

        /// <summary>
        /// <c>fieldRange</c>: largest allowed number, or null for no upper limit.
        /// </summary>
        public double? Max
        {
            get { return _Max; }
            set { _Max = TestLimits.Number(value); }
        }

        /// <summary>
        /// <c>textContains</c> and <c>textMissing</c>: the text to look for. At most 1,000,000 characters.
        /// </summary>
        public string? Text
        {
            get { return _Text; }
            set { _Text = TestLimits.Text(value); }
        }

        /// <summary>
        /// What the tool answers when the rule is not met. <c>{value}</c> stands for the value that breaks it, <c>{name}</c> for an argument. At most 1,000,000 characters.
        /// </summary>
        public string Message
        {
            get { return _Message; }
            set { _Message = TestLimits.Text(value) ?? ""; }
        }
    }
}
