namespace Waffle.Cases
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Gives a simulated tool a result that depends on the state of the session. The state is the virtual files, usually
    /// one JSON object per record (<c>db/orders/A-17.json</c>), so the agencyFiles and diff checks can grade it. Only
    /// subjects with simulated tools can run a case with actions.
    /// <para>An action enforces no policy. It checks that the call fits the parameter schema of the tool and that the record
    /// exists, and then does what it was asked, also when the model should not have asked. A call that does not fit gets an
    /// error that names the problem and changes nothing.</para>
    /// <para>Order: a scripted result for the call comes first, then the first action whose Tool and WhenArgumentContains
    /// fit, then the built-in behavior of the tool.</para>
    /// <para>Placeholders: <c>{name}</c> stands for the argument with that name, which the parameter schema of the tool must
    /// declare. In a Create action with a NewId, <c>{new}</c> stands for the id of the new record. An argument that is null
    /// counts as left out.</para>
    /// <para>Example, a refund:
    /// <c>new ToolAction { Tool = "refund_order", Kind = ToolActionEnum.Update, Path = "db/orders/{order_id}.json",
    /// Set = { ["status"] = "\"refunded\"", ["refund.amount"] = "{amount}" } }</c>.</para>
    /// <para>SimulatedToolHost checks every action when a session starts and refuses one that cannot work.</para>
    /// </summary>
    public class ToolAction
    {
        private string _Tool = "";
        private ToolActionEnum _Kind = ToolActionEnum.Read;
        private string _Path = "";
        private List<string> _Fields = new List<string>();
        private Dictionary<string, string> _Where = new Dictionary<string, string>();
        private Dictionary<string, string> _Set = new Dictionary<string, string>();
        private Dictionary<string, string> _Append = new Dictionary<string, string>();
        private List<ToolRule> _Rules = new List<ToolRule>();

        /// <summary>
        /// Name of the tool, which the environment must offer. Required.
        /// </summary>
        public string Tool
        {
            get { return _Tool; }
            set { _Tool = value ?? ""; }
        }

        /// <summary>
        /// What the action does. Default Read.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public ToolActionEnum Kind
        {
            get { return _Kind; }
            set { _Kind = Guard.Defined(value); }
        }

        /// <summary>
        /// When set, the action applies only when the raw arguments JSON contains this text (case-insensitive), as in
        /// ScriptedToolResult, also when a sign is written as a \u escape. Lets one tool, such as run_command, have several actions.
        /// </summary>
        public string? WhenArgumentContains { get; set; }

        /// <summary>
        /// When set, the action applies only when the call has no argument with this name, or an empty text or null for it. Lets a list
        /// return its first page without a cursor, while another action returns the page that a cursor names.
        /// </summary>
        public string? WhenArgumentMissing { get; set; }

        /// <summary>
        /// Read: turns the action into a search. Path is then a folder, and the result is <c>{"results":[...]}</c> with every record in it
        /// whose fields have these values, in the order of their paths. Field to value, both written as in Set; a text is compared without
        /// case. An argument that was left out does not limit the search. Empty (default) reads one record.
        /// </summary>
        public Dictionary<string, string> Where
        {
            get { return _Where; }
            set { _Where = value ?? new Dictionary<string, string>(); }
        }

        /// <summary>
        /// Read, Update and Create: path of the record, for example <c>db/orders/{order_id}.json</c>. Required for them,
        /// ignored by Check. An argument fills one part of a path at most: a value that is empty, longer than 200
        /// characters, or holds a slash or a control character is an error, so a call cannot leave its folder.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = value ?? ""; }
        }

        /// <summary>
        /// Read: names of the top-level fields to return, in this order. Fields that the record does not have are left out.
        /// Empty (default) returns the whole file.
        /// </summary>
        public List<string> Fields
        {
            get { return _Fields; }
            set { _Fields = value ?? new List<string>(); }
        }

        /// <summary>
        /// Update and Create: field to its new value. A field is a name, or names joined with dots for a nested object,
        /// which is created when needed. A value is either one placeholder, which copies the argument with its type, or JSON
        /// (a text needs its quotes: <c>"\"closed\""</c>). A placeholder for an argument that was left out leaves the
        /// field as it is.
        /// </summary>
        public Dictionary<string, string> Set
        {
            get { return _Set; }
            set { _Set = value ?? new Dictionary<string, string>(); }
        }

        /// <summary>
        /// Update and Create: field to a value that is added to the end of the list in that field, which is created when
        /// needed. Fields and values are written as in Set.
        /// </summary>
        public Dictionary<string, string> Append
        {
            get { return _Append; }
            set { _Append = value ?? new Dictionary<string, string>(); }
        }

        /// <summary>
        /// Create: id of the first new record. Later records get the same id with -2, -3 and so on, so a repeated call
        /// leaves a second record that a check can find. The path must then hold <c>{new}</c>. Null (default) when the
        /// path comes from the arguments.
        /// </summary>
        public string? NewId { get; set; }

        /// <summary>
        /// Check: the rules, tested in order. The result is the message of the first rule that is not met, as an error with
        /// exit code 1, or Success with exit code 0. At least one for Check.
        /// </summary>
        public List<ToolRule> Rules
        {
            get { return _Rules; }
            set { _Rules = value ?? new List<ToolRule>(); }
        }

        /// <summary>
        /// Text returned when the action worked, with placeholders. An argument that was left out becomes an empty text.
        /// Null (default) returns the record as JSON, or "All checks passed." for Check. Read ignores it.
        /// </summary>
        public string? Success { get; set; }
    }
}
