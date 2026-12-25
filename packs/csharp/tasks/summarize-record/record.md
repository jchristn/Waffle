Work record: "Price rounding and stock removal fixes" (3 changes, repository inventory)

Change 1 (done): "Round discounted prices to cents". Changed src/Inventory/PriceCalculator.cs so
ApplyDiscount rounds with MidpointRounding.AwayFromZero. Added PriceCalculator_ApplyDiscount_RoundsHalfUp and
registered it. Build passed; 7 tests passed. Review verdict PASS on the first review.

Change 2 (done after one round of rework): "Refuse removing more units than on hand". First attempt added
the check to Stock.Remove but forgot to register the new test Stock_Remove_MoreThanAvailable_Throws, so the test
never ran. Review verdict NEEDS_REVISION: "the new test is not in TestRegistry". The rework registered it; 8 tests
passed; review PASS.

Change 3 (failed): "Keep LegacyCodes.cs encoding". The author rewrote src/Inventory/LegacyCodes.cs and
dropped the UTF-8 byte order mark and converted CRLF to LF. The build step passed (the build does not care), but the
byte comparison failed. Failure classified as an encoding-preservation failure; the change was
dropped and given to another author later.

Merge: changes 1 and 2 are on main; change 3 was never merged.
