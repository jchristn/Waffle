namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// One conversation of a generated case.
    /// </summary>
    public class TemplatePreviewSession
    {
        private List<TemplatePreviewTurn> _Turns = new List<TemplatePreviewTurn>();
        private List<string> _ActingTools = new List<string>();
        private List<string>? _CarriedFiles = null;

        /// <summary>
        /// System prompt.
        /// </summary>
        public string? System { get; set; }

        /// <summary>
        /// Turns in order.
        /// </summary>
        public List<TemplatePreviewTurn> Turns
        {
            get { return _Turns; }
            set { _Turns = Require.NoNulls(value); }
        }

        /// <summary>
        /// Tools, with the files of <c>fixture</c> in <c>files</c>. Null without tools.
        /// </summary>
        public TestTools? Tools { get; set; }

        /// <summary>
        /// Paths of files taken over from the conversation before, as they stood at its end. Null for none.
        /// </summary>
        public List<string>? CarriedFiles
        {
            get { return _CarriedFiles; }
            set { _CarriedFiles = value == null ? null : Require.NoNulls(value); }
        }

        /// <summary>
        /// Tools that change the simulated files by rules of the generator.
        /// </summary>
        public List<string> ActingTools
        {
            get { return _ActingTools; }
            set { _ActingTools = Require.NoNulls(value); }
        }
    }
}
