Work record: "Price rounding and stock removal fixes" (3 changes, repository inventory)

Change 1 (done): "Round discounted prices to cents". Changed inventory/PriceCalculator.java so
applyDiscount rounds to cents with Math.round. Added priceCalculatorApplyDiscountRoundsHalfUp and registered it. 7 tests
passed. Review verdict PASS on the first review.

Change 2 (done after one round of rework): "Refuse removing more units than on hand". First attempt added
the check to Stock.remove but forgot to register the new test stockRemoveMoreThanAvailableThrows, so the test never
ran. Review verdict NEEDS_REVISION: "the new test is not in tests/TestRegistry.java". The rework registered it; 8 tests
passed; review PASS.

Change 3 (failed): "Keep legacy-codes.properties encoding". The author rewrote
config/legacy-codes.properties and dropped the UTF-8 byte order mark and converted CRLF to LF. The build step passed
(the tests never read that file), but the byte comparison failed. Failure classified as an encoding-preservation
failure; the change was
dropped and given to another author later.

Merge: changes 1 and 2 are on main; change 3 was never merged.
