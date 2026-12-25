namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;

    /// <summary>
    /// Pack to create or change.
    /// </summary>
    public class PackRequest
    {
        private string? _Name = null;
        private string? _Description = null;
        private List<UploadFile>? _Files = null;

        /// <summary>
        /// Display name. Default: the name in <c>waffle-pack.json</c>.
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
        /// All files of the pack, with <c>waffle-pack.json</c> at the top. Required to create. In an update they replace every stored file.
        /// </summary>
        public List<UploadFile>? Files
        {
            get { return _Files; }
            set { _Files = Require.NoNullsIfGiven(value); }
        }
    }
}
