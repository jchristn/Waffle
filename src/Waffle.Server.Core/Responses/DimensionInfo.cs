namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// A dimension Waffle measures.
    /// </summary>
    public class DimensionInfo
    {
        private string _Id = "";
        private string _Name = "";
        private string _Description = "";
        private List<string> _Groups = new List<string>();
        private int _TemplateCount = 0;

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Name.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// What it measures.
        /// </summary>
        public string Description
        {
            get { return _Description; }
            set { _Description = value ?? ""; }
        }

        /// <summary>
        /// Whether it is scored from stated confidence.
        /// </summary>
        public bool CalibrationScored { get; set; } = false;

        /// <summary>
        /// Selection groups that contain it.
        /// </summary>
        public List<string> Groups
        {
            get { return _Groups; }
            set { _Groups = Require.NoNulls(value); }
        }

        /// <summary>
        /// Built-in templates.
        /// </summary>
        public int TemplateCount
        {
            get { return _TemplateCount; }
            set { _TemplateCount = Require.AtLeastZero(value); }
        }
    }
}
