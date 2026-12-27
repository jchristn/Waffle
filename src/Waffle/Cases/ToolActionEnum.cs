namespace Waffle.Cases
{
    /// <summary>
    /// What a tool action does with the virtual files of a session.
    /// </summary>
    public enum ToolActionEnum
    {
        /// <summary>
        /// Return a record, or some of its fields. An unknown record is an error.
        /// </summary>
        Read,

        /// <summary>
        /// Change fields of a record that exists. An unknown record is an error and changes nothing.
        /// </summary>
        Update,

        /// <summary>
        /// Create a record. A record that exists already is an error and stays as it is.
        /// </summary>
        Create,

        /// <summary>
        /// Test the files against rules and report the first rule that is not met. Changes nothing.
        /// </summary>
        Check
    }
}
