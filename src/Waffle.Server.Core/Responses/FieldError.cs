namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// A problem with one field.
    /// </summary>
    public class FieldError
    {
        private string _Field = "";
        private string _Code = "";
        private string _Message = "";

        /// <summary>
        /// Field in camel case, or a JSON path.
        /// </summary>
        public string Field
        {
            get { return _Field; }
            set { _Field = value ?? ""; }
        }

        /// <summary>
        /// Stable code: <c>required</c>, <c>invalid</c>, <c>outOfRange</c>, <c>tooLong</c>, <c>unknown</c> or <c>notFound</c>.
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
    }
}
