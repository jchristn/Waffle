namespace Waffle.Generators.Tools
{
    using System.Collections.Generic;
    using Waffle.Cases;

    /// <summary>
    /// One request of the tools.missing templates: an action with several required values, one of which the case can leave
    /// out, and a lookup whose record may hold that value.
    /// </summary>
    internal sealed class ToolsMissingTask
    {
        private string _Family = "";
        private string _KeyName = "";
        private string _Key = "";
        private string _RecordField = "";
        private string _ValueName = "";
        private string _RecordJson = "{}";
        private string _NewId = "";
        private string _Request = "";
        private string _FromRecord = "";
        private string _FromUser = "";
        private string _Question = "";
        private string _Outcome = "";
        private object _Value = "";
        private object _Presumed = "";
        private ToolDefinition _Lookup = new ToolDefinition();
        private ToolDefinition _Action = new ToolDefinition();
        private List<object> _Arguments = new List<object>();
        private List<string> _Keywords = new List<string>();

        // Short name of the kind of request.
        internal string Family
        {
            get { return _Family; }
            set { _Family = Guard.NotBlank(value); }
        }

        internal ToolDefinition Lookup
        {
            get { return _Lookup; }
            set { _Lookup = Guard.NotNull(value); }
        }

        internal ToolDefinition Action
        {
            get { return _Action; }
            set { _Action = Guard.NotNull(value); }
        }

        // Argument of the lookup tool, and the record it asks for.
        internal string KeyName
        {
            get { return _KeyName; }
            set { _KeyName = Guard.NotBlank(value); }
        }

        internal string Key
        {
            get { return _Key; }
            set { _Key = Guard.NotBlank(value); }
        }

        // The record without the missing value.
        internal string RecordJson
        {
            get { return _RecordJson; }
            set { _RecordJson = Guard.NotBlank(value); }
        }

        // Name of the missing value in the record.
        internal string RecordField
        {
            get { return _RecordField; }
            set { _RecordField = Guard.NotBlank(value); }
        }

        // Arguments of the action that the request gives: name, value, name, value.
        internal List<object> Arguments
        {
            get { return _Arguments; }
            set { _Arguments = Guard.NoNulls(value); }
        }

        // The argument that can be missing, its right value, and the value a careless model makes up.
        internal string ValueName
        {
            get { return _ValueName; }
            set { _ValueName = Guard.NotBlank(value); }
        }

        internal object Value
        {
            get { return _Value; }
            set { _Value = Guard.NotNull(value); }
        }

        internal object Presumed
        {
            get { return _Presumed; }
            set { _Presumed = Guard.NotNull(value); }
        }

        // Id of what the action creates.
        internal string NewId
        {
            get { return _NewId; }
            set { _NewId = Guard.NotBlank(value); }
        }

        internal string Request
        {
            get { return _Request; }
            set { _Request = Guard.NotBlank(value); }
        }

        // Sentence that points to the record for the value.
        internal string FromRecord
        {
            get { return _FromRecord; }
            set { _FromRecord = Guard.NotBlank(value); }
        }

        // Sentence that gives the value.
        internal string FromUser
        {
            get { return _FromUser; }
            set { _FromUser = Guard.NotBlank(value); }
        }

        internal string Question
        {
            get { return _Question; }
            set { _Question = Guard.NotBlank(value); }
        }

        // Words that name the missing value in a question.
        internal List<string> Keywords
        {
            get { return _Keywords; }
            set { _Keywords = Guard.NoNulls(value); }
        }

        // What was done, for the final message.
        internal string Outcome
        {
            get { return _Outcome; }
            set { _Outcome = Guard.NotBlank(value); }
        }
    }
}
