namespace Waffle.Generators.Code.Locate
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A program for code.locate: what it does, its modules in the order they run, and an input.
    /// </summary>
    public class LocatePipeline
    {
        private string _Id = "";
        private string _Purpose = "";
        private string _Input = "";
        private string _Entry = "";
        private List<LocateStage> _Stages = new List<LocateStage>();

        /// <summary>
        /// Pipeline id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// What the program computes, as a phrase that completes "This program computes ...".
        /// </summary>
        public string Purpose
        {
            get { return _Purpose; }
            set { _Purpose = value ?? ""; }
        }

        /// <summary>
        /// Input text.
        /// </summary>
        public string Input
        {
            get { return _Input; }
            set { _Input = value ?? ""; }
        }

        /// <summary>
        /// Name of the function that runs the modules, in snake_case.
        /// </summary>
        public string Entry
        {
            get { return _Entry; }
            set { _Entry = value ?? ""; }
        }

        /// <summary>
        /// Modules in the order they run.
        /// </summary>
        public List<LocateStage> Stages
        {
            get { return _Stages; }
            set { _Stages = Guard.NoNulls(value); }
        }
    }
}
