namespace Waffle.Performance
{
    /// <summary>
    /// One context size reported by an endpoint.
    /// </summary>
    public class ContextWindowFinding
    {
        private string _Source = "";
        private ContextWindowKindEnum _Kind = ContextWindowKindEnum.ModelMaximum;
        private int _Tokens = 1;

        /// <summary>
        /// Request path and field, for example "/v1/models max_model_len".
        /// Not null.
        /// </summary>
        public string Source
        {
            get { return _Source; }
            set { _Source = Guard.NotNull(value); }
        }

        /// <summary>
        /// What the number means. Default ModelMaximum.
        /// </summary>
        public ContextWindowKindEnum Kind
        {
            get { return _Kind; }
            set { _Kind = Guard.Defined(value); }
        }

        /// <summary>
        /// Size in tokens. Minimum 1; a lower number becomes 1.
        /// </summary>
        public int Tokens
        {
            get { return _Tokens; }
            set { _Tokens = System.Math.Max(value, 1); }
        }
    }
}
