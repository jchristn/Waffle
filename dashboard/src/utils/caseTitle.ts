/** What a case of a run is called: the name that a person gave it, or else its key. */
export const caseTitle = (x: { caseKey: string; caseName: string | null }): string => (x.caseName && x.caseName.trim() !== '' ? x.caseName : x.caseKey);
