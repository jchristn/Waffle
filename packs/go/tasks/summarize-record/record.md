Work record: "Price rounding and stock removal fixes" (3 changes, repository inventory)

Change 1 (done): "Round discounted prices to cents". Changed price_calculator.go so ApplyDiscount
rounds half up to whole cents. Added priceCalculatorApplyDiscountRoundsHalfUp and registered it. 7 tests passed.
Review verdict PASS on the first review.

Change 2 (done after one round of rework): "Refuse removing more units than on hand". First attempt added
the check to Stock.Remove but forgot to register the new test stockRemoveMoreThanAvailableFails, so the test never
ran. Review verdict NEEDS_REVISION: "the new test is not in registry_test.go". The rework registered it; 8 tests
passed; review PASS.

Change 3 (failed): "Keep legacy_codes.go encoding". The author rewrote legacy_codes.go and dropped the UTF-8
byte order mark and converted CRLF to LF. The build step passed (the compiler does not care), but
the byte comparison failed. Failure classified as an encoding-preservation failure; the change was
dropped and given to another author later.

Merge: changes 1 and 2 are on main; change 3 was never merged.
