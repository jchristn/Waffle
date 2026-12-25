<?php

declare(strict_types=1);

namespace Inventory\Tests;

use InvalidArgumentException;
use Inventory\TextUtil;
use LengthException;

/**
 * Tests of TextUtil.
 */
final class TextUtilTests
{
    /**
     * A null value throws.
     */
    public static function truncateNullThrows(): void
    {
        Expect::throws(InvalidArgumentException::class, static fn () => TextUtil::truncate(null, 5));
    }

    /**
     * A maximum below 3 throws.
     */
    public static function truncateTooSmallThrows(): void
    {
        Expect::throws(LengthException::class, static fn () => TextUtil::truncate('abcdef', 2));
    }

    /**
     * A value of exactly the maximum length is kept.
     */
    public static function truncateExactLengthIsKept(): void
    {
        assert(TextUtil::truncate('abcde', 5) === 'abcde');
    }

    /**
     * A longer value is cut to the maximum length.
     */
    public static function truncateLongIsCut(): void
    {
        assert(TextUtil::truncate('abcdefghij', 6) === 'abc...');
    }
}
