namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// Another run, by id and name.
    /// </summary>
    public class RunReference
    {
        private string _Id = "";
        private string _Name = "";

        /// <summary>
        /// Id of the run. Never null. Default empty.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotNull(value, nameof(Id)); }
        }

        /// <summary>
        /// Name of the run as it is now. Never null. Default empty.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Require.NotNull(value, nameof(Name)); }
        }
    }
}
