namespace Inventory.Tests
{
    using System;

    /// <summary>
    /// TextUtil tests.
    /// </summary>
    public static class TextUtilTests
    {
        /// <summary>
        /// A null value throws.
        /// </summary>
        public static void Truncate_Null_Throws()
        {
            Check.Throws<ArgumentNullException>(() => TextUtil.Truncate(null!, 5));
        }

        /// <summary>
        /// A maximum below 3 throws.
        /// </summary>
        public static void Truncate_TooSmall_Throws()
        {
            Check.Throws<ArgumentOutOfRangeException>(() => TextUtil.Truncate("abcdef", 2));
        }

        /// <summary>
        /// A value of exactly the maximum length is kept.
        /// </summary>
        public static void Truncate_ExactLength_Unchanged()
        {
            Check.Equal("abcde", TextUtil.Truncate("abcde", 5));
        }

        /// <summary>
        /// A longer value is cut to the maximum length.
        /// </summary>
        public static void Truncate_Long_Cut()
        {
            Check.Equal("abc...", TextUtil.Truncate("abcdefghij", 6));
        }
    }
}
