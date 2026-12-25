package inventory

import (
	"errors"
	"testing"
)

// checkTruncate fails the test unless Truncate returns the expected value and error.
func checkTruncate(t *testing.T, value string, maxLength int, expected string, expectedErr error) {
	t.Helper()
	got, err := Truncate(value, maxLength)
	if got != expected || !errors.Is(err, expectedErr) {
		t.Fatalf("expected %q and %v, got %q and %v", expected, expectedErr, got, err)
	}
}

// textUtilTruncateEmptyFails checks that an empty value is refused.
func textUtilTruncateEmptyFails(t *testing.T) {
	checkTruncate(t, "", 5, "", ErrEmptyValue)
}

// textUtilTruncateTooSmallFails checks that a maximum below 3 is refused.
func textUtilTruncateTooSmallFails(t *testing.T) {
	checkTruncate(t, "abcdef", 2, "", ErrMaxLengthTooSmall)
}

// textUtilTruncateExactLengthIsKept checks that a value of exactly the maximum length is kept.
func textUtilTruncateExactLengthIsKept(t *testing.T) {
	checkTruncate(t, "abcde", 5, "abcde", nil)
}

// textUtilTruncateLongIsCut checks that a longer value is cut to the maximum length.
func textUtilTruncateLongIsCut(t *testing.T) {
	checkTruncate(t, "abcdefghij", 6, "abc...", nil)
}
