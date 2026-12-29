/** Where a test is. */
export interface TestPlace { suiteId: string; id: string }

export const testAddress = (x: TestPlace): string => `/tests/${encodeURIComponent(x.suiteId)}/${encodeURIComponent(x.id)}`;
/** The page of a test with one of its cases shown. */
export const caseAddress = (x: TestPlace, key: string, seed = 1): string => `${testAddress(x)}?${new URLSearchParams({ case: key, ...(seed === 1 ? {} : { seed: String(seed) }) }).toString()}`;
/** The editor of one case. A key can hold a slash. */
export const editCaseAddress = (x: TestPlace, key: string, seed = 1): string => `${testAddress(x)}/cases/${encodeURIComponent(key)}/edit${seed === 1 ? '' : `?seed=${seed}`}`;
export const newCaseAddress = (x: TestPlace): string => `${testAddress(x)}/cases/new`;
/** Opens the editor with a whole test as a new one. */
export const copyAddress = (x: TestPlace, seed = 1, variant = 0): string => `/tests/new?${new URLSearchParams({ from: x.id, suite: x.suiteId, seed: String(seed), variant: String(variant) }).toString()}`;
/** Opens the form for a new run with only this test chosen. */
export const runAddress = (x: TestPlace & { builtIn: boolean }): string => `/runs/new?${new URLSearchParams({ ...(x.builtIn ? {} : { suiteIds: x.suiteId }), selection: x.id }).toString()}`;
