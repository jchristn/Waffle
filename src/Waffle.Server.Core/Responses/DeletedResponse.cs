namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// Result of a bulk deletion.
    /// </summary>
    public class DeletedResponse
    {
        private long _DeletedCount = 0;

        /// <summary>
        /// Records deleted.
        /// </summary>
        public long DeletedCount
        {
            get { return _DeletedCount; }
            set { _DeletedCount = Require.AtLeastZero(value); }
        }
    }
}
