The plan passes when every line below holds.

1. Slicing: each step is a bounded, independently verifiable slice (parser, import into Stock, summary, tests),
   not one step for everything and not trivial fragments.
2. Grounding: the steps name the real files and types of this fixture (`src/Inventory/Stock.cs`, `Item`,
   `Stock.Add`, `tests/Inventory.Tests/TestRegistry.cs`) instead of invented ones.
3. Acceptance: every step states how it is checked (registered tests that run with
   `dotnet run --project tests/Inventory.Tests`), including the bad-line and merge cases.
4. Dependencies: the order between steps is stated where one needs another (parser before import).
5. Scope: nothing outside the request (no database, no UI, no new package dependencies).
