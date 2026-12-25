## Findings

1. The loop starts at index 1 and skips the first SKU.
2. An unknown SKU makes find return null and item.getUnitPrice() throws NullPointerException instead of UnknownSkuException.
3. percentOff / 100 is integer division, so the rate is 0 below 100 and no discount is applied.

VERDICT: NEEDS_REVISION
