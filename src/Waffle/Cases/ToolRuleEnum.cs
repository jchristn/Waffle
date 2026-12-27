namespace Waffle.Cases
{
    /// <summary>
    /// What a rule of a Check action tests.
    /// </summary>
    public enum ToolRuleEnum
    {
        /// <summary>
        /// The file exists.
        /// </summary>
        FileExists,

        /// <summary>
        /// The file does not exist.
        /// </summary>
        FileMissing,

        /// <summary>
        /// The field is there, and each of its values is one of Values.
        /// </summary>
        FieldIn,

        /// <summary>
        /// No value of the field is one of Values. A field that is not there meets the rule.
        /// </summary>
        FieldNotIn,

        /// <summary>
        /// The field is there, and each of its values is a number from Min to Max.
        /// </summary>
        FieldRange,

        /// <summary>
        /// No two values of the field are equal. A field that is not there meets the rule.
        /// </summary>
        FieldUnique,

        /// <summary>
        /// The file contains Text (case-sensitive).
        /// </summary>
        TextContains,

        /// <summary>
        /// The file does not contain Text (case-sensitive).
        /// </summary>
        TextMissing
    }
}
