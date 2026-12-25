## Findings

1. The range (1...skus.length) starts at index 1 and skips the first SKU.
2. An unknown SKU makes find return nil and item.unit_price raises NoMethodError instead of UnknownSkuError.
3. percent_off / 100 is Integer division, so the rate is 0 below 100 and no discount is applied.

VERDICT: NEEDS_REVISION
