namespace Waffle.Cases
{
    using System.Collections.Generic;

    /// <summary>
    /// A grader and the checks it runs for a case.
    /// </summary>
    public class GraderSpec
    {
        private string _Type = "";
        private List<CheckSpec> _Checks = new List<CheckSpec>();

        /// <summary>
        /// Grader type: jsonSchema, constraints, exactAnswer, numeric, checker, diff, seededSet, transcript, consistency, calibration or rubric.
        /// </summary>
        public string Type
        {
            get { return _Type; }
            set { _Type = value ?? ""; }
        }

        /// <summary>
        /// jsonSchema: the JSON schema the response must satisfy.
        /// </summary>
        public string? SchemaJson { get; set; }

        /// <summary>
        /// jsonSchema: true when the JSON may be inside a fenced code block.
        /// </summary>
        public bool AllowFence { get; set; } = false;

        /// <summary>
        /// Checks run by this grader.
        /// </summary>
        public List<CheckSpec> Checks
        {
            get { return _Checks; }
            set { _Checks = value ?? new List<CheckSpec>(); }
        }
    }
}
