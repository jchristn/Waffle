## Findings

1. The loop starts at index 1 (range(1, ...)) and skips the first SKU.
2. An unknown SKU makes find return None and item.unit_price raises AttributeError instead of UnknownSkuError.
3. percent_off // 100 is floor division, so the rate is always 0 below 100.

VERDICT: NEEDS_REVISION
