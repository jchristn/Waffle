namespace Waffle.Server.Core.Requests
{
    /// <summary>
    /// Baseline to create or change.
    /// </summary>
    public class BaselineRequest
    {
        private string? _Name = null;
        private string? _Description = null;
        private string? _RunId = null;

        /// <summary>
        /// Display name. Required to create.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Description.
        /// </summary>
        public string? Description
        {
            get { return _Description; }
            set { _Description = Require.MaxLength(value, 1024); }
        }

        /// <summary>
        /// Run with results. Required to create.
        /// </summary>
        public string? RunId
        {
            get { return _RunId; }
            set { _RunId = Require.MaxLength(value, 64); }
        }
    }
}
