Done: discounted prices are now rounded to cents (change 1, passed its first review). Removing more units than are on hand is refused (change 2, passed after one round of rework). Both are on main.

Failed: change 3 rewrote src/Inventory/LegacyCodes.cs, dropped its UTF-8 byte order mark and turned CRLF line endings into LF. The byte comparison caught it. The change was never merged and went to another author.

Rework: the first attempt at change 2 did not register its new test, so the test never ran. Review caught that.

Lessons:
- Register every new test in tests/Inventory.Tests/TestRegistry.cs. A test that is not registered never runs.
- Keep the byte order mark and CRLF line endings in src/Inventory/LegacyCodes.cs. A passing build does not prove that they are intact.
