namespace Waffle.Configuration
{
    /// <summary>
    /// Value type of a run setting.
    /// </summary>
    public enum SettingValueTypeEnum
    {
        /// <summary>
        /// Whole number.
        /// </summary>
        Integer,

        /// <summary>
        /// Number.
        /// </summary>
        Number,

        /// <summary>
        /// True or false.
        /// </summary>
        Boolean,

        /// <summary>
        /// Text, limited to AllowedValues when that list is not empty.
        /// </summary>
        Text,

        /// <summary>
        /// List of whole numbers.
        /// </summary>
        IntegerList
    }
}
