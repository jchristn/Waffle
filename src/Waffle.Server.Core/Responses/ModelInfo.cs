namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// A model offered by an endpoint.
    /// </summary>
    public class ModelInfo
    {
        private string _Id = "";

        /// <summary>
        /// Model name.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }
    }
}
