package tests;

import inventory.TextUtil;

/**
 * Tests of TextUtil.
 */
public final class TextUtilTests {
    private TextUtilTests() {
    }

    /**
     * A null value throws.
     */
    public static void truncateNullThrows() {
        Check.throwsException(NullPointerException.class, () -> TextUtil.truncate(null, 5));
    }

    /**
     * A maximum below 3 throws.
     */
    public static void truncateTooSmallThrows() {
        Check.throwsException(IllegalArgumentException.class, () -> TextUtil.truncate("abcdef", 2));
    }

    /**
     * A value of exactly the maximum length is kept.
     */
    public static void truncateExactLengthIsKept() {
        Check.equal("abcde", TextUtil.truncate("abcde", 5));
    }

    /**
     * A longer value is cut to the maximum length.
     */
    public static void truncateLongIsCut() {
        Check.equal("abc...", TextUtil.truncate("abcdefghij", 6));
    }
}
