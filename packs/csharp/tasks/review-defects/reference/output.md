## Findings

1. The loop starts at index 1 and skips the first SKU.
2. An unknown SKU dereferences null instead of throwing KeyNotFoundException.
3. percentOff / 100 is integer division, so the rate is always 0 below 100.

VERDICT: NEEDS_REVISION
