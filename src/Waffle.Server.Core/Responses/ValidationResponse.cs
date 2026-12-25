namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// Result of a validation.
    /// </summary>
    public class ValidationResponse
    {
        private List<string> _Errors = new List<string>();
        private List<string> _Warnings = new List<string>();
        private int _ItemCount = 0;

        /// <summary>
        /// Whether it is valid.
        /// </summary>
        public bool Valid { get; set; } = false;

        /// <summary>
        /// Errors, at most 100.
        /// </summary>
        public List<string> Errors
        {
            get { return _Errors; }
            set { _Errors = Require.NoNulls(value); }
        }

        /// <summary>
        /// Warnings, at most 100.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = Require.NoNulls(value); }
        }

        /// <summary>
        /// Templates, tasks or settings found.
        /// </summary>
        public int ItemCount
        {
            get { return _ItemCount; }
            set { _ItemCount = Require.AtLeastZero(value); }
        }
    }
}
