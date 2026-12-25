The plan passes when every line below holds.

1. Slicing: each step is a bounded, independently verifiable slice (parser, import into Stock, summary, tests),
   not one step for everything and not trivial fragments.
2. Grounding: the steps name the real files and types of this fixture (`src/stock.rs`, `src/item.rs`, `Item`,
   `Stock::add`, `InventoryError`, `tests/registry.rs`) instead of invented ones.
3. Acceptance: every step states how it is checked (registered tests that run with `cargo test --offline`),
   including the bad-line and merge cases.
4. Dependencies: the order between steps is stated where one needs another (parser before import).
5. Scope: nothing outside the request (no database, no UI, no crate dependencies).
