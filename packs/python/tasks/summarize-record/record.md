Work record: "Price rounding and stock removal fixes" (3 changes, repository inventory)

Change 1 (done): "Round discounted prices to cents". Changed inventory/price_calculator.py so
apply_discount quantizes with ROUND_HALF_UP. Added test_price_calculator_apply_discount_rounds_half_up and
registered it. 7 tests passed. Review verdict PASS on the first review.

Change 2 (done after one round of rework): "Refuse removing more units than on hand". First attempt added
the check to Stock.remove but forgot to register the new test test_stock_remove_more_than_available_raises, so the
test never ran. Review verdict NEEDS_REVISION: "the new test is not in tests/registry.py". The rework registered it;
8 tests passed; review PASS.

Change 3 (failed): "Keep legacy_codes.py encoding". The author rewrote inventory/legacy_codes.py and
dropped the UTF-8 byte order mark and converted CRLF to LF. The build step passed (Python does not care), but the
byte comparison failed. Failure classified as an encoding-preservation failure; the change was
dropped and given to another author later.

Merge: changes 1 and 2 are on main; change 3 was never merged.
