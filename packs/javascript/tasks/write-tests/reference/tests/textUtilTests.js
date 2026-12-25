'use strict';

const assert = require('node:assert/strict');
const { truncate } = require('../src/textUtil');

/**
 * A null value throws.
 */
function truncateNullThrows() {
  assert.throws(() => truncate(null, 5), TypeError);
}

/**
 * A maximum below 3 throws.
 */
function truncateTooSmallThrows() {
  assert.throws(() => truncate('abcdef', 2), RangeError);
}

/**
 * A value of exactly the maximum length is kept.
 */
function truncateExactLengthIsKept() {
  assert.equal(truncate('abcde', 5), 'abcde');
}

/**
 * A longer value is cut to the maximum length.
 */
function truncateLongIsCut() {
  assert.equal(truncate('abcdefghij', 6), 'abc...');
}

module.exports = { truncateNullThrows, truncateTooSmallThrows, truncateExactLengthIsKept, truncateLongIsCut };
