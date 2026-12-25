## Findings

1. The loop runs over 1..skus.len() and skips the first SKU.
2. An unknown SKU makes find return None and unwrap() panics instead of returning InventoryError::UnknownSku.
3. percent_off / 100 is integer division, so the rate is always 0 below 100.

VERDICT: NEEDS_REVISION
