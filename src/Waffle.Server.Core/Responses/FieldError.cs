namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// A problem with one field.
    /// </summary>
    public class FieldError
    {
        private string _Field = "";
        private string _Code = "";
        private string _Message = "";
        private Dictionary<string, string> _Parameters = new Dictionary<string, string>();

        /// <summary>
        /// Field in camel case, or a JSON path.
        /// </summary>
        public string Field
        {
            get { return _Field; }
            set { _Field = value ?? ""; }
        }

        /// <summary>
        /// Stable code: <c>required</c>, <c>invalid</c>, <c>outOfRange</c>, <c>tooLong</c>, <c>unknown</c>, <c>notFound</c>, <c>duplicate</c>,
        /// <c>incorrect</c>, <c>deleted</c>, <c>inactive</c>, <c>severalTenants</c>, <c>noReport</c> or <c>unsafePath</c>.
        /// </summary>
        public string Code
        {
            get { return _Code; }
            set { _Code = value ?? ""; }
        }

        /// <summary>
        /// English message.
        /// </summary>
        public string Message
        {
            get { return _Message; }
            set { _Message = value ?? ""; }
        }

        /// <summary>
        /// Values for a translated message, such as the name of a record. Null becomes empty. Default empty.
        /// </summary>
        public Dictionary<string, string> Parameters
        {
            get { return _Parameters; }
            set { _Parameters = Require.NoNulls(value); }
        }
    }
}
